using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Macros;

// ============================================================================
//  LAS GRAFICAS DE EXCEL, SIN EXCEL (ChartObjects, Chart, SeriesCollection, Series, Axes)
//
//  Lo que usan las macros de los libros: recorrer y borrar las graficas de una hoja
//  (For Each co In ws.ChartObjects: co.Delete), hacer una nueva (ChartObjects.Add Left, Top, Width,
//  Height), ponerle nombre, tipo (xlXYScatterLines...), series (NewSeries con Name, XValues, Values,
//  ChartType, marcadores, color y grosor de la linea, etiquetas por punto), titulo, leyenda y ejes
//  (titulo, escala, unidad, formato de sus numeros, rejilla). Lo que la macro deja se anota en
//  CambiosDeHoja.Graficas (Calculo/GraficaDeMacro.cs) y se guarda en el libro como lo guarda Excel;
//  la vista de la hoja la dibuja como las demas graficas del libro.
//
//  Lo que solo cambia como se ve (los colores del area, las fuentes de las etiquetas, la rejilla) se
//  acepta y, lo que la grafica guardada sabe llevar, se lleva; lo demas no cambia el calculo. Cambiar
//  por dentro una grafica que ya traia la hoja (sus series) o dibujar formas encima no lo usa ningun
//  boton: CadLink dice cual (NoSoportadoEnCadLink).
// ============================================================================

internal sealed class GraficasDeHojaVba : ObjetoVba, IRecorribleVba
{
    private readonly HojaVba _hoja;

    public GraficasDeHojaVba(HojaVba hoja) => _hoja = hoja;

    public override string Tipo => "ChartObjects";

    internal HojaVba Hoja => _hoja;

    /// <summary>Las graficas de la hoja: las del archivo la primera vez, y lo que la macro va haciendo.</summary>
    internal List<GraficaDeMacro> Lista()
    {
        var x = _hoja.Excel;
        var ch = x.Cambios.Hoja(_hoja.Nombre);

        if (ch.Graficas is null)
        {
            var calc = _hoja.Calculo;
            ch.Graficas = calc.Plantilla is null ? GraficaDeMacro.DelArchivo(x.Ruta, calc.Parte) : new List<GraficaDeMacro>();
        }

        return ch.Graficas;
    }

    public IEnumerable<object?> Elementos() => Lista().ToList().Select(g => (object?)new GraficaObjetoVba(g, this));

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
                var lista = Lista();

                if (i is string nombre)
                {
                    return lista.FirstOrDefault(g => string.Equals(g.Nombre, nombre, StringComparison.OrdinalIgnoreCase)) is { } g
                        ? new GraficaObjetoVba(g, this)
                        : throw new ErrorVba(1004, $"No hay una gráfica «{nombre}» en la hoja «{_hoja.Nombre}».");
                }

