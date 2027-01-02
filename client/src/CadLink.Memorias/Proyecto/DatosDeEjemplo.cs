using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace CadLink.Memorias.Proyecto;

// ============================================================================
//  ¿EL LIBRO TODAVIA TIENE LOS DATOS DE EJEMPLO DE SU PLANTILLA?
//
//  El usuario: «la memoria debe llevar siempre una seccion del modelo, ninguna de ejemplo». Cada libro
//  de Plantillas/Hojas trae datos de ejemplo (la trabe T-1 de 25 × 50, las tablas de un modelo de
//  ETABS...). Una copia que nadie lleno no va en la memoria: en su lugar la vista previa y el editor
//  dicen que tiene los datos de ejemplo.
//
//  LA REGLA. Un libro tiene los datos de su plantilla si tiene las mismas hojas (por nombre) y, en todas
//  ellas (tambien las ocultas, donde las macros dejan lo que leen de ETABS), lo mismo escrito en cada
//  celda: el mismo valor en las celdas con un dato y una formula donde la plantilla tiene formula. Lo
//  que NO cuenta como dato:
//    - los resultados de las formulas (Excel o CadLink pudieron recalcular y guardar sin que cambiara
//      ningun dato: sigue siendo el ejemplo) y el texto de la formula (nadie la cambia para llenar
//      una hoja; una celda con formula que se forzo a mano ya no tiene formula, y eso SI cuenta);
//    - el formato, los renglones y columnas ocultos (las macros los muestran y ocultan), el area de
//      impresion, la hoja activa, el zoom, el orden de las hojas.
//  Por eso los libros que se llenan con macros (MODOS DE VIBRACION, el de sismo, LEER DE ETABS) dejan de
//  ser el ejemplo en cuanto la macro escribe lo que leyo del modelo, y los de una sola hoja de datos
//  igual que los de varias: lo que se compara es el libro entero.
//
//  Si no se puede decidir (no esta la plantilla, no se puede leer alguno de los dos), el libro SALE:
//  esconder calculos de verdad seria peor que dejar pasar un ejemplo. Una plantilla que se actualizo
//  despues de copiar el libro ya no es igual a la copia, y la copia sale.
//
//  Rapidez: una copia recien hecha es igual byte por byte a su plantilla (se decide sin leer nada); una
//  hoja que no cambio tiene el mismo CRC en el zip y no se lee (de la plantilla solo se leen las hojas
//  que cambiaron en alguna copia); las huellas de la plantilla se guardan mientras no cambie el archivo,
//  y la respuesta de cada copia, mientras no cambie ninguno de los dos.
// ============================================================================

public static partial class DatosDeEjemplo
{
    private static readonly object Candado = new();

    // Por par (copia, plantilla): la fecha y el tamaño de los dos y la respuesta (null = el ejemplo).
    private static readonly Dictionary<(string, string), (long, long, long, long, string? Diferencia)> Respuestas = new();

    // Por plantilla: su fecha, su tamaño, sus hojas y las huellas de las que ya se leyeron.
    private static readonly Dictionary<string, (long Fecha, long Tamano, Libro Hojas, Dictionary<string, byte[]> Huellas)> Plantillas = new(StringComparer.Ordinal);

    /// <summary>
    /// El libro tiene los datos de ejemplo de su plantilla: las mismas hojas y lo mismo escrito en cada celda (ver el
    /// encabezado del archivo). False si se lleno algo, o si no se puede saber (falta uno de los dos, no se puede leer).
    /// </summary>
    public static bool EsElEjemplo(string rutaLibro, string rutaPlantilla) => Diferencia(rutaLibro, rutaPlantilla) is null;

