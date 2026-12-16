using CadLink.Memorias.Excel;
using CadLink.Memorias.Proyecto;

namespace CadLink.Memorias.Salida;

// ============================================================================
//  DEL PROYECTO AL DOCUMENTO
//
//  Recorre las secciones que salen, numera, sustituye los campos y, donde la seccion tiene
//  un libro de Excel, lee sus hojas y las convierte en tablas. El resultado (MemoriaArmada)
//  es lo mismo para la vista previa y para el Word: los dos generadores solo lo pintan, asi
//  que lo que se ve en pantalla es lo que sale en el archivo.
//
//  Los libros se guardan en memoria mientras no cambie su fecha ni su tamaño: con la vista
//  previa al dia se arma el documento cada vez que se teclea algo, y releer la revision de
//  muros (20 MB) en cada tecla no es opcion.
// ============================================================================

public abstract record Bloque;

/// <summary>Un titulo numerado. «Id» es el de la seccion, para saltar a ella desde la lista.</summary>
public sealed record BloqueTitulo(int Nivel, string Numero, string Texto, string Id) : Bloque;

public enum TipoParrafo
{
    Normal,
    Subtitulo,
    Vineta,
    Centrado,
}

public sealed record BloqueParrafo(string Texto, TipoParrafo Tipo) : Bloque;

/// <summary>Los calculos de una hoja. «SaltoAntes»: empieza en pagina nueva.</summary>
public sealed record BloqueTabla(TablaMemoria Tabla, string Libro, bool SaltoAntes) : Bloque;

/// <summary>Una figura con su numero («1.3») y su pie.</summary>
public sealed record BloqueImagen(string Ruta, string Numero, string Pie) : Bloque;

/// <summary>Un aviso para quien edita (falta el libro, la hoja no existe...). No sale en el Word.</summary>
public sealed record BloqueAviso(string Texto) : Bloque;

public sealed class MemoriaArmada
{
    public DatosMemoria Datos { get; init; } = new();
    public List<BloqueTitulo> Indice { get; } = new();
    public List<BloqueImagen> Figuras { get; } = new();
    public List<Bloque> Cuerpo { get; } = new();
    public List<string> Avisos { get; } = new();
}

/// <summary>Un rango que conviene leer de Excel en vivo, si el libro esta abierto.</summary>
public readonly record struct PedidoEnVivo(string Ruta, string Hoja, RangoCeldas Rango);

public sealed class ArmadorMemoria
{
    private readonly object _candado = new();
    private readonly Dictionary<string, (DateTime Fecha, long Tamano, LibroConFormato Libro)> _cache =
        new(StringComparer.OrdinalIgnoreCase);

    public ArmadorMemoria(string carpeta) => Carpeta = carpeta;

    /// <summary>La carpeta de la memoria: contra ella se resuelven las rutas relativas.</summary>
    public string Carpeta { get; set; }

    /// <summary>Normaliza una ruta para usarla de clave (los pedidos en vivo y la cache).</summary>
    public static string Clave(string ruta) => Path.GetFullPath(ruta).ToLowerInvariant();

    /// <summary>El libro leido (de la cache si no ha cambiado), o null con el motivo.</summary>
    public LibroConFormato? Libro(string ruta, out string? error)
    {
        error = null;

        if (!File.Exists(ruta))
        {
            error = $"No se encontró el libro «{Path.GetFileName(ruta)}» en la carpeta de la memoria.";
            return null;
        }

        var fi = new FileInfo(ruta);

        lock (_candado)
        {
            if (_cache.TryGetValue(ruta, out var c) && c.Fecha == fi.LastWriteTimeUtc && c.Tamano == fi.Length)
            {
                return c.Libro;
            }
        }

        try
        {
            var libro = LibroConFormato.Abrir(ruta);

            lock (_candado)
            {
                _cache[ruta] = (fi.LastWriteTimeUtc, fi.Length, libro);
            }

            return libro;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or System.Xml.XmlException)
        {
            // Excel escribe el archivo en varios pasos al guardar: si se lee justo a la mitad,
            // falla. Se usa la version anterior si la hay; el vigilante volvera a pedirlo.
            lock (_candado)
            {
                if (_cache.TryGetValue(ruta, out var c))
                {
                    return c.Libro;
                }
            }

            error = $"No se pudo leer «{Path.GetFileName(ruta)}»: {ex.Message}";
            return null;
        }
    }

