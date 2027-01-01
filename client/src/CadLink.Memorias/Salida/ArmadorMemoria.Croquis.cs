using CadLink.Diseno.Graficos;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Salida;

// ============================================================================
//  LOS CROQUIS DE LA HOJA, DESPUES DE SU PEDAZO (ver CroquisEnLaMemoria.cs)
// ============================================================================

public sealed partial class ArmadorMemoria
{
    // Los croquis ya pasados a escena, por libro y hoja: la huella de los dibujos y de sus textos ligados.
    private readonly Dictionary<string, (string Firma, List<(FiguraDeDibujos Figura, Escena2D Escena)> Croquis)> _croquis = new(StringComparer.Ordinal);

    /// <summary>Los croquis de la hoja (sin los que solo enmarcan o señalan celdas), cada uno con su escena.</summary>
    private List<(FiguraDeDibujos Figura, Escena2D Escena)> Croquis(LibroConFormato libro, HojaConFormato hoja)
    {
        if (hoja.Dibujos.Count == 0)
        {
            return new List<(FiguraDeDibujos, Escena2D)>();
        }

        var dibujos = DibujosDeHoja.Leer(libro, hoja.Nombre);
        var figuras = dibujos.Figuras.Where(f => !f.SoloMarcas && f.Formas > 0).ToList();

        if (figuras.Count == 0)
        {
            return new List<(FiguraDeDibujos, Escena2D)>();
        }

        // Los textos ligados dicen lo que dicen sus celdas en el libro (o lo que calculo CadLink).
        var texto = DibujosDeHoja.TextoDeCeldas(libro);
        string Ligado(TextoLigado l) => texto(l) ?? l.Guardado;
        var firma = dibujos.Huella + "|" + string.Join("\u0001", figuras.SelectMany(f => f.Ligados).Select(Ligado));
        var cual = (libro.Ruta ?? string.Empty) + "|" + hoja.Nombre;

        lock (_candado)
        {
            if (_croquis.TryGetValue(cual, out var ya) && ya.Firma == firma)
            {
                return ya.Croquis;
            }
        }

        var res = figuras.Select(f => (f, EscenaDeCroquis.Escena(f, Ligado))).Where(x => x.Item2.Primitivas.Count > 0).ToList();

        lock (_candado)
        {
            _croquis[cual] = (firma, res);
        }

        return res;
    }

    /// <summary>
    /// ¿La imagen de Excel del pedazo ya trae el croquis? Range.CopyPicture copia las formas que estan encima del rango. Antes solo
    /// contaba si el croquis cabia entero en el pedazo; uno que se salia un renglon (el cuadro de texto con la formula de Mo de MOMENTOS
    /// TORSIONANTES DINAMICO, A87:H89, con un area que acaba en el 88) salia dos veces: en la imagen y otra vez como croquis, con la
    /// ecuacion en un renglon («elimina esa fórmula en momentos porque ya tiene una, esa está de más», ronda 23). Ahora basta con que la
    /// mitad de sus renglones o mas caigan en el pedazo (sus columnas, todas, como antes).
    /// </summary>
    public static bool LoCopioExcel(RangoCeldas c, PiezaDeHoja pz)
    {
        var r = pz.Rango;
        var renglones = Math.Min(c.Fila2, r.Fila2) - Math.Max(c.Fila1, r.Fila1) + 1;
        var columnas = c.Columna1 >= r.Columna1 && c.Columna2 <= r.Columna2 && !Enumerable.Range(c.Columna1, c.Columnas).Any(pz.ColumnasFuera.Contains);
        return renglones > 0 && 2 * renglones >= c.Filas && columnas;
    }

    /// <summary>
    /// Pone despues de un pedazo de la hoja los croquis que empiezan en el o arriba (o todos los que quedan, si es el
    /// ultimo). Con la imagen de Excel no van los que Excel ya copio enteros en ese pedazo. «puestos»: los que ya
    /// salieron en la seccion.
    /// </summary>
    private static void PonerCroquis(MemoriaArmada doc, List<(FiguraDeDibujos Figura, Escena2D Escena)> croquis, HashSet<int> puestos,
        PiezaDeHoja pz, bool comoImagen, bool ultimo, string libro, string hoja)
    {
        foreach (var (f, escena) in croquis)
        {
            var c = f.Celdas;

            if (puestos.Contains(f.Indice) || (!ultimo && c.Fila1 > pz.Rango.Fila2))
            {
                continue;
            }

            puestos.Add(f.Indice);

            if (!(comoImagen && LoCopioExcel(c, pz)))
            {
                doc.Cuerpo.Add(new BloqueCroquis(escena, libro, hoja, f.Dibujos.FirstOrDefault()?.Nombre ?? "Croquis"));
            }
        }
    }
}
