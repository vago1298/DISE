using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Macros;

// ============================================================================
//  Range.FormatConditions, SIN EXCEL
//
//  Lo que usan las macros del libro de sismo (Irregularidades.MarcarResultado, Veredicto, ResumenFinal;
//  DERIVAS): .Delete, .Add(xlCellValue, xlEqual, "=""CUMPLE""") y .Add(Type:=xlTextString, String:=…,
//  TextOperator:=xlContains), y en cada regla .Font.Color, .Font.Bold, .Interior.Color. Las reglas
//  viven en CambiosDeHoja.Condicionales y EscritorLibro las guarda (Calculo/FormatoCondicional.cs).
//  Las de barras de datos, escalas de color e iconos no las usa ningun libro: si una macro las pide,
//  CadLink dice cual (NoSoportadoEnCadLink).
// ============================================================================

internal sealed class FormatosCondicionalesVba : ObjetoVba, IRecorribleVba
{
    private readonly RangoVba _r;

    public FormatosCondicionalesVba(RangoVba r) => _r = r;

    public override string Tipo => "FormatConditions";

    private ExcelVba X => _r.Hoja.Excel;

    /// <summary>Todas las reglas de la hoja (se leen del archivo la primera vez), en orden de prioridad.</summary>
    internal List<ReglaCondicional> Lista()
    {
        var ch = X.Cambios.Hoja(_r.Hoja.Nombre);
        ch.Condicionales ??= ReglaCondicional.Leer(X.XmlDeHoja(_r.Hoja.Nombre));
        X.Calculo.HayCambiosDeMacro();
        return ch.Condicionales;
    }

    /// <summary>Las que tocan el rango (las que ve Range.FormatConditions), en orden de prioridad.</summary>
    private List<ReglaCondicional> DelRango() => Lista().Where(r => r.Rangos.Any(x => _r.Areas.Any(a => a.Toca(x)))).ToList();

    public IEnumerable<object?> Elementos() => DelRango().Select(r => (object?)new FormatoCondicionalVba(r, this));

    public override object? Leer(string miembro, ArgsVba args)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "count":
                return DelRango().Count;
            case "":
            case "item":
            {
                var lista = DelRango();
                var i = Vba.ALong(args[0]);
                return i >= 1 && i <= lista.Count ? new FormatoCondicionalVba(lista[i - 1], this) : throw new ErrorVba(9);
            }

            case "delete":
            {
                // Como Excel: el formato condicional sale de las celdas del rango; una regla que cubria mas, se
                // queda en las demas.
                var lista = Lista();

                foreach (var regla in lista)
                {
                    var quedan = regla.Rangos;

                    foreach (var a in _r.Areas)
                    {
                        quedan = quedan.SelectMany(x => ReglaCondicional.Restar(x, a)).ToList();
                    }

                    regla.Rangos = quedan;
                }

                lista.RemoveAll(x => x.Rangos.Count == 0);
                return null;
            }