                var n = Vba.ALong(i);
                return n >= 1 && n <= lista.Count ? new GraficaObjetoVba(lista[n - 1], this) : throw new ErrorVba(1004, "No hay esa gráfica en la hoja.");
            }

            case "add":
                return Agregar(Doble(args, 0, "Left"), Doble(args, 1, "Top"), Doble(args, 2, "Width", 360), Doble(args, 3, "Height", 216));
            case "delete":
                Lista().Clear();
                _hoja.Excel.Calculo.HayCambiosDeMacro();
                return null;
            case "select":
            case "activate":
            case "bringtofront":
            case "sendtoback":
                return null;
            case "parent":
                return _hoja;
            case "application":
                return _hoja.Excel;
            case "visible":
                return true;
        }

        throw new NoSoportadoEnCadLink("ChartObjects." + miembro);
    }

    /// <summary>ChartObjects.Add: una grafica vacia (de columnas, como Excel) en ese lugar (puntos).</summary>
    internal GraficaObjetoVba Agregar(double izq, double arriba, double ancho, double alto)
    {
        var lista = Lista();
        var n = lista.Count + 1;

        while (lista.Any(g => g.Nombre == "Gráfico " + n))
        {
            n++;
        }

        var g = new GraficaDeMacro { Nombre = "Gráfico " + n };
        Colocar(g, izq, arriba, ancho, alto);
        lista.Add(g);
        _hoja.Excel.Calculo.HayCambiosDeMacro();
        return new GraficaObjetoVba(g, this);
    }

    /// <summary>De puntos a celdas (xdr:from / xdr:to), con los anchos y altos de la hoja, como Excel.</summary>
    internal void Colocar(GraficaDeMacro g, double izq, double arriba, double ancho, double alto)
    {
        g.Izquierda = Math.Max(0, izq);
        g.Arriba = Math.Max(0, arriba);
        g.Ancho = Math.Max(1, ancho);
        g.Alto = Math.Max(1, alto);
        var rango = new RangoVba(_hoja, new RangoCeldas(1, 1, 1, 1));
        g.De = Celda(rango, g.Izquierda, g.Arriba);
        g.A = Celda(rango, g.Izquierda + g.Ancho, g.Arriba + g.Alto);
        g.Cambio |= g.ParteDelArchivo is not null;
    }

    private static (int Col, long DX, int Fila, long DY) Celda(RangoVba r, double x, double y)
    {
        const double Emu = 12700;
        var col = 1;
        var acumulado = 0.0;

        while (col < 16384)
        {
            var w = r.AnchoDeColumnaEnPuntos(col);

            if (acumulado + w > x)
            {
                break;
            }

            acumulado += w;
            col++;
        }

        var dx = (long)Math.Round((x - acumulado) * Emu);
        var fila = 1;
        acumulado = 0;

        while (fila < 1048576)
        {
            var h = r.AltoEnPuntos(fila);

            if (acumulado + h > y)
            {
                break;
            }

            acumulado += h;
            fila++;
        }

        return (col, dx, fila, (long)Math.Round((y - acumulado) * Emu));
    }
}

/// <summary>Un ChartObject: el marco de la grafica en la hoja.</summary>
internal sealed class GraficaObjetoVba : ObjetoVba
{
    private readonly GraficaDeMacro _g;
    private readonly GraficasDeHojaVba _lista;

    public GraficaObjetoVba(GraficaDeMacro g, GraficasDeHojaVba lista)
    {
        _g = g;
        _lista = lista;
    }

    public override string Tipo => "ChartObject";

    public override bool EsElMismo(IObjetoVba otro) => otro is GraficaObjetoVba o && ReferenceEquals(o._g, _g);

    public override object? Leer(string miembro, ArgsVba args)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "name":
                return _g.Nombre;
            case "chart":
                if (_g.ParteDelArchivo is not null && !_g.Cambio && _g.Series.Count == 0)
                {
                    throw new NoSoportadoEnCadLink($"cambiar por dentro una gráfica que ya traía la hoja («{_g.Nombre}»: ChartObject.Chart)");
                }

