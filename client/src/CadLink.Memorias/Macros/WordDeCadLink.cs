using CadLink.Memorias.Excel;
using CadLink.Memorias.Salida;

namespace CadLink.Memorias.Macros;

// ============================================================================
//  WORD, SIN WORD: LO QUE LAS MACROS LE PIDEN A WORD, CON EL WORD DE LA MEMORIA DE CADLINK
//
//  «CAPTURAS DE HOJAS A WORD» de Rev. Muros.Mampo (M9_Capturas_Word.Capturas_a_Word) abre Word
//  (CreateObject("Word.Application")), le pone margenes, escribe titulos, copia cada tabla como imagen
//  (Range.CopyPicture) y la pega (PasteSpecial), ajusta su ancho y guarda el .docx junto al libro. Aqui
//  CreateObject("Word.Application") da este Word de CadLink: el documento se arma en memoria (sus
//  parrafos, con su estilo, su salto de pagina y su alineacion, y las capturas en su lugar) y SaveAs2
//  lo escribe con el generador de la memoria (Salida/GeneradorWord.cs), con el formato de la empresa:
//  los titulos como subtitulos y cada captura como IMAGEN VECTORIAL (EMF), como el metarchivo que pegaba
//  Excel: la dibuja CadLink con la tabla de la hoja que pone la memoria (TablaDeHoja: los valores de
//  ahora, el formato de las celdas, sin lo oculto; Salida/HojaComoImagen.cs), nitida con cualquier zoom,
//  al imprimir y en el PDF. Su tamaño es el de la macro: InlineShape.Width y Height dicen lo que mide el
//  rango (como la imagen de Excel al 100 %) y lo que la macro le pone (AjustarUltimaImagen la ajusta al
//  ancho y al alto de la pagina, hasta 1.6 veces) es lo que mide en el Word, sin pasar del ancho util.
//  Va centrada, una por pagina (el titulo de cada una lleva su salto de pagina). No se abre Word ni
//  Excel; el cuadro final de la macro dice donde quedo el archivo.
//
//  Lo que la macro hace y que solo cambia como se ve en Word (margenes, KeepWithNext, LockAspectRatio)
//  se acepta. Lo demas de Word (tablas propias, campos, encabezados) no lo usa ningun libro: CadLink dice
//  que (NoSoportadoEnCadLink).
// ============================================================================

/// <summary>Lo que se pego en el documento: la captura de un rango de una hoja (Range.CopyPicture).</summary>
internal sealed record CapturaDeRango(string Hoja, RangoCeldas Rango, IReadOnlyDictionary<(int Fila, int Columna), object?> Valores, IReadOnlyCollection<int> FilasOcultas);

/// <summary>Un parrafo del documento: su texto, su estilo (-1 Normal, -2 Titulo 1, -3 Titulo 2), y lo que se le pego.</summary>
internal sealed class ParrafoDeWord
{
    public string Texto { get; set; } = string.Empty;

    public int Estilo { get; set; } = -1;

    public bool SaltoAntes { get; set; }

    public int Alineacion { get; set; }

    public CapturaDeRango? Captura { get; set; }

    /// <summary>La tabla de la captura (la arma DocumentoWordVba.TablaDe una vez), o null.</summary>
    public TablaMemoria? Tabla { get; set; }

    /// <summary>Lo que mide la captura a lo ancho en el documento, pt (InlineShape.Width), o null: la de la pagina.</summary>
    public double? AnchoPt { get; set; }
}

/// <summary>Word.Application.</summary>
internal sealed class WordVba : ObjetoVba
{
    private readonly ExcelVba? _excel;
    private readonly List<DocumentoWordVba> _documentos = new();

    public WordVba(ExcelVba? excel) => _excel = excel;

    public override string Tipo => "Word.Application";

    internal ExcelVba? Excel => _excel;

