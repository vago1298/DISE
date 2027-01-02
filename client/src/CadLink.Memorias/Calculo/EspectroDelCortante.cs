using System.Runtime.CompilerServices;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Calculo;

// ============================================================================
//  QUE ESPECTRO VA A ETABS Y A LA REVISION DEL CORTANTE BASAL: EL ER O EL EPR (RONDA 19)
//
//  «Agrega un botón donde diga qué espectro se va a ocupar para mandar a ETABS y ocupar para revisión basal, si es el ER o el
//  EPR; el botón ponlo hasta arriba de la hoja del espectro ER» (el usuario, ronda 19).
//
//  En «1. ANALISIS SISMICO DINAMICO.xlsm» eso lo decide una sola celda: 'CORTANTE BASAL X'!M8 («¿ESPECTRO?», lista ER/EPR).
//  La leen:
//    - CORTANTE BASAL X, columna T (ax: IF($M$8="ER", ER!R…, EPR!R…)), y CORTANTE BASAL Y, columna T (ay, con la M8 de la X):
//      la revision del cortante basal;
//    - DATOS, columnas B (Sa servicio, con la M8 de la X), E (= CORTANTE BASAL X!T) y H (= CORTANTE BASAL Y!T): los nombres
//      ESPECTROSERVICIO, SISMOX y SISMOY, que son los que manda a ETABS y SAP2000 tanto la macro Mandar_Espectros_ETABS_SAP del
//      libro (CadLinkEspectros.bas) como el boton de CadLink (EspectrosDelLibro y CadLink.Etabs.EspectrosCsi), con los mismos
//      nombres de funcion (MDOC2015 SX, MDOC2015 SY, MDOC2015 SERVICIO) sea cual sea el espectro;
//    - la memoria (Proyecto/Catalogo: va el ER o el EPR segun esa celda).
//  Asi que el boton solo escribe esa celda en la copia de trabajo: ni la plantilla ni las macros cambian, y lo demas lo sigue
//  solo. (DATOS!K4 tambien tiene una lista ER/EPR, vacia y sin formulas que la lean: no se toca.)
//
//  La pagina de ER (o de EPR) solo manda {f, c, v} de su propia hoja: el boton manda un dato de CadLink del renglon 0
//  (Dato, columna 10, que no se guarda: LibroCalculo.Datos.cs) y aqui se escribe en la celda de la otra hoja. La celda se
//  reconoce por su rotulo («¿ESPECTRO?» en una hoja «CORTANTE BASAL …», con ER o EPR escrito a su derecha), no por su direccion.
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>La celda que dice que espectro usan el cortante basal y lo que va a ETABS, y lo que tiene ahora.</summary>
public sealed record EspectroDelCortanteApp(string Hoja, int Fila, int Columna, string? Actual)
{
    /// <summary>«'CORTANTE BASAL X'!M8».</summary>
    public string Nombre => "'" + Hoja + "'!" + LibroConFormato.NombreColumna(Columna) + Fila.ToString(System.Globalization.CultureInfo.InvariantCulture);
}

public static class EspectroDelCortante
{
    /// <summary>El dato de CadLink del renglon 0 que manda el boton (no se guarda: escribe la celda; LibroCalculo.Datos.cs).</summary>
    public const string Dato = "cortante.espectro";

    /// <summary>Lo que puede valer la celda (su lista en el libro).</summary>
    public static readonly IReadOnlyList<string> Opciones = new[] { "ER", "EPR" };

    private sealed record Hallada(int Version, (string Hoja, int Fila, int Columna)? Celda);

    private static readonly ConditionalWeakTable<LibroCalculo, Hallada> Halladas = new();

    /// <summary>La celda (en la primera hoja «CORTANTE BASAL …» que la tiene: la X) o null si el libro no la tiene.</summary>
    public static (string Hoja, int Fila, int Columna)? Celda(LibroCalculo calc)
    {
        if (Halladas.TryGetValue(calc, out var h) && h.Version == calc.Version)
        {
            return h.Celda;
        }

        var celda = Buscar(calc);
        Halladas.AddOrUpdate(calc, new Hallada(calc.Version, celda));
        return celda;
    }

