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
            var copiado = comoImagen && c.Fila1 >= pz.Rango.Fila1 && c.Fila2 <= pz.Rango.Fila2 && c.Columna1 >= pz.Rango.Columna1 && c.Columna2 <= pz.Rango.Columna2
                          && !Enumerable.Range(c.Columna1, c.Columnas).Any(pz.ColumnasFuera.Contains);

            if (!copiado)
            {
                doc.Cuerpo.Add(new BloqueCroquis(escena, libro, hoja, f.Dibujos.FirstOrDefault()?.Nombre ?? "Croquis"));
            }
        }
    }
}