            case "add":
                return Agregar(args);
            case "parent":
                return _r;
            case "application":
                return X;
            case "adddatabar":
            case "addcolorscale":
            case "addiconsetcondition":
            case "addtop10":
            case "addaboveaverage":
            case "adduniquevalues":
                throw new NoSoportadoEnCadLink($"formato condicional con barras, escalas, iconos o rangos (FormatConditions.{miembro})");
        }

        throw new NoSoportadoEnCadLink("FormatConditions." + miembro);
    }

    /// <summary>FormatConditions.Add(Type, Operator, Formula1, Formula2, String, TextOperator, ...): al final, la de menor prioridad.</summary>
    private FormatoCondicionalVba Agregar(ArgsVba args)
    {
        var tipo = Vba.ALong(args.Arg(0, "Type"));
        var regla = new ReglaCondicional();
        regla.Rangos = _r.Areas.ToList();

        switch (tipo)
        {
            case 1:
            {
                // xlCellValue
                var op = args.Hay(1, "Operator") ? Vba.ALong(args.Arg(1, "Operator")) : 1;
                regla.Tipo = "cellIs";
                regla.Operador = op switch
                {
                    2 => "notBetween",
                    3 => "equal",
                    4 => "notEqual",
                    5 => "greaterThan",
                    6 => "lessThan",
                    7 => "greaterThanOrEqual",
                    8 => "lessThanOrEqual",
                    _ => "between",
                };
                Formula(regla, args.Arg(2, "Formula1"));
                Formula(regla, args.Arg(3, "Formula2"));
                break;
            }

            case 2:
                // xlExpression
                regla.Tipo = "expression";
                Formula(regla, args.Arg(2, "Formula1"));
                break;
            case 9:
            {
                // xlTextString: String y TextOperator (xlContains 0, xlDoesNotContain 1, xlBeginsWith 2, xlEndsWith 3).
                regla.Texto = Vba.ACadena(args.Arg(4, "String"));
                var op = args.Hay(5, "TextOperator") ? Vba.ALong(args.Arg(5, "TextOperator")) : 0;
                (regla.Tipo, regla.Operador) = op switch
                {
                    1 => ("notContainsText", "notContains"),
                    2 => ("beginsWith", "beginsWith"),
                    3 => ("endsWith", "endsWith"),
                    _ => ("containsText", "containsText"),
                };
                break;
            }

            default:
                throw new NoSoportadoEnCadLink($"formato condicional de tipo {tipo} (FormatConditions.Add)");
        }

        Lista().Add(regla);
        return new FormatoCondicionalVba(regla, this);
    }

    /// <summary>«=""CUMPLE""» → «"CUMPLE"»; «=$B$5>0» → «$B$5>0»; 5 → «5»; un texto sin «=» va entre comillas.</summary>
    private static void Formula(ReglaCondicional regla, object? v)
    {
        if (v is Ausente || v is null)
        {
            return;
        }

        if (v is RangoVba rv)
        {
            regla.Formulas.Add(rv.Direccion(true, true, false));
            return;
        }

        var s = Vba.Simple(v);

        if (s is double or int or long or short or decimal or float)
        {
            regla.Formulas.Add(Vba.ACadena(s));
            return;
        }

        var t = Vba.ACadena(s);
        regla.Formulas.Add(t.StartsWith('=') ? t[1..] : double.TryParse(t, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _) ? t : "\"" + t.Replace("\"", "\"\"") + "\"");
    }

    /// <summary>La regla pasa al principio o al final del orden de prioridad (SetFirstPriority / SetLastPriority).</summary>
    internal void Mover(ReglaCondicional regla, bool primera)
    {
        var lista = Lista();

        if (lista.Remove(regla))
        {
            if (primera)
            {
                lista.Insert(0, regla);
            }
            else
            {
                lista.Add(regla);
            }
        }
    }

    internal void Quitar(ReglaCondicional regla) => Lista().Remove(regla);

    internal RangoVba Rango(ReglaCondicional regla) => new(_r.Hoja, regla.Rangos.Count > 0 ? regla.Rangos.ToArray() : _r.Areas);
}

internal sealed class FormatoCondicionalVba : ObjetoVba
{
    private readonly ReglaCondicional _regla;
    private readonly FormatosCondicionalesVba _lista;

    public FormatoCondicionalVba(ReglaCondicional regla, FormatosCondicionalesVba lista)
    {
        _regla = regla;
        _lista = lista;
    }

    public override string Tipo => "FormatCondition";

    public override bool EsElMismo(IObjetoVba otro) => otro is FormatoCondicionalVba f && ReferenceEquals(f._regla, _regla);