                return new GraficaVba(_g, this);
            case "delete":
                _lista.Lista().Remove(_g);
                _lista.Hoja.Excel.Calculo.HayCambiosDeMacro();
                return null;
            case "left":
                return _g.Izquierda;
            case "top":
                return _g.Arriba;
            case "width":
                return _g.Ancho;
            case "height":
                return _g.Alto;
            case "index":
                return _lista.Lista().IndexOf(_g) + 1;
            case "parent":
                return _lista.Hoja;
            case "application":
                return _lista.Hoja.Excel;
            case "visible":
                return true;
            case "placement":
                return 2;
            case "topleftcell":
                return new RangoVba(_lista.Hoja, new RangoCeldas(_g.De.Fila, _g.De.Col, _g.De.Fila, _g.De.Col));
            case "bottomrightcell":
                return new RangoVba(_lista.Hoja, new RangoCeldas(_g.A.Fila, _g.A.Col, _g.A.Fila, _g.A.Col));
            case "select":
            case "activate":
            case "bringtofront":
            case "sendtoback":
                return null;
            case "border":
            case "interior":
            case "shaperange":
                return new RutaVba(miembro, (_, _) => { });
        }

        throw new NoSoportadoEnCadLink("ChartObject." + miembro);
    }

    public override void Escribir(string miembro, ArgsVba args, object? valor)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "name":
                _g.Nombre = Vba.ACadena(valor);
                _g.Cambio |= _g.ParteDelArchivo is not null;
                return;
            case "left":
                _lista.Colocar(_g, Vba.ADouble(valor), _g.Arriba, _g.Ancho, _g.Alto);
                return;
            case "top":
                _lista.Colocar(_g, _g.Izquierda, Vba.ADouble(valor), _g.Ancho, _g.Alto);
                return;
            case "width":
                _lista.Colocar(_g, _g.Izquierda, _g.Arriba, Vba.ADouble(valor), _g.Alto);
                return;
            case "height":
                _lista.Colocar(_g, _g.Izquierda, _g.Arriba, _g.Ancho, Vba.ADouble(valor));
                return;
            case "visible":
            case "placement":
            case "printobject":
            case "locked":
            case "roundedcorners":
            case "shadow":
                return;
        }

        throw new NoSoportadoEnCadLink("ChartObject." + miembro + " =");
    }
}

/// <summary>El Chart de un ChartObject.</summary>
internal sealed class GraficaVba : ObjetoVba
{
    private readonly GraficaDeMacro _g;
    private readonly GraficaObjetoVba _marco;

    public GraficaVba(GraficaDeMacro g, GraficaObjetoVba marco)
    {
        _g = g;
        _marco = marco;
    }

    public override string Tipo => "Chart";

    public override object? Leer(string miembro, ArgsVba args)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "charttype":
                return _g.Tipo;
            case "seriescollection":
            {
                var sc = new SeriesVba(_g);
                return args.Count == 0 ? sc : sc.Leer(string.Empty, args);
            }

            case "hastitle":
                return _g.ConTitulo;
            case "charttitle":
                return new TituloVba(() => _g.Titulo, t =>
                {
                    _g.Titulo = t;
                    _g.ConTitulo = true;
                }, (ruta, v) => FormatoDelTitulo(ruta, v));
            case "haslegend":
                return _g.ConLeyenda;
            case "legend":
                return new RutaVba("Legend", (_, _) => { });
            case "axes":
            {
                var tipo = args.Count > 0 ? Vba.ALong(args[0]) : 1;

                if (tipo is not (1 or 2))
                {
                    throw new NoSoportadoEnCadLink("un eje de series (Axes(xlSeriesAxis)) en una gráfica");
                }

                return new EjeVba(_g.Ejes[tipo]);
            }

            case "plotarea":
            case "chartarea":
            case "chartstyle":
            case "chartgroups":
                return new RutaVba(miembro, (_, _) => { });
            case "plotvisibleonly":
                return true;
            case "parent":
                return _marco;
            case "name":
                return _g.Nombre;
            case "setsourcedata":
                if (args.Arg(0, "Source") is RangoVba r)
                {
                    DeRango(r, args.Hay(1, "PlotBy") ? Vba.ALong(args.Arg(1, "PlotBy")) : 2);
                    return null;
                }

