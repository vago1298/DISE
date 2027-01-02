using System.Globalization;
using System.Text;

namespace CadLink.Memorias.Excel;

// ============================================================================
//  LOS ESPECTROS DE DISEÑO QUE TRAE UN LIBRO (PARA MANDARLOS A ETABS O SAP2000)
//
//  El libro «1. ANALISIS SISMICO DINAMICO» deja sus espectros en tres nombres:
//    SISMOX            (Te, ax en g)   -> espectro de diseño reducido, dirección X
//    SISMOY            (Te, ay en g)   -> dirección Y
//    ESPECTROSERVICIO  (Te, Sa en g)   -> estado límite de servicio
//  Su macro «GENERAR TXT ESPECTROS» los escribe en el Escritorio; CadLink hace lo mismo
//  (mismo formato: periodo, tabulador, ordenada) en la carpeta del libro y, ademas, los
//  carga como funciones de espectro en ETABS o SAP2000 (CadLink.Etabs.EspectrosCsi). La
//  macro sigue igual en el libro.
// ============================================================================

/// <summary>Un espectro: nombre de la funcion, periodos (s) y ordenadas (g).</summary>
public sealed record EspectroDelLibro(string Nombre, string Archivo, double[] Periodos, double[] Ordenadas);

public static class EspectrosDelLibro
{
    /// <summary>Nombre del rango en el libro, archivo de texto y nombre de la funcion en ETABS / SAP2000.</summary>
    public static readonly (string Rango, string Archivo, string Funcion)[] Conocidos =
    {
        ("SISMOX", "SX", "MDOC2015 SX"),
        ("SISMOY", "SY", "MDOC2015 SY"),
        ("ESPECTROSERVICIO", "SERVICIO", "MDOC2015 SERVICIO"),
    };

    /// <summary>¿El libro trae los espectros?</summary>
    public static bool TieneEspectros(LibroConFormato libro) =>
        Conocidos.Any(c => libro.Nombres.ContainsKey(c.Rango));

    /// <summary>
    /// Los espectros del libro. «vivosDe»: los valores que Excel tiene ahora para un rango
    /// (hoja, rango), o null para usar los guardados en el archivo.
    /// </summary>
    public static List<EspectroDelLibro> Leer(LibroConFormato libro,
        Func<string, RangoCeldas, IReadOnlyDictionary<(int Fila, int Columna), object?>?>? vivosDe = null)
    {
        var res = new List<EspectroDelLibro>();

        foreach (var (rango, archivo, funcion) in Conocidos)
        {
            if (!libro.Nombres.TryGetValue(rango, out var nr) || libro.Hoja(nr.Hoja) is not { } hoja || nr.Rango.Columnas < 2)
            {
                continue;
            }

            var vivos = vivosDe?.Invoke(nr.Hoja, nr.Rango);

            double? Num(int f, int c)
            {
                object? v = null;

                if (vivos is not null && vivos.TryGetValue((f, c), out var x))
                {
                    v = x;
                }
                else if (hoja.Celdas.TryGetValue((f, c), out var cel))
                {
                    v = cel.Valor;
                }

                return v switch
                {
                    double d => d,
                    string s when double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) => d,
                    _ => null,
                };
            }

            var t = new List<double>();
            var a = new List<double>();
            var anterior = double.NegativeInfinity;

            for (var f = nr.Rango.Fila1; f <= nr.Rango.Fila2; f++)
            {
                // Periodos crecientes y ordenadas validas: ETABS no acepta periodos repetidos.
                if (Num(f, nr.Rango.Columna1) is { } te && Num(f, nr.Rango.Columna1 + 1) is { } sa
                    && te > anterior && !double.IsNaN(sa) && sa >= 0)
                {
                    t.Add(te);
                    a.Add(sa);
                    anterior = te;
                }
            }

            if (t.Count >= 2)
            {
                res.Add(new EspectroDelLibro(funcion, archivo, t.ToArray(), a.ToArray()));
            }
        }

        return res;
    }

    /// <summary>El archivo de texto, como lo escribe la macro del libro: «Te», tabulador, «Sa».</summary>
    public static string Texto(EspectroDelLibro e)
    {
        var sb = new StringBuilder();

        for (var i = 0; i < e.Periodos.Length; i++)
        {
            sb.Append(e.Periodos[i].ToString("0.####", CultureInfo.InvariantCulture)).Append('\t')
              .Append(e.Ordenadas[i].ToString("0.########", CultureInfo.InvariantCulture)).Append("\r\n");
        }

        return sb.ToString();
    }

    /// <summary>Escribe SX.txt, SY.txt y SERVICIO.txt en la carpeta. Devuelve las rutas.</summary>
    public static List<string> EscribirTxt(IEnumerable<EspectroDelLibro> espectros, string carpeta)
    {
        Directory.CreateDirectory(carpeta);
        var rutas = new List<string>();

        foreach (var e in espectros)
        {
            var ruta = Path.Combine(carpeta, e.Archivo + ".txt");
            File.WriteAllText(ruta, Texto(e), new UTF8Encoding(false));
            rutas.Add(ruta);
        }

        return rutas;
    }
}