    private static (string Hoja, int Fila, int Columna)? Buscar(LibroCalculo calc)
    {
        foreach (var hoja in calc.Hojas)
        {
            if (!SismoDeHoja.Normal(hoja.Nombre).StartsWith("cortante basal", StringComparison.Ordinal))
            {
                continue;
            }

            // El rotulo, arriba de la hoja (en la X: L8), y el primer valor escrito (no formula) a su derecha.
            foreach (var (k, cel) in hoja.Celdas.OrderBy(kv => kv.Key))
            {
                var (f, c) = HojaCalculo.DeClave(k);

                if (f > 40 || c > 30 || cel.Formula || cel.Valor is not string s || !SismoDeHoja.Normal(s).Contains("espectro?", StringComparison.Ordinal))
                {
                    continue;
                }

                for (var cc = c + 1; cc <= c + 3; cc++)
                {
                    if (hoja.Celdas.TryGetValue(HojaCalculo.Clave(f, cc), out var v) && !v.Formula && v.Valor is string t && Opcion(t) is not null)
                    {
                        return (hoja.Nombre, f, cc);
                    }
                }
            }
        }

        return null;
    }

    /// <summary>«ER» o «EPR» como lo escribe la lista de la celda (sin espacios, en mayusculas), o null si no es ninguno.</summary>
    public static string? Opcion(string? texto)
    {
        var t = (texto ?? string.Empty).Trim().ToUpperInvariant();
        return Opciones.FirstOrDefault(o => o == t);
    }

    /// <summary>Lo de la vista (la celda y lo que tiene), o null si el libro no tiene la celda.</summary>
    public static EspectroDelCortanteApp? Leer(LibroCalculo calc) =>
        Celda(calc) is { } c ? new EspectroDelCortanteApp(c.Hoja, c.Fila, c.Columna, Opcion(calc.Valor(c.Hoja, c.Fila, c.Columna) as string)) : null;

    /// <summary>Lo que manda el boton («ER» o «EPR»): se escribe en la celda de la copia de trabajo. False con el error.</summary>
    internal static bool Escribir(LibroCalculo calc, string texto, out string? error)
    {
        if (Opcion(texto) is not { } v)
        {
            error = $"El espectro para ETABS y el cortante basal es ER o EPR; «{(texto ?? string.Empty).Trim()}» no es ninguno.";
            return false;
        }

        if (Celda(calc) is not { } c)
        {
            error = "Este libro no tiene la celda «¿ESPECTRO?» de CORTANTE BASAL X (la que escoge el ER o el EPR).";
            return false;
        }

        error = null;
        return Opcion(calc.Valor(c.Hoja, c.Fila, c.Columna) as string) == v || calc.Escribir(c.Hoja, c.Fila, c.Columna, v, out error);
    }

    /// <summary>
    /// Lo que tiene la celda en un libro leido con su formato (para decir, al mandar los espectros a ETABS, cual se mando): «ER», «EPR»
    /// o null si el libro no la tiene.
    /// </summary>
    public static string? EnElLibro(LibroConFormato libro)
    {
        foreach (var info in libro.Hojas)
        {
            if (!SismoDeHoja.Normal(info.Nombre).StartsWith("cortante basal", StringComparison.Ordinal) || libro.Hoja(info.Nombre) is not { } hoja)
            {
                continue;
            }

            foreach (var ((f, c), cel) in hoja.Celdas.OrderBy(kv => kv.Key.Fila).ThenBy(kv => kv.Key.Columna))
            {
                if (f > 40 || c > 30 || cel.Valor is not string s || !SismoDeHoja.Normal(s).Contains("espectro?", StringComparison.Ordinal))
                {
                    continue;
                }

                for (var cc = c + 1; cc <= c + 3; cc++)
                {
                    if (hoja.Celdas.TryGetValue((f, cc), out var v) && Opcion(v.Valor as string) is { } o)
                    {
                        return o;
                    }
                }
            }
        }

        return null;
    }
}