                throw new ErrorVba(1004, "SetSourceData necesita un rango.");
            case "refresh":
            case "select":
            case "activate":
                return null;
            case "shapes":
                throw new NoSoportadoEnCadLink("dibujar formas encima de una gráfica (Chart.Shapes)");
            case "export":
            case "copypicture":
                throw new NoSoportadoEnCadLink($"sacar la imagen de una gráfica (Chart.{miembro})");
        }

        throw new NoSoportadoEnCadLink("Chart." + miembro);
    }

    private void FormatoDelTitulo(string ruta, object? v)
    {
        switch (ruta)
        {
            case "font.size":
                _g.TamanoTitulo = Vba.ADouble(v);
                break;
            case "font.color":
                _g.ColorTitulo = RangoVba.Rgb(v);
                break;
        }
    }

    /// <summary>SetSourceData: por columnas (xlColumns = 2), en dispersion la primera es X y cada otra una serie.</summary>
    private void DeRango(RangoVba r, int porDonde)
    {
        _g.Series.Clear();
        var a = r.Areas[0];
        var hoja = LibroCalculo.Citar(r.Hoja.Nombre);
        string Ref(int f1, int c1, int f2, int c2) =>
            hoja + "!$" + LibroConFormato.NombreColumna(c1) + "$" + f1 + ":$" + LibroConFormato.NombreColumna(c2) + "$" + f2;

        if (porDonde == 1)
        {
            for (var f = a.Fila1 + (a.Filas > 1 ? 1 : 0); f <= a.Fila2; f++)
            {
                _g.Series.Add(new SerieDeMacro { RefX = Ref(a.Fila1, a.Columna1, a.Fila1, a.Columna2), RefY = Ref(f, a.Columna1, f, a.Columna2) });
            }
        }
        else
        {
            var conX = a.Columnas > 1;

            for (var c = a.Columna1 + (conX ? 1 : 0); c <= a.Columna2; c++)
            {
                _g.Series.Add(new SerieDeMacro { RefX = conX ? Ref(a.Fila1, a.Columna1, a.Fila2, a.Columna1) : null, RefY = Ref(a.Fila1, c, a.Fila2, c) });
            }
        }
    }

    public override void Escribir(string miembro, ArgsVba args, object? valor)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "charttype":
                _g.Tipo = Vba.ALong(valor);
                return;
            case "hastitle":
                _g.ConTitulo = Vba.ABooleano(valor);
                return;
            case "haslegend":
                _g.ConLeyenda = Vba.ABooleano(valor);
                return;
            case "plotvisibleonly":
            case "displayblanksas":
            case "chartstyle":
            case "autoscaling":
            case "rightangleaxes":
            case "hasdatatable":
                return;
        }

        throw new NoSoportadoEnCadLink("Chart." + miembro + " =");
    }
}

internal sealed class SeriesVba : ObjetoVba, IRecorribleVba
{
    private readonly GraficaDeMacro _g;

    public SeriesVba(GraficaDeMacro g) => _g = g;

    public override string Tipo => "SeriesCollection";

    public IEnumerable<object?> Elementos() => _g.Series.ToList().Select(s => (object?)new SerieVba(s, _g));

    public override object? Leer(string miembro, ArgsVba args)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "count":
                return _g.Series.Count;
            case "":
            case "item":
            {
                var i = Vba.Simple(args[0]);

                if (i is string nombre)
                {
                    return _g.Series.FirstOrDefault(s => s.Nombre == nombre) is { } s ? new SerieVba(s, _g) : throw new ErrorVba(1004);
                }

                var n = Vba.ALong(i);
                return n >= 1 && n <= _g.Series.Count ? new SerieVba(_g.Series[n - 1], _g) : throw new ErrorVba(1004, "No hay esa serie en la gráfica.");
            }

            case "newseries":
            {
                var s = new SerieDeMacro();
                _g.Series.Add(s);
                return new SerieVba(s, _g);
            }

            case "add":
            {
                // SeriesCollection.Add Source:=rango, Rowcol:=xlColumns
                if (args.Arg(0, "Source") is RangoVba r)
                {
                    var hoja = LibroCalculo.Citar(r.Hoja.Nombre);
                    var a = r.Areas[0];
                    _g.Series.Add(new SerieDeMacro
                    {
                        RefY = hoja + "!$" + LibroConFormato.NombreColumna(a.Columna1) + "$" + a.Fila1 + ":$" + LibroConFormato.NombreColumna(a.Columna2) + "$" + a.Fila2,
                    });
                    return new SerieVba(_g.Series[^1], _g);
                }

                throw new ErrorVba(1004);
            }
        }

        throw new NoSoportadoEnCadLink("SeriesCollection." + miembro);
    }
}

