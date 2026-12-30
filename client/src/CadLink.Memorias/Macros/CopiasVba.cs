using System.Globalization;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Proyecto;

namespace CadLink.Memorias.Macros;

// ============================================================================
//  LAS COPIAS DE UN LIBRO DESDE UNA MACRO DE CADLINK: CreateObject("CadLink.Copias")
//
//  «DISEÑAR TODAS LAS TRABES» deja cada trabe en su propio libro, una copia del libro de trabes con la hoja
//  TRABE de esa trabe, como las que hace el usuario con «Copia nueva» (una por trabe). Así cada diseño se
//  abre, se cambia y se recalcula aparte, entra a la memoria como cualquier copia (en su sección, junto a
//  las otras copias del mismo libro) y sale a Excel con sus fórmulas y sus macros. «AGREGAR TRABE» hace una
//  copia de la hoja de la empresa para llenarla a mano. Las macros piden aquí lo que Excel no tiene:
//
//      Set copias = CreateObject("CadLink.Copias")
//      If copias.Hay Then ...                         ' si CadLink sabe dónde van (la App sí; otro anfitrión, no)
//      Set d = copias.Disenos("TRABE", "F6")          ' nombre (lo que dice esa celda) → archivo, de las copias que ya hay
//      ruta = copias.Ruta("T25X50")                   ' dónde iría una copia nueva: «… - T25X50.xlsm», sin pisar otra
//      copias.Guardar ruta, "T25X50"                  ' este libro, tal como está ahora, en esa copia (SaveCopyAs)
//      copias.DeLaPlantilla ruta, "TR-1", "TRABE", Array("F6", "TR-1", "F7", "")   ' la hoja de la empresa con esos datos
//      If copias.EsElEjemplo("TRABE", "F6,F7,AU7:AV17") Then ...   ' este libro todavía tiene ahí los datos de la hoja de la empresa
//      d = copias.Diferencia("TRABE", "F6,F7,AU7:AV17")             ' "" si es el ejemplo; si no, la primera celda distinta
//
//  Dónde van lo dice el anfitrión (IAnfitrionVba.CarpetaDeCopias): la carpeta de las hojas de la memoria abierta
//  o la de las copias sueltas. Al terminar cada copia se le avisa (CopiaLista) para que la agregue a la memoria.
//  El libro de la macro no cambia: su cálculo sigue pendiente de guardar en su archivo (EscritorLibro, como copia).
//  «Es el ejemplo» lo decide Proyecto/DatosDeEjemplo.cs (la misma regla para todos los libros): los botones de trabes
//  usan este libro para la primera trabe solo si todavía tiene la trabe de ejemplo de la hoja de la empresa.
//
//  Escrito desde cero para CadLink. No es de Excel: allá el CreateObject da el error 429, pero los módulos que
//  lo usan nunca están en el libro ni corren en Excel.
// ============================================================================

/// <summary>CreateObject("CadLink.Copias"): las copias de un libro que hacen los botones de CadLink.</summary>
public sealed class CopiasVba : ObjetoVba
{
    /// <summary>El nombre con que se crea.</summary>
    public const string Clase = "CadLink.Copias";

    private static readonly string[] Miembros = { "Hay", "Carpeta", "Disenos", "Ruta", "Guardar", "DeLaPlantilla", "EsElEjemplo", "Diferencia" };

    private readonly ExcelVba? _excel;
    private readonly IAnfitrionVba _anfitrion;

    internal CopiasVba(ExcelVba? excel, IAnfitrionVba anfitrion)
    {
        _excel = excel;
        _anfitrion = anfitrion;
    }

    public override string Tipo => "CadLinkCopias";

    public override bool Tiene(string miembro) => Miembros.Contains(miembro, StringComparer.OrdinalIgnoreCase);