    public override object? Leer(string miembro, ArgsVba args)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "documents":
                return new DocumentosWordVba(this, _documentos);
            case "activedocument":
                return _documentos.Count > 0 ? _documentos[^1] : throw new ErrorVba(4248, "No hay ningún documento abierto.");
            case "centimeterstopoints":
                return Doble(args, 0, "Centimeters") * 72 / 2.54;
            case "inchestopoints":
                return Doble(args, 0, "Inches") * 72;
            case "millimeterstopoints":
                return Doble(args, 0, "Millimeters") * 72 / 25.4;
            case "visible":
                return true;
            case "activate":
            case "quit":
            case "screenrefresh":
                return null;
            case "name":
                return "Microsoft Word";
            case "version":
                return "16.0";
        }

        throw new NoSoportadoEnCadLink("Word.Application." + miembro);
    }

    public override void Escribir(string miembro, ArgsVba args, object? valor)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "visible":
            case "screenupdating":
            case "displayalerts":
            case "windowstate":
                return;
        }

        throw new NoSoportadoEnCadLink("Word.Application." + miembro + " =");
    }
}

internal sealed class DocumentosWordVba : ObjetoVba
{
    private readonly WordVba _word;
    private readonly List<DocumentoWordVba> _lista;

    public DocumentosWordVba(WordVba word, List<DocumentoWordVba> lista)
    {
        _word = word;
        _lista = lista;
    }

    public override string Tipo => "Documents";

    public override object? Leer(string miembro, ArgsVba args)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "add":
            {
                var d = new DocumentoWordVba(_word);
                _lista.Add(d);
                return d;
            }

            case "count":
                return _lista.Count;
            case "":
            case "item":
            {
                var i = Vba.ALong(args[0]);
                return i >= 1 && i <= _lista.Count ? _lista[i - 1] : throw new ErrorVba(5941);
            }

            case "open":
                throw new NoSoportadoEnCadLink("abrir un documento de Word que ya existe (Documents.Open)");
        }

        throw new NoSoportadoEnCadLink("Documents." + miembro);
    }
}

/// <summary>Un documento: sus parrafos (siempre hay al menos uno, vacio, como en Word) y su pagina.</summary>
internal sealed class DocumentoWordVba : ObjetoVba
{
    private readonly WordVba _word;
    private readonly BolsaVba _pagina = new("PageSetup");

    public DocumentoWordVba(WordVba word)
    {
        _word = word;

        // Carta vertical (21.59 × 27.94 cm) con los margenes de Word.
        _pagina.Escribir("PageWidth", ArgsVba.Ninguno, 612.0);
        _pagina.Escribir("PageHeight", ArgsVba.Ninguno, 792.0);

        foreach (var m in new[] { "TopMargin", "BottomMargin", "LeftMargin", "RightMargin" })
        {
            _pagina.Escribir(m, ArgsVba.Ninguno, 72.0);
        }

        _pagina.Escribir("Orientation", ArgsVba.Ninguno, 0);
    }

    public override string Tipo => "Document";

    internal List<ParrafoDeWord> Parrafos { get; } = new() { new ParrafoDeWord() };

    /// <summary>Donde se guardo (SaveAs2), o null.</summary>
    internal string? Ruta { get; private set; }

    public override object? Leer(string miembro, ArgsVba args)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "pagesetup":
                return _pagina;
            case "paragraphs":
            {
                var p = new ParrafosWordVba(this);
                return args.Count == 0 ? p : p.Leer(string.Empty, args);
            }

            case "content":
            case "range":
                return new RangoWordVba(this, null);
            case "styles":
                return args.Count == 0 ? new BolsaVba("Styles") : new EstiloWordVba(Vba.Simple(args[0]));
            case "inlineshapes":
            {
                var s = new ImagenesWordVba(this);
                return args.Count == 0 ? s : s.Leer(string.Empty, args);
            }

            case "saveas2":
            case "saveas":
                Guardar(Texto(args, 0, "FileName"));
                return null;
            case "save":
                if (Ruta is null)
                {
                    throw new ErrorVba(4198, "El documento no se ha guardado: usa SaveAs2 con su nombre.");
                }