internal sealed class SerieVba : ObjetoVba, IRecibeObjetos
{
    private readonly SerieDeMacro _s;
    private readonly GraficaDeMacro _g;

    public SerieVba(SerieDeMacro s, GraficaDeMacro g)
    {
        _s = s;
        _g = g;
    }

    public override string Tipo => "Series";

    public override bool EsElMismo(IObjetoVba otro) => otro is SerieVba o && ReferenceEquals(o._s, _s);

    /// <summary>Cuantos puntos tiene (los de Values: su rango o su lista).</summary>
    private int Puntos()
    {
        if (_s.Y is { } y)
        {
            return y.Count;
        }

        return GraficasDeHoja.Referencia(_s.RefY, string.Empty) is { } r ? r.Rango.Filas * r.Rango.Columnas : 0;
    }

    public override object? Leer(string miembro, ArgsVba args)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "name":
                return _s.Nombre ?? $"Serie{_g.Series.IndexOf(_s) + 1}";
            case "delete":
                _g.Series.Remove(_s);
                return null;
            case "charttype":
                return _s.Tipo ?? _g.Tipo;
            case "markerstyle":
                return _s.Marcador ?? -4105;
            case "markersize":
                return _s.TamanoMarcador ?? 5;
            case "hasdatalabels":
                return _s.Etiquetas || _s.EtiquetasDePunto.Count > 0;
            case "format":
            case "border":
            case "interior":
            case "fill":
            case "datalabels":
                return new RutaVba(miembro, Formato);
            case "points":
            {
                var p = new PuntosVba(_s, Puntos());
                return args.Count == 0 ? p : p.Leer(string.Empty, args);
            }

            case "values":
            case "xvalues":
                return Valores(miembro.Equals("xvalues", StringComparison.OrdinalIgnoreCase));
            case "formula":
                return "=SERIES(," + (_s.RefX ?? string.Empty) + "," + (_s.RefY ?? string.Empty) + "," + (_g.Series.IndexOf(_s) + 1) + ")";
            case "select":
            case "applydatalabels":
                if (miembro.Equals("applydatalabels", StringComparison.OrdinalIgnoreCase))
                {
                    _s.Etiquetas = true;
                }