    public override object? Leer(string miembro, ArgsVba args)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "font":
                return new FormatoDeReglaVba(_regla, fuente: true);
            case "interior":
                return new FormatoDeReglaVba(_regla, fuente: false);
            case "borders":
            case "numberformat":
                throw new NoSoportadoEnCadLink($"FormatCondition.{miembro}");
            case "stopiftrue":
                return _regla.PararSiCumple;
            case "priority":
                return _lista.Lista().IndexOf(_regla) + 1;
            case "type":
                return _regla.Tipo switch { "cellIs" => 1, "expression" => 2, _ => 9 };
            case "operator":
                return _regla.Operador switch
                {
                    "notBetween" => 2,
                    "equal" => 3,
                    "notEqual" => 4,
                    "greaterThan" => 5,
                    "lessThan" => 6,
                    "greaterThanOrEqual" => 7,
                    "lessThanOrEqual" => 8,
                    _ => 1,
                };
            case "formula1":
                return _regla.Formulas.Count > 0 ? "=" + _regla.Formulas[0] : throw new ErrorVba(1004);
            case "formula2":
                return _regla.Formulas.Count > 1 ? "=" + _regla.Formulas[1] : throw new ErrorVba(1004);
            case "text":
                return _regla.Texto ?? string.Empty;
            case "appliesto":
                return _lista.Rango(_regla);
            case "delete":
                _lista.Quitar(_regla);
                return null;
            case "setfirstpriority":
                _lista.Mover(_regla, primera: true);
                return null;
            case "setlastpriority":
                _lista.Mover(_regla, primera: false);
                return null;
            case "modifyappliestorange":
                if (args.Arg(0, "Range") is RangoVba r)
                {
                    _regla.Rangos = r.Areas.ToList();
                }

                return null;
        }

        throw new NoSoportadoEnCadLink("FormatCondition." + miembro);
    }

    public override void Escribir(string miembro, ArgsVba args, object? valor)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "stopiftrue":
                _regla.PararSiCumple = Vba.ABooleano(valor);
                return;
            case "priority":
            {
                var lista = _lista.Lista();
                lista.Remove(_regla);
                lista.Insert(Math.Clamp(Vba.ALong(valor) - 1, 0, lista.Count), _regla);
                return;
            }
        }

        throw new NoSoportadoEnCadLink("FormatCondition." + miembro + " =");
    }
}

/// <summary>El .Font o el .Interior de una regla de formato condicional.</summary>
internal sealed class FormatoDeReglaVba : ObjetoVba
{
    private readonly ReglaCondicional _regla;
    private readonly bool _fuente;

    public FormatoDeReglaVba(ReglaCondicional regla, bool fuente)
    {
        _regla = regla;
        _fuente = fuente;
    }

    public override string Tipo => _fuente ? "Font" : "Interior";

    public override object? Leer(string miembro, ArgsVba args) => miembro.ToLowerInvariant() switch
    {
        "color" => (_fuente ? _regla.ColorFuente : _regla.Relleno) is { } c ? RangoVba.ColorVba(c) : 0,
        "bold" when _fuente => _regla.Negrita ?? false,
        "italic" when _fuente => _regla.Cursiva ?? false,
        "colorindex" => (_fuente ? _regla.ColorFuente : _regla.Relleno) is { } c2 ? RangoVba.IndiceDeColor(c2) : -4142,
        _ => throw new NoSoportadoEnCadLink($"FormatCondition.{Tipo}.{miembro}"),
    };

    public override void Escribir(string miembro, ArgsVba args, object? valor)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "color":
                if (_fuente)
                {
                    _regla.ColorFuente = RangoVba.Rgb(valor);
                }
                else
                {
                    _regla.Relleno = RangoVba.Rgb(valor);
                }

                break;
            case "colorindex":
                var c = Vba.ALong(valor) is -4142 or 0 ? null : RangoVba.ColorDeIndice(valor);

                if (_fuente)
                {
                    _regla.ColorFuente = c;
                }
                else
                {
                    _regla.Relleno = c;
                }

                break;
            case "bold" when _fuente:
                _regla.Negrita = Vba.ABooleano(valor);
                break;
            case "italic" when _fuente:
                _regla.Cursiva = Vba.ABooleano(valor);
                break;
            case "pattern":
            case "patterncolorindex":
            case "themecolor":
            case "tintandshade":
            case "underline":
            case "strikethrough":
                return;
            default:
                throw new NoSoportadoEnCadLink($"FormatCondition.{Tipo}.{miembro} =");
        }

        _regla.FormatoCambio = true;
    }
}