    /// <summary>
    /// Null si el libro tiene los datos de su plantilla; si no, lo primero que cambio («TRABE!F6: "T-1" (en la plantilla
    /// "TRABE 1")») o por que no se pudo comparar.
    /// </summary>
    public static string? Diferencia(string rutaLibro, string rutaPlantilla)
    {
        ArgumentNullException.ThrowIfNull(rutaLibro);
        ArgumentNullException.ThrowIfNull(rutaPlantilla);
        var fl = Info(rutaLibro);
        var fp = Info(rutaPlantilla);

        if (fl is not { Exists: true } || fp is not { Exists: true })
        {
            return fl is not { Exists: true } ? "no está el libro." : "no está la plantilla.";
        }

        var clave = (fl.FullName, fp.FullName);
        var firma = (fl.LastWriteTimeUtc.Ticks, fl.Length, fp.LastWriteTimeUtc.Ticks, fp.Length);

        lock (Candado)
        {
            if (Respuestas.TryGetValue(clave, out var r) && (r.Item1, r.Item2, r.Item3, r.Item4) == firma)
            {
                return r.Diferencia;
            }
        }

        string? dif;

        try
        {
            dif = Comparar(fl, fp);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or XmlException
                                       or FormatException or OverflowException)
        {
            // Excel escribe el archivo en varios pasos: a la mitad no se lee. No se guarda la respuesta: la siguiente vez se vuelve a ver.
            return "no se pudo leer: " + ex.Message;
        }

        lock (Candado)
        {
            Respuestas[clave] = (firma.Item1, firma.Item2, firma.Item3, firma.Item4, dif);
        }

        return dif;
    }

    /// <summary>
    /// La plantilla de Plantillas/Hojas de donde salio el libro de la seccion, o null si no tiene (un libro propio) o no esta.
    /// Primero la del catalogo por la clave de la seccion (las copias de los botones de trabes se llaman «… - T25X50.xlsm»);
    /// si no (los lugares que llena otro libro, como 2.3.2 ESPECTRO con el de sismo), la que se llama como el libro sin su
    /// « (2)».
    /// </summary>
    public static string? PlantillaDe(SeccionMemoria s, string? carpetaPlantillas)
    {
        ArgumentNullException.ThrowIfNull(s);

        if (string.IsNullOrWhiteSpace(carpetaPlantillas) || s.Fuente is not { Archivo.Length: > 0 } f)
        {
            return null;
        }

        var archivo = Path.GetFileName(f.Archivo.Replace('\\', '/'));
        var ext = Path.GetExtension(archivo);

        if (CatalogoMemoria.Buscar(s.Plantilla) is { Archivo.Length: > 0 } e
            && string.Equals(Path.GetExtension(e.Archivo), ext, StringComparison.OrdinalIgnoreCase)
            && Path.Combine(carpetaPlantillas, e.Archivo) is var porClave && File.Exists(porClave))
        {
            return porClave;
        }

        var nombre = Regex.Replace(Path.GetFileNameWithoutExtension(archivo), @"\s*\(\d+\)$", string.Empty);
        var porNombre = Path.Combine(carpetaPlantillas, nombre + ext);
        return File.Exists(porNombre) ? porNombre : null;
    }