                return null;
            case "parent":
                return null;
        }

        throw new NoSoportadoEnCadLink("Series." + miembro);
    }

    private object? Valores(bool x)
    {
        var lista = x ? _s.X : _s.Y;

        if (lista is not null)
        {
            var a = ArregloVba.Tabla(1, lista.Count);

            for (var i = 0; i < lista.Count; i++)
            {
                a.Datos[i] = lista[i];
            }

            return a;
        }

        return null;
    }

    private void Formato(string ruta, object? v)
    {
        switch (ruta)
        {
            case "format.line.forecolor.rgb":
            case "border.color":
                _s.ColorLinea = RangoVba.Rgb(v);
                break;
            case "border.colorindex":
                _s.ColorLinea = RangoVba.ColorDeIndice(v) ?? _s.ColorLinea;
                break;
            case "format.line.weight":
                _s.GrosorLinea = Vba.ADouble(v);
                break;
            case "border.weight":
                _s.GrosorLinea = Vba.ALong(v) switch { 1 => 0.25, 2 => 1, -4138 => 2, 4 => 3, _ => 1 };
                break;
            case "format.line.visible":
                _s.ConLinea = Vba.ALong(v) != 0;
                break;
            case "border.linestyle":
                _s.ConLinea = Vba.ALong(v) != -4142;
                break;
            case "format.fill.forecolor.rgb":
            case "interior.color":
                _s.ColorLinea ??= RangoVba.Rgb(v);
                _s.RellenoMarcador ??= RangoVba.Rgb(v);
                break;
        }
    }

    public override void Escribir(string miembro, ArgsVba args, object? valor)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "name":
                _s.Nombre = valor is RangoVba rn ? Vba.ACadena(rn.Leer("Value", ArgsVba.Ninguno)) : Vba.ACadena(valor).TrimStart('=');
                return;
            case "values":
            case "xvalues":
            {
                var esX = miembro.Equals("xvalues", StringComparison.OrdinalIgnoreCase);
                string? referencia = null;
                List<double>? lista = null;

                if (valor is RangoVba r)
                {
                    referencia = r.Direccion(true, true, true);
                }
                else if (Vba.Simple(valor) is string s && s.StartsWith('='))
                {
                    referencia = s[1..];
                }
                else if (Vba.Simple(valor) is ArregloVba a)
                {
                    lista = a.Datos.Select(d => d is null ? 0 : Vba.ADouble(d)).ToList();
                }
                else
                {
                    lista = new List<double> { Vba.ADouble(valor) };
                }

                if (esX)
                {
                    (_s.RefX, _s.X) = (referencia, lista);
                }
                else
                {
                    (_s.RefY, _s.Y) = (referencia, lista);
                }

                return;
            }

            case "charttype":
                _s.Tipo = Vba.ALong(valor);
                return;
            case "markerstyle":
                _s.Marcador = Vba.ALong(valor);
                return;
            case "markersize":
                _s.TamanoMarcador = Vba.ADouble(valor);
                return;
            case "markerbackgroundcolor":
                _s.RellenoMarcador = RangoVba.Rgb(valor);
                return;
            case "markerforegroundcolor":
                _s.BordeMarcador = RangoVba.Rgb(valor);
                return;
            case "markerbackgroundcolorindex":
            case "markerforegroundcolorindex":
                return;
            case "hasdatalabels":
                _s.Etiquetas = Vba.ABooleano(valor);
                return;
            case "smooth":
                if (Vba.ABooleano(valor))
                {
                    _s.Tipo = 72;
                }

                return;
            case "axisgroup":
            case "plotorder":
            case "hasleaderlines":
            case "barshape":
            case "invertifnegative":
                return;
        }

        throw new NoSoportadoEnCadLink("Series." + miembro + " =");
    }
}

internal sealed class PuntosVba : ObjetoVba, IRecorribleVba
{
    private readonly SerieDeMacro _s;
    private readonly int _n;

    public PuntosVba(SerieDeMacro s, int n)
    {
        _s = s;
        _n = n;
    }

    public override string Tipo => "Points";

    public IEnumerable<object?> Elementos() => Enumerable.Range(1, _n).Select(i => (object?)new PuntoVba(_s, i));

    public override object? Leer(string miembro, ArgsVba args) => miembro.ToLowerInvariant() switch
    {
        "count" => _n,
        "" or "item" => Vba.ALong(args[0]) is var i && i >= 1 && i <= _n ? new PuntoVba(_s, i) : throw new ErrorVba(1004),
        _ => throw new NoSoportadoEnCadLink("Points." + miembro),
    };
}

/// <summary>Un punto de una serie: lo que usan las macros es su etiqueta (DataLabel.Text, .Position).</summary>
internal sealed class PuntoVba : ObjetoVba
{
    private readonly SerieDeMacro _s;
    private readonly int _i;

    public PuntoVba(SerieDeMacro s, int i)
    {
        _s = s;
        _i = i;
    }

    public override string Tipo => "Point";

    private (string? Texto, string? Lugar) Etiqueta => _s.EtiquetasDePunto.TryGetValue(_i, out var e) ? e : (null, null);