                Guardar(Ruta);
                return null;
            case "close":
            case "activate":
            case "select":
                return null;
            case "name":
                return Ruta is null ? "Documento1" : Path.GetFileName(Ruta);
            case "fullname":
                return Ruta ?? "Documento1";
            case "saved":
                return Ruta is not null;
            case "application":
            case "parent":
                return _word;
        }

        throw new NoSoportadoEnCadLink("Document." + miembro);
    }

    /// <summary>La tabla de la captura de un parrafo (con los valores de cuando se copio), o null si no tiene o su hoja ya no esta.</summary>
    internal TablaMemoria? TablaDe(ParrafoDeWord p)
    {
        if (p.Tabla is null && p.Captura is { } c && _word.Excel?.Formato?.Hoja(c.Hoja) is { } hoja)
        {
            p.Tabla = TablaDeHoja.Extraer(_word.Excel.Formato, hoja, c.Rango, c.Valores, c.FilasOcultas);
        }

        return p.Tabla;
    }

    /// <summary>El .docx con el generador de la memoria: titulos, textos y cada captura como su imagen vectorial.</summary>
    private void Guardar(string ruta)
    {
        // La macro arma la ruta con «\» (la de Windows); fuera de Windows (las pruebas) va con «/».
        if (!OperatingSystem.IsWindows())
        {
            ruta = ruta.Replace('\\', '/');
        }

        var memoria = new MemoriaArmada { SoloCuerpo = true };

        foreach (var p in Parrafos)
        {
            if (p.SaltoAntes)
            {
                memoria.Cuerpo.Add(new BloqueParrafo(string.Empty, TipoParrafo.SaltoDePagina));
            }

            if (p.Texto.Trim().Length > 0)
            {
                memoria.Cuerpo.Add(new BloqueParrafo(p.Texto.TrimEnd('\r', '\n'), p.Estilo is -2 or -3 ? TipoParrafo.Subtitulo : p.Alineacion == 1 ? TipoParrafo.Centrado : TipoParrafo.Normal));
            }

            if (TablaDe(p) is { } tabla)
            {
                memoria.Cuerpo.Add(new BloqueHojaComoImagen(tabla, Path.GetFileNameWithoutExtension(_word.Excel?.Ruta ?? string.Empty), p.AnchoPt ?? 0));
            }
        }

        GeneradorWord.Escribir(memoria, ruta);
        Ruta = ruta;
    }
}

internal sealed class ParrafosWordVba : ObjetoVba
{
    private readonly DocumentoWordVba _doc;

    public ParrafosWordVba(DocumentoWordVba doc) => _doc = doc;

    public override string Tipo => "Paragraphs";

    public override object? Leer(string miembro, ArgsVba args)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "count":
                return _doc.Parrafos.Count;
            case "":
            case "item":
            {
                var i = Vba.ALong(args[0]);
                return i >= 1 && i <= _doc.Parrafos.Count ? new ParrafoWordVba(_doc, _doc.Parrafos[i - 1]) : throw new ErrorVba(5941);
            }

            case "first":
                return new ParrafoWordVba(_doc, _doc.Parrafos[0]);
            case "last":
                return new ParrafoWordVba(_doc, _doc.Parrafos[^1]);
            case "add":
                _doc.Parrafos.Add(new ParrafoDeWord());
                return new ParrafoWordVba(_doc, _doc.Parrafos[^1]);
        }

        throw new NoSoportadoEnCadLink("Paragraphs." + miembro);
    }
}

internal sealed class ParrafoWordVba : ObjetoVba, IRecibeObjetos
{
    private readonly DocumentoWordVba _doc;
    private readonly ParrafoDeWord _p;

    public ParrafoWordVba(DocumentoWordVba doc, ParrafoDeWord p)
    {
        _doc = doc;
        _p = p;
    }

    public override string Tipo => "Paragraph";

    public override object? Leer(string miembro, ArgsVba args) => miembro.ToLowerInvariant() switch
    {
        "range" => new RangoWordVba(_doc, _p),
        "alignment" => _p.Alineacion,
        "format" => new FormatoDeParrafoVba(_p),
        _ => throw new NoSoportadoEnCadLink("Paragraph." + miembro),
    };