    /// <summary>¿El libro trae la parte de CadLink con las losas leidas de ETABS o SAP2000 (urn:cadlink:losas-modelo:1)?</summary>
    private static bool TieneLosasLeidas(ZipArchive zip)
    {
        foreach (var e in zip.Entries.Where(e => e.FullName.StartsWith("customXml/item", StringComparison.OrdinalIgnoreCase) && !e.FullName.Contains("Props", StringComparison.OrdinalIgnoreCase)))
        {
            using var s = e.Open();
            using var r = new StreamReader(s);
            var inicio = new char[400];
            var n = r.ReadBlock(inicio, 0, inicio.Length);

            if (new string(inicio, 0, n).Contains(Calculo.LosasDelModelo.Urn, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>El archivo de la ruta, o null si la ruta no sirve.</summary>
    private static FileInfo? Info(string ruta)
    {
        try
        {
            return new FileInfo(Path.GetFullPath(ruta));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    // ---------------------------------------------------------------- comparar

    private static string? Comparar(FileInfo fl, FileInfo fp)
    {
        // Una copia recien hecha: los mismos bytes.
        if (fl.Length == fp.Length && MismosBytes(fl.FullName, fp.FullName))
        {
            return null;
        }

        var (plantilla, huellas) = DeLaPlantilla(fp);
        using var zl = ZipFile.OpenRead(fl.FullName);

        // Ronda 27: una copia con losas leidas de ETABS o SAP2000 (la parte de CadLink, Calculo/LosasDelModelo.cs) ya no es el ejemplo
        // aunque sus celdas sigan igual: sus tableros son los del modelo.
        if (TieneLosasLeidas(zl))
        {
            return "tiene los tableros leídos de ETABS o SAP2000.";
        }

        ZipArchive? zp = null;
        var libro = Leer(zl);
        var faltan = plantilla.Hojas.Keys.Where(h => !libro.Hojas.ContainsKey(h)).ToList();
        var sobran = libro.Hojas.Keys.Where(h => !plantilla.Hojas.ContainsKey(h)).ToList();

        if (faltan.Count > 0 || sobran.Count > 0)
        {
            return "no tiene las mismas hojas que la plantilla"
                   + (sobran.Count > 0 ? $" (de más: {string.Join(", ", sobran.Take(3))})" : string.Empty)
                   + (faltan.Count > 0 ? $" (le faltan: {string.Join(", ", faltan.Take(3))})" : string.Empty) + ".";
        }

        string[]? textos = null;
        string[]? textosPlantilla = null;

        try
        {
            // En el orden del libro: las hojas de datos suelen ir primero, y a la primera diferencia ya se sabe.
            foreach (var (nombre, hoja) in libro.Hojas)
            {
                var suya = plantilla.Hojas[nombre];

                // La misma parte, sin cambiar un byte, y los mismos textos compartidos: lo mismo escrito.
                if (hoja.Crc == suya.Crc && hoja.Largo == suya.Largo && libro.CrcTextos == plantilla.CrcTextos && libro.LargoTextos == plantilla.LargoTextos)
                {
                    continue;
                }

                textos ??= TextosCompartidos(zl, libro.RutaTextos);
                var huella = Huella(zl, hoja.Parte, textos);

                // La de la plantilla, solo de las hojas que hace falta (en Rev. Muros, leerlas todas son 2 s), y se guarda.
                byte[]? deLaPlantilla;

                lock (Candado)
                {
                    huellas.TryGetValue(nombre, out deLaPlantilla);
                }

                if (deLaPlantilla is null)
                {
                    zp ??= ZipFile.OpenRead(fp.FullName);
                    textosPlantilla ??= TextosCompartidos(zp, plantilla.RutaTextos);
                    deLaPlantilla = Huella(zp, suya.Parte, textosPlantilla);

                    lock (Candado)
                    {
                        huellas[nombre] = deLaPlantilla;
                    }
                }

                if (huella.AsSpan().SequenceEqual(deLaPlantilla))
                {
                    continue;
                }

                // Cambio algo: cual es la primera celda, para decirlo (solo esta hoja, una vez por version del libro).
                zp ??= ZipFile.OpenRead(fp.FullName);
                textosPlantilla ??= TextosCompartidos(zp, plantilla.RutaTextos);
                return $"{nombre}!{PrimeraDiferencia(Celdas(zl, hoja.Parte, textos), Celdas(zp, suya.Parte, textosPlantilla))}";
            }

            return null;
        }
        finally
        {
            zp?.Dispose();
        }
    }

    private static bool MismosBytes(string a, string b)
    {
        using var fa = new FileStream(a, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var fb = new FileStream(b, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var ba = new byte[81920];
        var bb = new byte[81920];

        while (true)
        {
            var na = fa.ReadAtLeast(ba, ba.Length, throwOnEndOfStream: false);
            var nb = fb.ReadAtLeast(bb, bb.Length, throwOnEndOfStream: false);

            if (na != nb || !ba.AsSpan(0, na).SequenceEqual(bb.AsSpan(0, nb)))
            {
                return false;
            }

            if (na == 0)
            {
                return true;
            }
        }
    }

    private static (Libro Hojas, Dictionary<string, byte[]> Huellas) DeLaPlantilla(FileInfo fp)
    {
        lock (Candado)
        {
            if (Plantillas.TryGetValue(fp.FullName, out var ya) && ya.Fecha == fp.LastWriteTimeUtc.Ticks && ya.Tamano == fp.Length)
            {
                return (ya.Hojas, ya.Huellas);
            }
        }

        using var z = ZipFile.OpenRead(fp.FullName);
        var libro = Leer(z);
        var huellas = new Dictionary<string, byte[]>(StringComparer.Ordinal);

        lock (Candado)
        {
            Plantillas[fp.FullName] = (fp.LastWriteTimeUtc.Ticks, fp.Length, libro, huellas);
        }

        return (libro, huellas);
    }

    // ---------------------------------------------------------------- leer el libro

    private sealed record Hoja(string Parte, uint Crc, long Largo);

    private sealed record Libro(Dictionary<string, Hoja> Hojas, string? RutaTextos, uint CrcTextos, long LargoTextos);

    private const string Rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

    /// <summary>Las hojas del libro (nombre → su parte y su CRC) y donde estan sus textos compartidos.</summary>
    private static Libro Leer(ZipArchive z)
    {
        var destinos = new Dictionary<string, string>(StringComparer.Ordinal);
        string? rutaTextos = null;

        if (z.GetEntry("xl/_rels/workbook.xml.rels") is { } rels)
        {
            using var s = rels.Open();
            using var x = XmlReader.Create(s, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit });

            while (x.Read())
            {
                if (x.NodeType != XmlNodeType.Element || x.LocalName != "Relationship")
                {
                    continue;
                }

                var destino = Parte(x.GetAttribute("Target") ?? string.Empty);

                if ((x.GetAttribute("Type") ?? string.Empty).EndsWith("/sharedStrings", StringComparison.Ordinal))
                {
                    rutaTextos = destino;
                }

                destinos[x.GetAttribute("Id") ?? string.Empty] = destino;
            }
        }

        rutaTextos ??= z.GetEntry("xl/sharedStrings.xml") is not null ? "xl/sharedStrings.xml" : null;
        var hojas = new Dictionary<string, Hoja>(StringComparer.Ordinal);
        var libro = z.GetEntry("xl/workbook.xml") ?? throw new InvalidDataException("El archivo no es un libro de Excel (no trae xl/workbook.xml).");

        using (var s = libro.Open())
        using (var x = XmlReader.Create(s, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit }))
        {
            while (x.Read())
            {
                if (x.NodeType != XmlNodeType.Element || x.LocalName != "sheet")
                {
                    continue;
                }

                var nombre = x.GetAttribute("name") ?? string.Empty;

                if (!destinos.TryGetValue(x.GetAttribute("id", Rel) ?? string.Empty, out var parte) || z.GetEntry(parte) is not { } e)
                {
                    // Una hoja de grafica o una que no esta: cuenta por su nombre, sin celdas.
                    hojas[nombre] = new Hoja(string.Empty, 0, 0);
                    continue;
                }

                hojas[nombre] = new Hoja(parte, e.Crc32, e.Length);
            }
        }

        var et = rutaTextos is null ? null : z.GetEntry(rutaTextos);
        return new Libro(hojas, rutaTextos, et?.Crc32 ?? 0, et?.Length ?? 0);
    }

    /// <summary>«worksheets/sheet1.xml» o «/xl/worksheets/sheet1.xml» → «xl/worksheets/sheet1.xml».</summary>
    private static string Parte(string destino)
    {
        destino = destino.Replace('\\', '/');
        return destino.StartsWith('/') ? destino.TrimStart('/') : "xl/" + destino;
    }

    private static string[] TextosCompartidos(ZipArchive z, string? ruta)
    {
        if (ruta is null || z.GetEntry(ruta) is not { } e)
        {
            return Array.Empty<string>();
        }

        var lista = new List<string>();
        using var s = e.Open();
        using var x = XmlReader.Create(s, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit });

        while (x.Read())
        {
            if (x.NodeType == XmlNodeType.Element && x.LocalName == "si")
            {
                lista.Add(TextoDe(x));
            }
        }

        return lista.ToArray();
    }

    /// <summary>El texto de un «si» o un «is»: sus «t», sin la guia fonetica («rPh»). Deja el lector en su final.</summary>
    private static string TextoDe(XmlReader x)
    {
        if (x.IsEmptyElement)
        {
            return string.Empty;
        }

        var sb = new StringBuilder();
        var hondo = x.Depth;
        var enFonetica = -1;
        var enT = -1;

        while (x.Read() && x.Depth > hondo)
        {
            switch (x.NodeType)
            {
                case XmlNodeType.Element when x.LocalName == "rPh" && !x.IsEmptyElement && enFonetica < 0:
                    enFonetica = x.Depth;
                    break;
                case XmlNodeType.Element when x.LocalName == "t" && !x.IsEmptyElement && enFonetica < 0:
                    enT = x.Depth;
                    break;
                case XmlNodeType.EndElement when x.Depth == enFonetica:
                    enFonetica = -1;
                    break;
                case XmlNodeType.EndElement when x.Depth == enT:
                    enT = -1;
                    break;
                case XmlNodeType.Text or XmlNodeType.CDATA or XmlNodeType.SignificantWhitespace or XmlNodeType.Whitespace when enT >= 0:
                    sb.Append(x.Value);
                    break;
            }
        }

        return sb.ToString();
    }

    /// <summary>Lo escrito en una celda: «=» si tiene formula, o su valor con su tipo («n:0.25», «s:T-1», «b:1»).</summary>
    private readonly record struct Escrito(int Fila, int Columna, string Que);

    /// <summary>Las celdas con algo escrito de una hoja, en el orden del archivo (renglon por renglon).</summary>
    private static IEnumerable<Escrito> Celdas(ZipArchive z, string parte, string[] textos)
    {
        if (parte.Length == 0 || z.GetEntry(parte) is not { } e)
        {
            yield break;
        }

        using var s = e.Open();
        using var x = XmlReader.Create(s, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, IgnoreWhitespace = false });
        var fila = 0;
        var columna = 0;

        while (x.Read())
        {
            if (x.NodeType != XmlNodeType.Element)
            {
                continue;
            }

            if (x.LocalName == "row")
            {
                fila = int.TryParse(x.GetAttribute("r"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var r) ? r : fila + 1;
                columna = 0;
                continue;
            }

            if (x.LocalName != "c")
            {
                continue;
            }

            var (f, c) = Referencia(x.GetAttribute("r"), fila, columna + 1);
            fila = f;
            columna = c;
            var tipo = x.GetAttribute("t") ?? "n";
            var formula = false;
            string? valor = null;
            string? enLinea = null;

            if (!x.IsEmptyElement)
            {
                var hondo = x.Depth;
                var enV = -1;
                var sb = new StringBuilder();

                while (x.Read() && x.Depth > hondo)
                {
                    switch (x.NodeType)
                    {
                        case XmlNodeType.Element when x.LocalName == "f":
                            formula = true;
                            break;
                        case XmlNodeType.Element when x.LocalName == "v" && !x.IsEmptyElement:
                            enV = x.Depth;
                            break;
                        case XmlNodeType.Element when x.LocalName == "is":
                            enLinea = TextoDe(x);
                            break;
                        case XmlNodeType.EndElement when x.Depth == enV:
                            enV = -1;
                            valor = sb.ToString();
                            break;
                        case XmlNodeType.Text or XmlNodeType.CDATA or XmlNodeType.SignificantWhitespace or XmlNodeType.Whitespace when enV >= 0:
                            sb.Append(x.Value);
                            break;
                    }
                }
            }

            if (formula)
            {
                yield return new Escrito(f, c, "=");
                continue;
            }

            var que = tipo switch
            {
                "s" => valor is not null && int.TryParse(valor, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i) && i >= 0 && i < textos.Length
                    ? Texto(textos[i]) : null,
                "inlineStr" => Texto(enLinea),
                "str" => Texto(valor),
                "b" => valor is null ? null : "b:" + (valor.Trim() is "1" or "true" ? "1" : "0"),
                "e" => valor is null ? null : "e:" + valor.Trim(),
                "d" => valor is null ? null : "d:" + valor.Trim(),
                _ => valor is null || valor.Trim().Length == 0 ? null
                    : double.TryParse(valor, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? "n:" + d.ToString("R", CultureInfo.InvariantCulture) : "s:" + valor,
            };

            if (que is not null)
            {
                yield return new Escrito(f, c, que);
            }
        }
    }

    /// <summary>Un texto como dato; el texto vacio es una celda vacia.</summary>
    private static string? Texto(string? t) => string.IsNullOrEmpty(t) ? null : "s:" + t;

    /// <summary>«AB12» → (12, 28); sin referencia, la que sigue.</summary>
    private static (int Fila, int Columna) Referencia(string? r, int fila, int columna)
    {
        if (string.IsNullOrEmpty(r))
        {
            return (fila, columna);
        }

        var c = 0;
        var k = 0;

        while (k < r.Length && char.IsLetter(r[k]))
        {
            c = c * 26 + (char.ToUpperInvariant(r[k]) - 'A' + 1);
            k++;
        }

        return (int.TryParse(r.AsSpan(k), NumberStyles.Integer, CultureInfo.InvariantCulture, out var f) ? f : fila, c > 0 ? c : columna);
    }

    private static byte[] Huella(ZipArchive z, string parte, string[] textos)
    {
        using var h = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var sb = new StringBuilder(64);

        foreach (var c in Celdas(z, parte, textos))
        {
            sb.Clear().Append(c.Fila).Append(',').Append(c.Columna).Append('\u0001').Append(c.Que).Append('\u0002');
            h.AppendData(Encoding.UTF8.GetBytes(sb.ToString()));
        }

        return h.GetHashAndReset();
    }

    /// <summary>«F6: "T-1" (en la plantilla "TRABE 1")»: la primera celda donde lo escrito no es lo mismo.</summary>
    private static string PrimeraDiferencia(IEnumerable<Escrito> libro, IEnumerable<Escrito> plantilla)
    {
        using var a = libro.GetEnumerator();
        using var b = plantilla.GetEnumerator();
        var hayA = a.MoveNext();
        var hayB = b.MoveNext();

        while (hayA || hayB)
        {
            if (hayA && hayB && a.Current == b.Current)
            {
                hayA = a.MoveNext();
                hayB = b.MoveNext();
                continue;
            }

            // La que va antes en la hoja es la que esta de mas (o le falta a la otra).
            var antesA = hayA && (!hayB || (a.Current.Fila, a.Current.Columna).CompareTo((b.Current.Fila, b.Current.Columna)) <= 0);
            var x = antesA ? a.Current : b.Current;
            var enPlantilla = hayA && hayB && (a.Current.Fila, a.Current.Columna) == (b.Current.Fila, b.Current.Columna)
                ? Mostrar(b.Current.Que)
                : antesA ? "vacía" : Mostrar(b.Current.Que);
            var enLibro = antesA ? Mostrar(a.Current.Que) : "vacía";
            return $"{Columna(x.Columna)}{x.Fila}: {enLibro} (en la plantilla, {enPlantilla})";
        }

        return "cambió (lo mismo escrito en otro orden)";
    }

    private static string Mostrar(string que) => que == "=" ? "fórmula" : "«" + (que.Length > 2 ? que[2..] : que) + "»";

    private static string Columna(int c)
    {
        var s = string.Empty;

        while (c > 0)
        {
            c--;
            s = (char)('A' + (c % 26)) + s;
            c /= 26;
        }

        return s;
    }
}