    public override object? Leer(string miembro, ArgsVba args)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "datalabel":
                return new RutaVba("DataLabel", (ruta, v) =>
                {
                    switch (ruta)
                    {
                        case "datalabel.text":
                        case "datalabel.caption":
                            _s.EtiquetasDePunto[_i] = (Vba.ACadena(v), Etiqueta.Lugar);
                            break;
                        case "datalabel.position":
                            _s.EtiquetasDePunto[_i] = (Etiqueta.Texto, Vba.ALong(v) switch { -4131 => "l", -4152 => "r", 0 => "t", 1 => "b", -4108 => "ctr", _ => null });
                            break;
                    }
                }, ruta => ruta is "datalabel.text" or "datalabel.caption" ? Etiqueta.Texto ?? string.Empty : null);
            case "hasdatalabel":
                return _s.EtiquetasDePunto.ContainsKey(_i);
            case "format":
            case "border":
            case "interior":
            case "markerstyle":
                return new RutaVba(miembro, (_, _) => { });
            case "applydatalabels":
                _s.EtiquetasDePunto.TryAdd(_i, (null, null));
                return null;
        }

        throw new NoSoportadoEnCadLink("Point." + miembro);
    }

    public override void Escribir(string miembro, ArgsVba args, object? valor)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "hasdatalabel":
                if (Vba.ABooleano(valor))
                {
                    _s.EtiquetasDePunto.TryAdd(_i, (null, null));
                }
                else
                {
                    _s.EtiquetasDePunto.Remove(_i);
                }

                return;
            case "markerstyle":
            case "markersize":
            case "markerbackgroundcolor":
            case "markerforegroundcolor":
                return;
        }

        throw new NoSoportadoEnCadLink("Point." + miembro + " =");
    }
}

internal sealed class EjeVba : ObjetoVba
{
    private readonly EjeDeMacro _e;

    public EjeVba(EjeDeMacro e) => _e = e;

    public override string Tipo => "Axis";

    public override object? Leer(string miembro, ArgsVba args)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "hastitle":
                return !string.IsNullOrEmpty(_e.Titulo);
            case "axistitle":
                return new TituloVba(() => _e.Titulo, t => _e.Titulo = t, (_, _) => { });
            case "minimumscale":
                return _e.Minimo ?? 0.0;
            case "maximumscale":
                return _e.Maximo ?? 0.0;
            case "majorunit":
                return _e.Unidad ?? 0.0;
            case "hasmajorgridlines":
                return _e.Rejilla;
            case "ticklabels":
                return new RutaVba("TickLabels", (ruta, v) =>
                {
                    if (ruta == "ticklabels.numberformat")
                    {
                        _e.Formato = Vba.ACadena(v);
                    }
                }, ruta => ruta == "ticklabels.numberformat" ? _e.Formato ?? "General" : null);
            case "majorgridlines":
            case "minorgridlines":
            case "format":
            case "border":
                return new RutaVba(miembro, (_, _) => { });
            case "scaletype":
                return _e.Logaritmico ? -4133 : -4132;
            case "select":
                return null;
        }

        throw new NoSoportadoEnCadLink("Axis." + miembro);
    }

    public override void Escribir(string miembro, ArgsVba args, object? valor)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "hastitle":
                if (!Vba.ABooleano(valor))
                {
                    _e.Titulo = null;
                }
                else
                {
                    _e.Titulo ??= "Título del eje";
                }

                return;
            case "minimumscale":
                _e.Minimo = Vba.ADouble(valor);
                return;
            case "maximumscale":
                _e.Maximo = Vba.ADouble(valor);
                return;
            case "minimumscaleisauto":
                if (Vba.ABooleano(valor))
                {
                    _e.Minimo = null;
                }

                return;
            case "maximumscaleisauto":
                if (Vba.ABooleano(valor))
                {
                    _e.Maximo = null;
                }

                return;
            case "majorunit":
                _e.Unidad = Vba.ADouble(valor);
                return;
            case "hasmajorgridlines":
                _e.Rejilla = Vba.ABooleano(valor);
                return;
            case "scaletype":
                _e.Logaritmico = Vba.ALong(valor) == -4133;
                return;
            case "hasminorgridlines":
            case "minorunit":
            case "majorunitisauto":
            case "minorunitisauto":
            case "crosses":
            case "crossesat":
            case "reverseplotorder":
            case "ticklabelposition":
            case "majortickmark":
            case "minortickmark":
            case "displayunit":
                return;
        }

        throw new NoSoportadoEnCadLink("Axis." + miembro + " =");
    }
}