    public override void Escribir(string miembro, ArgsVba args, object? valor)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "alignment":
                _p.Alineacion = Vba.ALong(valor);
                return;
            case "style":
                _p.Estilo = EstiloWordVba.Numero(valor);
                return;
            case "keepwithnext":
            case "spacebefore":
            case "spaceafter":
                return;
        }

        throw new NoSoportadoEnCadLink("Paragraph." + miembro + " =");
    }
}

/// <summary>El Range de Word: el de un parrafo, o (p null) el de todo el documento (Content).</summary>
internal sealed class RangoWordVba : ObjetoVba, IRecibeObjetos
{
    private readonly DocumentoWordVba _doc;
    private readonly ParrafoDeWord? _p;

    public RangoWordVba(DocumentoWordVba doc, ParrafoDeWord? p)
    {
        _doc = doc;
        _p = p;
    }

    public override string Tipo => "Range";

    public override bool TienePorOmision => true;

    private ParrafoDeWord Parrafo => _p ?? _doc.Parrafos[^1];

    public override object? Leer(string miembro, ArgsVba args)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "":
            case "text":
                // Como Word: el texto del parrafo con su marca de fin («\r»).
                return _p is null ? string.Concat(_doc.Parrafos.Select(x => x.Texto + "\r")) : _p.Texto + "\r";
            case "insertparagraphafter":
                _doc.Parrafos.Add(new ParrafoDeWord());
                return null;
            case "insertafter":
                Parrafo.Texto += Texto(args, 0, "Text");
                return null;
            case "insertbefore":
                Parrafo.Texto = Texto(args, 0, "Text") + Parrafo.Texto;
                return null;
            case "collapse":
            case "select":
                return null;
            case "paste":
            case "pastespecial":
                Parrafo.Captura = (_doc.Leer("Application", ArgsVba.Ninguno) as WordVba)?.Excel?.Captura
                                  ?? throw new ErrorVba(4605, "No hay nada copiado para pegar (Range.CopyPicture antes).");
                return null;
            case "paragraphformat":
                return new FormatoDeParrafoVba(Parrafo);
            case "font":
                return new BolsaVba("Font");
            case "style":
                return new EstiloWordVba(Parrafo.Estilo);
            case "inlineshapes":
                return new ImagenesWordVba(_doc);
        }

        throw new NoSoportadoEnCadLink("Word Range." + miembro);
    }

    public override void Escribir(string miembro, ArgsVba args, object? valor)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "":
            case "text":
            {
                // Un texto con «\r» o vbCrLf parte el parrafo, como en Word.
                var t = Vba.ACadena(valor).Replace("\r\n", "\r").Replace('\n', '\r');
                var partes = t.Split('\r');
                Parrafo.Texto = partes[0];
                var i = _doc.Parrafos.IndexOf(Parrafo);

                for (var k = 1; k < partes.Length; k++)
                {
                    if (k == partes.Length - 1 && partes[k].Length == 0)
                    {
                        break;
                    }

                    _doc.Parrafos.Insert(i + k, new ParrafoDeWord { Texto = partes[k], Estilo = Parrafo.Estilo });
                }

                return;
            }

            case "style":
                Parrafo.Estilo = EstiloWordVba.Numero(valor);
                return;
        }

        throw new NoSoportadoEnCadLink("Word Range." + miembro + " =");
    }
}

internal sealed class FormatoDeParrafoVba : ObjetoVba
{
    private readonly ParrafoDeWord _p;

    public FormatoDeParrafoVba(ParrafoDeWord p) => _p = p;

    public override string Tipo => "ParagraphFormat";

    public override object? Leer(string miembro, ArgsVba args) => miembro.ToLowerInvariant() switch
    {
        "pagebreakbefore" => _p.SaltoAntes,
        "alignment" => _p.Alineacion,
        _ => 0,
    };

    public override void Escribir(string miembro, ArgsVba args, object? valor)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "pagebreakbefore":
                _p.SaltoAntes = Vba.ABooleano(valor);
                return;
            case "alignment":
                _p.Alineacion = Vba.ALong(valor);
                return;
        }

        // KeepWithNext, SpaceBefore, LineSpacing...: solo como se ve.
    }
}