    public override object? Leer(string miembro, ArgsVba args)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "hay":
                return Carpeta() is not null && _excel is not null;
            case "carpeta":
                return Carpeta() ?? string.Empty;
            case "disenos":
                return Disenos(Texto(args, 0, "Hoja"), Texto(args, 1, "Celda"));
            case "ruta":
                return Ruta(Texto(args, 0, "Nombre"));
            case "guardar":
                return Guardar(Texto(args, 0, "Ruta"), Texto(args, 1, "Nombre"));
            case "delaplantilla":
                return DeLaPlantilla(Texto(args, 0, "Ruta"), Texto(args, 1, "Nombre"), Texto(args, 2, "Hoja"), args.Arg(3, "Datos"));
            case "eselejemplo":
                return Diferencia(Texto(args, 0, "Hoja"), Texto(args, 1, "Celdas")).Length == 0;
            case "diferencia":
                return Diferencia(Texto(args, 0, "Hoja"), Texto(args, 1, "Celdas"));
        }

        throw NoAdmite(miembro);
    }

    private string? Carpeta() => _anfitrion.CarpetaDeCopias() is { Length: > 0 } c ? c : null;

    private string Libro => _excel?.Ruta ?? throw new ErrorVba(1004, "CadLink.Copias: no hay libro.");

    private string CarpetaOError() =>
        Carpeta() ?? throw new ErrorVba(1004, "CadLink.Copias: aquí no se pueden hacer copias del libro (no hay dónde ponerlas).");

    /// <summary>El nombre de las copias: el de la hoja de la empresa (o el del libro) y su extensión.</summary>
    private (string Base, string Extension) NombreBase()
    {
        var de = _anfitrion.PlantillaDelLibro() is { Length: > 0 } p ? p : Libro;
        return (Path.GetFileNameWithoutExtension(de), Path.GetExtension(Libro));
    }

    /// <summary>
    /// Ruta(nombre): dónde iría una copia nueva para ese elemento, «… - T25X50.xlsm» en la carpeta de las copias, sin pisar un
    /// archivo que ya esté («… - T25X50 (2).xlsm»). Lo que Windows no deja en un nombre de archivo se cambia por «-».
    /// </summary>
    internal string Ruta(string nombre)
    {
        var carpeta = CarpetaOError();
        var (b, ext) = NombreBase();
        var limpio = ParaArchivo(nombre);
        var destino = Path.Combine(carpeta, $"{b} - {limpio}{ext}");

        for (var n = 2; File.Exists(destino) || string.Equals(Path.GetFullPath(destino), Path.GetFullPath(Libro), StringComparison.OrdinalIgnoreCase); n++)
        {
            destino = Path.Combine(carpeta, $"{b} - {limpio} ({n}){ext}");
        }

        return destino;
    }

    /// <summary>«T 25/50» → «T 25-50»: lo que Windows no deja en un nombre de archivo, y sin espacios de más.</summary>
    internal static string ParaArchivo(string nombre)
    {
        var t = new string(nombre.Trim().Select(c => c is '\\' or '/' or ':' or '*' or '?' or '"' or '<' or '>' or '|' || char.IsControl(c) ? '-' : c).ToArray());
        t = string.Join(" ", t.Split(' ', StringSplitOptions.RemoveEmptyEntries)).TrimEnd('.');
        return t.Length == 0 ? "copia" : t.Length > 60 ? t[..60].TrimEnd() : t;
    }

    /// <summary>
    /// Disenos(hoja, celda): las copias de este libro que ya están en la carpeta (las que empiezan con su nombre, menos este
    /// libro), por lo que dice esa celda de esa hoja en cada una («T25X50» en TRABE!F6). Un Scripting.Dictionary nombre → archivo;
    /// si dos copias dicen lo mismo, la primera por nombre de archivo.
    /// </summary>
    private DiccionarioVba Disenos(string hoja, string celda)
    {
        var r = new DiccionarioVba();

        if (Carpeta() is not { } carpeta || !Directory.Exists(carpeta) || !LibroConFormatoReferencia(celda, out var fila, out var col))
        {
            return r;
        }

        var (b, ext) = NombreBase();
        var propio = Path.GetFullPath(Libro);

        foreach (var archivo in Directory.GetFiles(carpeta, "*" + ext).OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
        {
            var nombre = Path.GetFileNameWithoutExtension(archivo);

            if (!nombre.StartsWith(b, StringComparison.OrdinalIgnoreCase) || string.Equals(Path.GetFullPath(archivo), propio, StringComparison.OrdinalIgnoreCase)
                || nombre.StartsWith("~$", StringComparison.Ordinal))
            {
                continue;
            }

            string dice;

            try
            {
                dice = Convert.ToString(ValorDe(archivo, hoja, fila, col), CultureInfo.InvariantCulture)?.Trim() ?? string.Empty;
            }
            catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or InvalidOperationException
                                          or System.Xml.XmlException or ArgumentException)
            {
                _anfitrion.Anotar($"CadLink.Copias: no se pudo leer {archivo}: {e.Message}");
                continue;
            }

            if (dice.Length > 0 && !(bool)r.Leer("Exists", ArgsVba.De(dice))!)
            {
                r.Leer("Add", ArgsVba.De(dice, archivo));
            }
        }

        return r;
    }

    private static bool LibroConFormatoReferencia(string celda, out int fila, out int col) =>
        LibroConFormato.Referencia(celda, out fila, out col) && fila > 0 && col > 0;

    /// <summary>Lo que dice una celda de otro libro, como lo guardó (el valor de la fórmula o el dato).</summary>
    private static object? ValorDe(string archivo, string hoja, int fila, int col) => LibroCalculo.Abrir(archivo).Valor(hoja, fila, col);

    /// <summary>
    /// Guardar(ruta, nombre): este libro, como está ahora (lo que escribió la macro, sus fórmulas calculadas, sus macros de
    /// siempre), en esa copia (SaveCopyAs); si ya existe, se reemplaza. El libro de la macro sigue igual y lo suyo pendiente de
    /// guardar en su archivo. Devuelve la ruta.
    /// </summary>
    private string Guardar(string ruta, string nombre)
    {
        var excel = _excel ?? throw new ErrorVba(1004, "CadLink.Copias: no hay libro.");
        Dentro(ruta);
        var nueva = !File.Exists(ruta);
        Directory.CreateDirectory(Path.GetDirectoryName(ruta)!);
        EscritorLibro.Guardar(excel.Calculo, excel.Ruta, ruta, comoCopia: true);
        File.SetAttributes(ruta, File.GetAttributes(ruta) & ~FileAttributes.ReadOnly);
        _anfitrion.CopiaLista(ruta, nombre, nueva);
        return ruta;
    }

    /// <summary>
    /// DeLaPlantilla(ruta, nombre, hoja, datos): la hoja de la empresa de este libro (o este libro tal como está en su archivo,
    /// si no se sabe cuál es) en esa copia nueva, con «datos» escritos en esa hoja: Array("F6", "TR-1", "F7", ""), celda y dato.
    /// Devuelve la ruta.
    /// </summary>
    private string DeLaPlantilla(string ruta, string nombre, string hoja, object? datos)
    {
        Dentro(ruta);

        if (File.Exists(ruta))
        {
            throw new ErrorVba(58, $"Ya existe el archivo {ruta}.");
        }

        var plantilla = _anfitrion.PlantillaDelLibro() is { Length: > 0 } p && File.Exists(p) ? p : Libro;
        Directory.CreateDirectory(Path.GetDirectoryName(ruta)!);
        File.Copy(plantilla, ruta);
        File.SetAttributes(ruta, File.GetAttributes(ruta) & ~FileAttributes.ReadOnly);

        if (Vba.Simple(datos) is ArregloVba a && a.Datos.Length >= 2)
        {
            var c = LibroCalculo.Abrir(ruta);

            for (var i = 0; i + 1 < a.Datos.Length; i += 2)
            {
                if (!LibroConFormato.Referencia(Vba.ACadena(a.Datos[i]), out var f, out var col))
                {
                    continue;
                }

                var v = Vba.Simple(a.Datos[i + 1]);
                var texto = v is double d ? d.ToString("R", CultureInfo.InvariantCulture) : Vba.ACadena(v);

                if (!c.Escribir(hoja, f, col, texto, out var error))
                {
                    throw new ErrorVba(1004, $"CadLink.Copias: no se pudo escribir {hoja}!{Vba.ACadena(a.Datos[i])}: {error}");
                }
            }

            c.Guardar(ruta);
        }

        _anfitrion.CopiaLista(ruta, nombre, true);
        return ruta;
    }

    /// <summary>
    /// Diferencia(hoja, celdas): "" si este libro, como está ahora, tiene en esas celdas de esa hoja (o en toda, con "") los
    /// datos de su hoja de la empresa (DatosDeEjemplo); si no, lo primero que tiene distinto («TRABE!F25 = 30 (la hoja de la
    /// empresa: 25)»). Sin hoja de la empresa conocida, o si este libro es ella misma, no se sabe y se dice: así los botones
    /// no escriben encima de algo que no saben qué es.
    /// </summary>
    private string Diferencia(string hoja, string celdas)
    {
        var excel = _excel ?? throw new ErrorVba(1004, "CadLink.Copias: no hay libro.");

        if (_anfitrion.PlantillaDelLibro() is not { Length: > 0 } p || !File.Exists(p))
        {
            return "no se sabe cuál es la hoja de la empresa de este libro";
        }

        if (string.Equals(Path.GetFullPath(p), Path.GetFullPath(Libro), StringComparison.OrdinalIgnoreCase))
        {
            return "este libro es la hoja de la empresa misma";
        }

        try
        {
            return DatosDeEjemplo.Diferencia(excel.Calculo, LibroCalculo.Abrir(p), hoja, DatosDeEjemplo.Celdas(celdas)) ?? string.Empty;
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or InvalidOperationException
                                      or System.Xml.XmlException or ArgumentException)
        {
            _anfitrion.Anotar($"CadLink.Copias: no se pudo leer la hoja de la empresa {p}: {e.Message}");
            return "no se pudo leer la hoja de la empresa: " + e.Message;
        }
    }

    /// <summary>Una copia solo va en la carpeta de las copias: una macro no escribe archivos en otra parte.</summary>
    private void Dentro(string ruta)
    {
        var carpeta = Path.GetFullPath(CarpetaOError()).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var completa = Path.GetFullPath(ruta);

        if (!string.Equals(Path.GetDirectoryName(completa), carpeta, StringComparison.OrdinalIgnoreCase)
            || string.Equals(completa, Path.GetFullPath(Libro), StringComparison.OrdinalIgnoreCase))
        {
            throw new ErrorVba(75, $"CadLink.Copias: una copia va en {carpeta} y no puede ser el libro mismo ({ruta}).");
        }
    }
}