/// <summary>ChartTitle / AxisTitle: su texto (Text, Caption, Characters.Text) y su fuente.</summary>
internal sealed class TituloVba : ObjetoVba
{
    private readonly Func<string?> _leer;
    private readonly Action<string> _poner;
    private readonly Action<string, object?> _formato;

    public TituloVba(Func<string?> leer, Action<string> poner, Action<string, object?> formato)
    {
        _leer = leer;
        _poner = poner;
        _formato = formato;
    }

    public override string Tipo => "ChartTitle";

    public override bool TienePorOmision => true;

    public override object? Leer(string miembro, ArgsVba args) => miembro.ToLowerInvariant() switch
    {
        "" or "text" or "caption" => _leer() ?? string.Empty,
        "characters" => new RutaVba("Characters", (ruta, v) =>
        {
            if (ruta == "characters.text")
            {
                _poner(Vba.ACadena(v));
            }
            else if (ruta.StartsWith("characters.font.", StringComparison.Ordinal))
            {
                _formato(ruta["characters.".Length..], v);
            }
        }, ruta => ruta == "characters.text" ? _leer() ?? string.Empty : null),
        "font" or "format" or "border" or "interior" => new RutaVba(miembro, _formato),
        "select" or "delete" => null,
        _ => throw new NoSoportadoEnCadLink("ChartTitle." + miembro),
    };

    public override void Escribir(string miembro, ArgsVba args, object? valor)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "":
            case "text":
            case "caption":
                _poner(Vba.ACadena(valor));
                return;
            case "left":
            case "top":
            case "orientation":
            case "horizontalalignment":
            case "verticalalignment":
            case "includeinlayout":
            case "position":
                return;
        }

        throw new NoSoportadoEnCadLink("ChartTitle." + miembro + " =");
    }
}

/// <summary>
/// Lo de formato de una grafica que no cambia el calculo (Format.Line.ForeColor.RGB, Font.Size,
/// MajorGridlines.Format...): cada propiedad que se escribe llega a «poner» con su ruta en minusculas
/// («format.line.forecolor.rgb»), y quien la crea se queda con lo que la grafica guardada sabe llevar.
/// Leer una que no se escribio da otro objeto igual (para seguir la ruta).
/// </summary>
internal sealed class RutaVba : ObjetoVba
{
    private readonly string _ruta;
    private readonly Action<string, object?> _poner;
    private readonly Func<string, object?>? _leer;
    private readonly Dictionary<string, object?> _puestos;

    public RutaVba(string ruta, Action<string, object?> poner, Func<string, object?>? leer = null, Dictionary<string, object?>? puestos = null)
    {
        _ruta = ruta.ToLowerInvariant();
        _poner = poner;
        _leer = leer;
        _puestos = puestos ?? new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
    }

    public override string Tipo => _ruta;

    public override bool Tiene(string miembro) => true;

    public override object? Leer(string miembro, ArgsVba args)
    {
        var ruta = _ruta + "." + miembro.ToLowerInvariant();

        if (_leer?.Invoke(ruta) is { } v)
        {
            return v;
        }

        if (_puestos.TryGetValue(ruta, out var ya))
        {
            return ya;
        }

        // Los metodos (Delete, Select, IncrementLeft...) no hacen nada aqui.
        return miembro.ToLowerInvariant() is "delete" or "select" or "clear" or "applydatalabels" ? null : new RutaVba(ruta, _poner, _leer, _puestos);
    }

    public override void Escribir(string miembro, ArgsVba args, object? valor)
    {
        var ruta = _ruta + "." + miembro.ToLowerInvariant();
        _puestos[ruta] = Vba.Simple(valor);
        _poner(ruta, Vba.Simple(valor));
    }
}