/// <summary>doc.Styles(wdStyleHeading1): un estilo de Word por su numero (-1 Normal, -2 Titulo 1, -3 Titulo 2) o su nombre.</summary>
internal sealed class EstiloWordVba : ObjetoVba
{
    public EstiloWordVba(object? cual) => Numero_ = Numero(cual);

    private int Numero_ { get; }

    public override string Tipo => "Style";

    public override object? Leer(string miembro, ArgsVba args) => miembro.ToLowerInvariant() switch
    {
        "namelocal" or "name" or "" => Numero_ switch { -2 => "Título 1", -3 => "Título 2", _ => "Normal" },
        _ => throw new NoSoportadoEnCadLink("Style." + miembro),
    };

    internal static int Numero(object? v)
    {
        switch (Vba.Simple(v))
        {
            case EstiloWordVba e:
                return e.Numero_;
            case string s:
                var t = s.ToLowerInvariant();
                return t.Contains("1", StringComparison.Ordinal) && (t.Contains("título") || t.Contains("titulo") || t.Contains("heading")) ? -2
                    : t.Contains("2", StringComparison.Ordinal) && (t.Contains("título") || t.Contains("titulo") || t.Contains("heading")) ? -3 : -1;
            case null:
                return -1;
            default:
                return Vba.ALong(Vba.Simple(v));
        }
    }
}

/// <summary>InlineShapes: las capturas pegadas (para ajustarles el tamaño, como hace la macro).</summary>
internal sealed class ImagenesWordVba : ObjetoVba
{
    private readonly DocumentoWordVba _doc;

    public ImagenesWordVba(DocumentoWordVba doc) => _doc = doc;

    public override string Tipo => "InlineShapes";

    public override object? Leer(string miembro, ArgsVba args)
    {
        var lista = _doc.Parrafos.Where(p => p.Captura is not null).ToList();

        return miembro.ToLowerInvariant() switch
        {
            "count" => lista.Count,
            "" or "item" => Vba.ALong(args[0]) is var i && i >= 1 && i <= lista.Count ? new ImagenWordVba(_doc, lista[i - 1]) : throw new ErrorVba(5941),
            _ => throw new NoSoportadoEnCadLink("InlineShapes." + miembro),
        };
    }
}

/// <summary>
/// Una captura pegada. Su tamaño de inicio es el del rango (pt, como la imagen de Excel al 100 %); lo que le pone la macro es lo
/// que mide en el Word (con su proporcion: LockAspectRatio, como lo deja Word al pegar una imagen).
/// </summary>
internal sealed class ImagenWordVba : ObjetoVba
{
    private readonly ParrafoDeWord _p;
    private readonly double _anchoRango;
    private readonly double _altoRango;

    public ImagenWordVba(DocumentoWordVba doc, ParrafoDeWord p)
    {
        _p = p;
        var t = doc.TablaDe(p);
        _anchoRango = Math.Max(1, t?.AnchoTotalPt ?? 468);
        _altoRango = Math.Max(1, t?.Filas.Sum(f => f.AltoPt) ?? 300);
    }

    public override string Tipo => "InlineShape";

    private double Ancho => _p.AnchoPt ?? _anchoRango;

    private double Alto => Ancho * _altoRango / _anchoRango;

    public override object? Leer(string miembro, ArgsVba args) => miembro.ToLowerInvariant() switch
    {
        "width" => Ancho,
        "height" => Alto,
        "lockaspectratio" => -1,
        "range" => null,
        _ => throw new NoSoportadoEnCadLink("InlineShape." + miembro),
    };

    public override void Escribir(string miembro, ArgsVba args, object? valor)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "width":
                _p.AnchoPt = Math.Max(1, Vba.ADouble(valor));
                return;
            case "height":
                _p.AnchoPt = Math.Max(1, Vba.ADouble(valor)) * _anchoRango / _altoRango;
                return;
            case "lockaspectratio":
                return;
        }

        throw new NoSoportadoEnCadLink("InlineShape." + miembro + " =");
    }

    public override string ToString() => _p.Captura?.Hoja ?? string.Empty;
}
