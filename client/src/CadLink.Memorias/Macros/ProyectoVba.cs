using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace CadLink.Memorias.Macros;

// ============================================================================
//  EL CODIGO DE LAS MACROS DE UN LIBRO, SIN EXCEL
//
//  Las macros de un .xlsm viven en xl/vbaProject.bin, un «archivo compuesto» (MS-CFB, el
//  formato de los .doc y .xls viejos: un sistema de archivos dentro de un archivo). Dentro, el
//  flujo VBA/dir dice que modulos hay y en que flujo esta cada uno; el codigo de cada modulo
//  esta COMPRIMIDO (MS-OVBA 2.4.1) a partir de su MODULEOFFSET (antes va el codigo ya
//  compilado de Excel, que aqui no sirve).
//
//  Es lo mismo que hace tools/vba_proyecto.py al reves (ese arma el vbaProject.bin). Aqui se
//  lee: el codigo de cada modulo tal como lo ve el editor de VBA, y si es de una hoja (Hoja1,
//  ThisWorkbook) o un modulo normal. De cada hoja se lee tambien su nombre de codigo
//  (<sheetPr codeName="Hoja1">), que es como la nombra el codigo («Hoja1.Range("A1")»).
// ============================================================================

/// <summary>Un modulo de VBA: nombre, codigo y si es el de una hoja o del libro (documento).</summary>
public sealed record ModuloFuente(string Nombre, string Codigo, bool EsDocumento);

/// <summary>Las macros de un libro: sus modulos y el nombre de codigo de cada hoja.</summary>
public sealed class FuentesDelLibro
{
    public List<ModuloFuente> Modulos { get; } = new();

    /// <summary>Nombre de codigo («Hoja1», «HojaCAR») → nombre de la hoja («DATOS»).</summary>
    public Dictionary<string, string> HojaPorCodigo { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Todas las hojas del libro, en su orden (tambien las que no tienen nombre de codigo): con los
    /// modulos, es lo que dice que libro es (MacrosDeCadLink.EsLibroDeTrabes).
    /// </summary>
    public List<string> Hojas { get; } = new();

    /// <summary>El nombre de codigo del libro («ThisWorkbook»; en un Excel en español puede ser «EsteLibro»).</summary>
    public string CodigoDelLibro { get; set; } = "ThisWorkbook";

    /// <summary>
    /// Los nombres definidos del libro («mc_Lw»): en un libro sin macros (.xlsx), con sus hojas, es lo
    /// que dice que libro es (MacrosDeCadLink.EsLibroDeMuros).
    /// </summary>
    public HashSet<string> Nombres { get; } = new(StringComparer.OrdinalIgnoreCase);
}

public static class ProyectoVba
{
    private const uint FinDeCadena = 0xFFFFFFFE;
    private const uint SinFlujo = 0xFFFFFFFF;