    /// <summary>Olvida un libro de la cache (cuando el vigilante ve que cambio).</summary>
    public void Olvidar(string ruta)
    {
        lock (_candado)
        {
            _cache.Remove(ruta);
        }
    }

    /// <summary>Los rangos de las hojas que salen en la memoria, para pedirlos a Excel en vivo.</summary>
    public List<PedidoEnVivo> Pedidos(ProyectoMemoria p)
    {
        var lista = new List<PedidoEnVivo>();

        foreach (var s in EditorMemoria.Visibles(p))
        {
            if (s.Fuente is not { } f || f.Hojas.Count == 0 || string.IsNullOrWhiteSpace(f.Archivo))
            {
                continue;
            }

            var ruta = ArchivoMemoria.Absoluta(Carpeta, f.Archivo);
            var libro = Libro(ruta, out _);

            if (libro is null)
            {
                continue;
            }

            foreach (var h in f.Hojas)
            {
                var hoja = libro.Hoja(h.Nombre);

                if (hoja is null)
                {
                    continue;
                }

                foreach (var r in TablaDeHoja.Rangos(libro, hoja, h.Rango))
                {
                    lista.Add(new PedidoEnVivo(ruta, hoja.Nombre, r));
                }
            }
        }

        return lista;
    }

    /// <summary>
    /// Arma el documento. «vivos» trae, por pedido, los valores que Excel tiene ahora mismo
    /// (clave = Clave(ruta) | hoja | rango); puede ser null.
    /// </summary>
    public MemoriaArmada Armar(ProyectoMemoria p,
        IReadOnlyDictionary<string, IReadOnlyDictionary<(int Fila, int Columna), object?>>? vivos = null)
    {
        var doc = new MemoriaArmada { Datos = p.Datos };
        var visibles = EditorMemoria.Visibles(p);
        var numeros = EditorMemoria.Numerar(new ProyectoMemoria { Secciones = visibles });
        var capitulo = "1";
        var figura = 0;

        foreach (var s in visibles)
        {
            var numero = numeros.TryGetValue(s, out var n) ? n : string.Empty;
            var titulo = Campos.Sustituir(s.Titulo, p.Datos).Trim();
            var bt = new BloqueTitulo(Math.Clamp(s.Nivel, 1, 3), numero, titulo, s.Id);
            doc.Cuerpo.Add(bt);
            doc.Indice.Add(bt);

            if (s.Nivel <= 1)
            {
                capitulo = numero;
                figura = 0;
            }

            foreach (var par in Parrafos(Campos.Sustituir(s.Texto, p.Datos)))
            {
                doc.Cuerpo.Add(par);
            }

            foreach (var img in s.Imagenes)
            {
                var ruta = ArchivoMemoria.Absoluta(Carpeta, img.Archivo);

                if (!File.Exists(ruta))
                {
                    Avisar(doc, $"{numero} {titulo}: no se encontró la imagen «{img.Archivo}».");
                    continue;
                }

                figura++;
                var bi = new BloqueImagen(ruta, $"{capitulo}.{figura}", Campos.Sustituir(img.Pie, p.Datos).Trim());
                doc.Cuerpo.Add(bi);
                doc.Figuras.Add(bi);
            }

            if (s.Fuente is { } f && f.Hojas.Count > 0)
            {
                AgregarCalculos(doc, s, f, numero, titulo, vivos);
            }
        }

        return doc;
    }

