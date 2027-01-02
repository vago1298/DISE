using System.Text;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;

namespace CadLink.Pruebas;

// ============================================================================
//  «dotnet run -- vista-completa [archivo]»: la vista como app de todas las hojas visibles de todos los
//  libros, en texto, con todo lo que lleva cada parte (los textos entre los valores de un renglon, la
//  celda combinada a la izquierda de una tabla y su revision, los dibujos que van en cada figura, los
//  recuadros): para comparar con diff antes y despues de un cambio a AppDeHoja (seccion [25]). El
//  volcado de «vista» (EncabezadosDeTabla.cs) no dice los textos entre valores ni que dibujos salen.
//
//  Escrito desde cero para CadLink.
// ============================================================================

internal static partial class PruebaSismo10
{
    public static void Volcar(string carpetaHojas, string salida)
    {
        var sb = new StringBuilder();

        foreach (var ruta in Directory.GetFiles(carpetaHojas).OrderBy(x => x, StringComparer.Ordinal))
        {
            var calc = LibroCalculo.Abrir(ruta);
            var fmt = LibroConFormato.Abrir(ruta);
            var botones = BotonesMacro.Leer(ruta);
            sb.Append("== ").AppendLine(Path.GetFileName(ruta));

            foreach (var hoja in fmt.Hojas.Where(h => !h.Oculta).Select(h => h.Nombre))
            {
                botones.TryGetValue(hoja, out var bh);
                var app = AppDeHoja.Armar(calc, fmt, hoja, Path.GetFileName(ruta), bh);
                sb.Append(VolcarApp(app));
            }
        }

        File.WriteAllText(salida, sb.ToString(), new UTF8Encoding(false));
        Console.WriteLine($"Vista completa de todas las hojas en {salida}");
    }

    /// <summary>Una hoja como app, en texto (un renglon por parte).</summary>
    public static string VolcarApp(AppDeHoja app)
    {
        var sb = new StringBuilder();
        sb.Append("  [").Append(app.Hoja).Append("] datos ").Append(app.Datos).Append(" · resultados ").Append(app.Resultados).AppendLine();

        foreach (var b in app.Bloques)
        {
            sb.Append("    # ").Append(b.Titulo).Append(b.Panel > 0 ? " (panel derecho)" : string.Empty)
              .AppendLine(b.Botones.Count > 0 ? "  [botones: " + string.Join(", ", b.Botones.Select(x => x.Texto)) + "]" : string.Empty);

            foreach (var p in b.Partes)
            {
                sb.Append("      ").AppendLine(Parte(p));
            }
        }

        return sb.ToString();
    }

    private static string Corto(string s, int n) => s.Length <= n ? s : s[..n] + "…";

    private static string Campo(CampoApp c) =>
        LibroConFormato.NombreColumna(c.Columna) + c.Fila + (c.EsDato ? "[" + c.Crudo + (c.Opciones is null ? string.Empty : "▾") + "]" : "=" + Corto(c.Texto, 30));

    private static string Parte(object p) => p switch
    {
        RenglonApp r => $"R{r.Fila} «{Corto(r.Etiqueta, 140)}» = " + string.Join(" | ", r.Valores.Select(Campo)) + (r.Unidad is null ? string.Empty : " " + r.Unidad)
                        + (r.Nota is null ? string.Empty : " ~ " + Corto(r.Nota, 140))
                        + (r.Entre is null ? string.Empty : "  {entre: " + string.Join(" / ", r.Entre.Select(kv => LibroConFormato.NombreColumna(kv.Key) + ":" + kv.Value)) + "}"),
        TablaApp t => Tabla(t),
        string s => "nota: " + Corto(s, 160),
        DibujoApp d => $"DIBUJO R{d.Figura.Celdas.Fila1}-{d.Figura.Celdas.Fila2} · " + string.Join(", ", d.Figura.Dibujos.Select(x => x.Nombre + " (" + x.Clase + ")")),
        GraficaApp g => $"GRAFICA «{g.Definicion.Titulo}» · {g.Series.Count} series",
        SismoApp s => $"RECUADRO SISMICO · zona {s.Zona} · {s.Parametros.Count} parámetros",
        _ => p.GetType().Name,
    };

    private static string Tabla(TablaApp t)
    {
        var sb = new StringBuilder();
        sb.Append($"TABLA R{t.Fila1}-{t.Fila2} · {t.Filas.Count} filas × {t.Columnas.Count} col ({string.Join(",", t.Columnas.Select(LibroConFormato.NombreColumna))})");

        if (t.Lateral is { } lat)
        {
            sb.Append("\n        a la izquierda: «").Append(Corto(lat, 120)).Append('»');
        }

        if (t.Veredicto is { } v)
        {
            sb.Append("\n        a la derecha: ").Append(Campo(v));
        }

        sb.Append("\n        enc: ").Append(string.Join(" | ", t.Encabezados).Replace("\n", " / "));

        foreach (var f in t.Filas.Take(4))
        {
            sb.Append("\n        · ").Append(string.Join(" | ", f.Select(x => x switch
            {
                CampoApp c => Campo(c),
                string s => "'" + Corto(s, 30) + "'",
                _ => string.Empty,
            })));
        }

        if (t.Filas.Count > 4)
        {
            sb.Append($"\n        · … {t.Filas.Count - 4} más");
        }

        return sb.ToString();
    }
}