    static ProyectoVba()
    {
        // El codigo de VBA va en la pagina de codigos del proyecto (1252 en estos libros).
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    /// <summary>Las macros de un libro (.xlsm). Sin macros: lista vacia.</summary>
    public static FuentesDelLibro Leer(string rutaLibro)
    {
        using var fs = new FileStream(rutaLibro, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        return Leer(fs);
    }

    public static FuentesDelLibro Leer(Stream libro)
    {
        using var zip = new ZipArchive(libro, ZipArchiveMode.Read, leaveOpen: true);
        return Leer(zip);
    }

    /// <summary>Las macros de un libro ya abierto (BotonesMacro lo usa con el zip que ya leyo).</summary>
    internal static FuentesDelLibro Leer(ZipArchive zip)
    {
        var res = new FuentesDelLibro();

        string? Texto(string parte)
        {
            var e = zip.GetEntry(parte);

            if (e is null)
            {
                return null;
            }

            using var s = new StreamReader(e.Open());
            return s.ReadToEnd();
        }

        // Los nombres de codigo de las hojas y del libro.
        var wb = Texto("xl/workbook.xml") ?? string.Empty;
        var rels = Texto("xl/_rels/workbook.xml.rels") ?? string.Empty;

        if (Regex.Match(wb, "<workbookPr\\b[^>]*\\bcodeName=\"([^\"]+)\"") is { Success: true } cl)
        {
            res.CodigoDelLibro = System.Net.WebUtility.HtmlDecode(cl.Groups[1].Value);
        }

        foreach (Match m in Regex.Matches(wb, "<definedName\\b[^>]*\\bname=\"([^\"]+)\""))
        {
            res.Nombres.Add(System.Net.WebUtility.HtmlDecode(m.Groups[1].Value));
        }

        var destinos = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (Match m in Regex.Matches(rels, "<Relationship\\b[^>]*>"))
        {
            var id = Regex.Match(m.Value, "\\bId=\"([^\"]+)\"").Groups[1].Value;
            var t = Regex.Match(m.Value, "\\bTarget=\"([^\"]+)\"").Groups[1].Value.Replace('\\', '/');
            destinos[id] = t.StartsWith('/') ? t.TrimStart('/') : "xl/" + t;
        }

        foreach (Match m in Regex.Matches(wb, "<sheet\\b[^>]*>"))
        {
            var nombre = System.Net.WebUtility.HtmlDecode(Regex.Match(m.Value, "\\bname=\"([^\"]*)\"").Groups[1].Value);
            var rid = Regex.Match(m.Value, "\\br:id=\"([^\"]+)\"").Groups[1].Value;
            res.Hojas.Add(nombre);

            if (!destinos.TryGetValue(rid, out var parte) || zip.GetEntry(parte) is not { } e)
            {
                continue;
            }

            // Basta el principio de la hoja: <sheetPr> va al inicio.
            using var s = new StreamReader(e.Open());
            var buf = new char[4096];
            var n = s.ReadBlock(buf, 0, buf.Length);
            var cabeza = new string(buf, 0, n);

            if (Regex.Match(cabeza, "<sheetPr\\b[^>]*\\bcodeName=\"([^\"]+)\"") is { Success: true } cn)
            {
                res.HojaPorCodigo[System.Net.WebUtility.HtmlDecode(cn.Groups[1].Value)] = nombre;
            }
        }

        if (zip.GetEntry("xl/vbaProject.bin") is { } bin)
        {
            using var s = bin.Open();
            using var ms = new MemoryStream();
            s.CopyTo(ms);
            res.Modulos.AddRange(Modulos(ms.ToArray()));
        }

        return res;
    }

    /// <summary>Los modulos de un vbaProject.bin.</summary>
    public static List<ModuloFuente> Modulos(byte[] bin)
    {
        var flujos = ArchivoCompuesto(bin);

        if (!flujos.TryGetValue("VBA/dir", out var dirComprimido))
        {
            throw new InvalidDataException("El proyecto de macros no trae VBA/dir.");
        }

        var dir = Descomprimir(dirComprimido, 0);
        var res = new List<ModuloFuente>();
        var codigoPagina = 1252;
        string? nombre = null;
        string? flujo = null;
        var desplazamiento = 0;
        var documento = false;
        var p = 0;

        while (p + 6 <= dir.Length)
        {
            var id = BitConverter.ToUInt16(dir, p);
            var tam = (int)BitConverter.ToUInt32(dir, p + 2);

            // PROJECTVERSION: su «tamaño» (4) no cuenta los 2 bytes de la version menor.
            if (id == 0x0009)
            {
                tam = 6;
            }

            p += 6;

            if (p + tam > dir.Length)
            {
                break;
            }

            switch (id)
            {
                case 0x0003:
                    codigoPagina = BitConverter.ToUInt16(dir, p);
                    break;
                case 0x0019:
                    nombre = Decodificar(dir, p, tam, codigoPagina);
                    flujo = null;
                    desplazamiento = 0;
                    documento = false;
                    break;
                case 0x0047 when nombre is not null:
                    nombre = Encoding.Unicode.GetString(dir, p, tam);
                    break;
                case 0x001A:
                    flujo = Decodificar(dir, p, tam, codigoPagina);
                    break;
                case 0x0032:
                    flujo = Encoding.Unicode.GetString(dir, p, tam);
                    break;
                case 0x0031:
                    desplazamiento = (int)BitConverter.ToUInt32(dir, p);
                    break;
                case 0x0022:
                    documento = true;
                    break;
                case 0x002B when nombre is not null:
                {
                    var ruta = "VBA/" + (flujo ?? nombre);

                    if (flujos.TryGetValue(ruta, out var datos) && desplazamiento < datos.Length)
                    {
                        var codigo = Decodificar(Descomprimir(datos, desplazamiento), 0, -1, codigoPagina);
                        res.Add(new ModuloFuente(nombre, codigo, documento));
                    }

                    nombre = null;
                    break;
                }
            }

            p += tam;
        }

        return res;
    }

    private static string Decodificar(byte[] b, int desde, int tam, int codigoPagina)
    {
        Encoding enc;

        try
        {
            enc = Encoding.GetEncoding(codigoPagina);
        }
        catch (ArgumentException)
        {
            enc = Encoding.GetEncoding(1252);
        }

        return tam < 0 ? enc.GetString(b, desde, b.Length - desde) : enc.GetString(b, desde, tam);
    }

    // ------------------------------------------------------------------ MS-OVBA 2.4.1

    /// <summary>Descomprime un «CompressedContainer» que empieza en «desde».</summary>
    public static byte[] Descomprimir(byte[] datos, int desde)
    {
        if (desde >= datos.Length || datos[desde] != 1)
        {
            throw new InvalidDataException("El código de la macro no tiene la firma de compresión de VBA.");
        }

        var sal = new List<byte>(datos.Length * 3);
        var p = desde + 1;

        while (p + 2 <= datos.Length)
        {
            var cab = BitConverter.ToUInt16(datos, p);
            var tam = (cab & 0x0FFF) + 3;
            var comprimido = (cab & 0x8000) != 0;
            var fin = Math.Min(p + tam, datos.Length);
            p += 2;
            var inicioTrozo = sal.Count;

            if (!comprimido)
            {
                var n = Math.Min(4096, datos.Length - p);
                sal.AddRange(new ArraySegment<byte>(datos, p, n));
                p += 4096;
                continue;
            }

            while (p < fin)
            {
                var bandera = datos[p++];

                for (var bit = 0; bit < 8 && p < fin; bit++)
                {
                    if ((bandera & (1 << bit)) == 0)
                    {
                        sal.Add(datos[p++]);
                        continue;
                    }

                    if (p + 2 > datos.Length)
                    {
                        p = fin;
                        break;
                    }

                    var token = BitConverter.ToUInt16(datos, p);
                    p += 2;
                    var dif = sal.Count - inicioTrozo;
                    var bits = Math.Max((int)Math.Ceiling(Math.Log2(Math.Max(dif, 1))), 4);

                    if (dif <= 1)
                    {
                        bits = 4;
                    }

                    var mascaraLargo = 0xFFFF >> bits;
                    var largo = (token & mascaraLargo) + 3;
                    var atras = (token >> (16 - bits)) + 1;

                    for (var k = 0; k < largo; k++)
                    {
                        sal.Add(sal[sal.Count - atras]);
                    }
                }
            }
        }

        return sal.ToArray();
    }

    // ------------------------------------------------------------------ MS-CFB

    /// <summary>Los flujos de un archivo compuesto, por su ruta («VBA/dir», «PROJECT»).</summary>
    public static Dictionary<string, byte[]> ArchivoCompuesto(byte[] d)
    {
        if (d.Length < 512 || BitConverter.ToUInt64(d, 0) != 0xE11AB1A1E011CFD0)
        {
            throw new InvalidDataException("El proyecto de macros no es un archivo compuesto.");
        }

        var tamSector = 1 << BitConverter.ToUInt16(d, 0x1E);
        var tamMini = 1 << BitConverter.ToUInt16(d, 0x20);
        var inicioDir = BitConverter.ToUInt32(d, 0x30);
        var corte = BitConverter.ToUInt32(d, 0x38);
        var inicioMiniFat = BitConverter.ToUInt32(d, 0x3C);
        var inicioDifat = BitConverter.ToUInt32(d, 0x44);
        var cuantosDifat = BitConverter.ToUInt32(d, 0x48);

        int Desplazamiento(uint sector) => (int)((sector + 1) * (long)tamSector);

        // Los sectores de la FAT: 109 en la cabecera y el resto en la cadena DIFAT.
        var sectoresFat = new List<uint>();

        for (var k = 0; k < 109; k++)
        {
            var s = BitConverter.ToUInt32(d, 0x4C + (k * 4));

            if (s < 0xFFFFFFFA)
            {
                sectoresFat.Add(s);
            }
        }

        var sd = inicioDifat;

        for (var n = 0; n < cuantosDifat && sd < 0xFFFFFFFA; n++)
        {
            var o = Desplazamiento(sd);

            for (var k = 0; k < (tamSector / 4) - 1; k++)
            {
                var s = BitConverter.ToUInt32(d, o + (k * 4));

                if (s < 0xFFFFFFFA)
                {
                    sectoresFat.Add(s);
                }
            }

            sd = BitConverter.ToUInt32(d, o + tamSector - 4);
        }

        var fat = new List<uint>();

        foreach (var s in sectoresFat)
        {
            var o = Desplazamiento(s);

            for (var k = 0; k < tamSector / 4 && o + (k * 4) + 4 <= d.Length; k++)
            {
                fat.Add(BitConverter.ToUInt32(d, o + (k * 4)));
            }
        }

        byte[] Cadena(uint inicio, long tam)
        {
            using var ms = new MemoryStream();
            var s = inicio;
            var vistos = 0;

            while (s != FinDeCadena && s < fat.Count && vistos++ < 1_000_000)
            {
                var o = Desplazamiento(s);
                ms.Write(d, o, Math.Min(tamSector, d.Length - o));
                s = fat[(int)s];
            }

            var b = ms.ToArray();
            return tam >= 0 && tam < b.Length ? b[..(int)tam] : b;
        }

        var dir = Cadena(inicioDir, -1);
        var entradas = new List<(string Nombre, int Tipo, uint Izq, uint Der, uint Hijo, uint Inicio, long Tam)>();

        for (var k = 0; (k + 1) * 128 <= dir.Length; k++)
        {
            var o = k * 128;
            var largo = BitConverter.ToUInt16(dir, o + 64);
            var nombre = largo >= 2 ? Encoding.Unicode.GetString(dir, o, Math.Min(largo - 2, 62)) : string.Empty;
            var tam = BitConverter.ToInt64(dir, o + 120);

            // En la version 3 solo valen los 4 bytes bajos del tamaño.
            if (tamSector == 512)
            {
                tam &= 0xFFFFFFFF;
            }

            entradas.Add((nombre, dir[o + 66], BitConverter.ToUInt32(dir, o + 68), BitConverter.ToUInt32(dir, o + 72),
                BitConverter.ToUInt32(dir, o + 76), BitConverter.ToUInt32(dir, o + 116), tam));
        }

        var res = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);

        if (entradas.Count == 0)
        {
            return res;
        }

        var miniFlujo = Cadena(entradas[0].Inicio, entradas[0].Tam);
        var miniFat = new List<uint>();

        if (inicioMiniFat < 0xFFFFFFFA)
        {
            var mf = Cadena(inicioMiniFat, -1);

            for (var k = 0; k + 4 <= mf.Length; k += 4)
            {
                miniFat.Add(BitConverter.ToUInt32(mf, k));
            }
        }

        byte[] Flujo(int e)
        {
            var (_, _, _, _, _, inicio, tam) = entradas[e];

            if (tam >= corte)
            {
                return Cadena(inicio, tam);
            }

            using var ms = new MemoryStream();
            var s = inicio;
            var vistos = 0;

            while (s != FinDeCadena && s < miniFat.Count && vistos++ < 1_000_000)
            {
                var o = (int)(s * tamMini);

                if (o >= miniFlujo.Length)
                {
                    break;
                }

                ms.Write(miniFlujo, o, Math.Min(tamMini, miniFlujo.Length - o));
                s = miniFat[(int)s];
            }

            var b = ms.ToArray();
            return tam < b.Length ? b[..(int)tam] : b;
        }

        // Recorrido del arbol: cada almacen tiene un hijo, y los hermanos van en un arbol
        // rojo-negro (izquierda/derecha).
        var visitados = new HashSet<uint>();

        void Recorrer(uint e, string ruta)
        {
            if (e == SinFlujo || e >= entradas.Count || !visitados.Add(e))
            {
                return;
            }

            var x = entradas[(int)e];
            Recorrer(x.Izq, ruta);
            Recorrer(x.Der, ruta);
            var completa = ruta.Length == 0 ? x.Nombre : ruta + "/" + x.Nombre;

            if (x.Tipo == 2)
            {
                res[completa] = Flujo((int)e);
            }
            else if (x.Tipo == 1)
            {
                Recorrer(x.Hijo, completa);
            }
        }

        Recorrer(entradas[0].Hijo, string.Empty);
        return res;
    }
}