    private void AgregarCalculos(MemoriaArmada doc, SeccionMemoria s, FuenteExcel f, string numero, string titulo,
        IReadOnlyDictionary<string, IReadOnlyDictionary<(int Fila, int Columna), object?>>? vivos)
    {
        if (string.IsNullOrWhiteSpace(f.Archivo))
        {
            Avisar(doc, $"{numero} {titulo}: la sección no tiene libro de Excel.");
            return;
        }

        var ruta = ArchivoMemoria.Absoluta(Carpeta, f.Archivo);
        var libro = Libro(ruta, out var error);

        if (libro is null)
        {
            Avisar(doc, $"{numero} {titulo}: {error}");
            return;
        }

        var primera = true;

        foreach (var h in f.Hojas)
        {
            var hoja = libro.Hoja(h.Nombre);

            if (hoja is null)
            {
                Avisar(doc, $"{numero} {titulo}: el libro «{Path.GetFileName(ruta)}» no tiene la hoja «{h.Nombre}».");
                continue;
            }

            var rangos = TablaDeHoja.Rangos(libro, hoja, h.Rango);

            if (rangos.Count == 0)
            {
                Avisar(doc, $"{numero} {titulo}: la hoja «{h.Nombre}» está vacía.");
                continue;
            }

            foreach (var r in rangos)
            {
                IReadOnlyDictionary<(int Fila, int Columna), object?>? enVivo = null;
                vivos?.TryGetValue(ClaveVivo(ruta, hoja.Nombre, r), out enVivo);

                var tabla = TablaDeHoja.Extraer(libro, hoja, r, enVivo);

                // La primera hoja de la seccion va pegada a su titulo; las demas, con
                // «una hoja por pagina», empiezan en pagina nueva como al imprimir.
                doc.Cuerpo.Add(new BloqueTabla(tabla, Path.GetFileName(ruta), f.HojaPorPagina && !primera));
                primera = false;

                if (tabla.FormulasSinValor > 0 && enVivo is null)
                {
                    Avisar(doc, $"{numero} {titulo}: la hoja «{h.Nombre}» tiene {tabla.FormulasSinValor} fórmulas sin resultado guardado. " +
                                "Ábrela en Excel (botón «Abrir en Excel») y guárdala: los resultados aparecen en cuanto Excel calcula.");
                }

                if (tabla.Recortada)
                {
                    Avisar(doc, $"{numero} {titulo}: la hoja «{h.Nombre}» tiene más de {TablaDeHoja.MaximoFilas} renglones visibles; " +
                                "se copiaron los primeros. Indica un rango para elegir cuáles.");
                }
            }
        }
    }

    public static string ClaveVivo(string ruta, string hoja, RangoCeldas r) => $"{Clave(ruta)}|{hoja}|{r}";

    private static void Avisar(MemoriaArmada doc, string texto)
    {
        doc.Avisos.Add(texto);
        doc.Cuerpo.Add(new BloqueAviso(texto));
    }

    /// <summary>Convierte el texto editado en parrafos, segun las marcas «# », «- » y «> ».</summary>
    public static IEnumerable<BloqueParrafo> Parrafos(string texto)
    {
        foreach (var crudo in (texto ?? string.Empty).Replace("\r\n", "\n").Split('\n'))
        {
            var linea = crudo.TrimEnd();

            if (linea.Trim().Length == 0)
            {
                continue;
            }

            var t = linea.TrimStart();

            if (t.StartsWith("# ", StringComparison.Ordinal))
            {
                yield return new BloqueParrafo(t[2..].Trim(), TipoParrafo.Subtitulo);
            }
            else if (t.StartsWith("- ", StringComparison.Ordinal) || t.StartsWith("* ", StringComparison.Ordinal) || t.StartsWith("• ", StringComparison.Ordinal))
            {
                yield return new BloqueParrafo(t[2..].Trim(), TipoParrafo.Vineta);
            }
            else if (t.StartsWith("> ", StringComparison.Ordinal))
            {
                yield return new BloqueParrafo(t[2..].Trim(), TipoParrafo.Centrado);
            }
            else
            {
                yield return new BloqueParrafo(t, TipoParrafo.Normal);
            }
        }
    }
}
