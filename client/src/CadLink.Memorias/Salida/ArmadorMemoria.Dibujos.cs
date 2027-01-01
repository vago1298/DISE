using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Salida;

// ============================================================================
//  LOS DIBUJOS DE CADLINK EN LA MEMORIA (ver DibujosEnLaMemoria.cs)
//
//  Despues de los calculos de una hoja (de su ultima entrada, contando sus graficas aparte), cada dibujo
//  registrado que la hoja puede llevar pone sus figuras numeradas (o sus croquis, sin numero). Se calculan con el libro guardado y lo que Excel tenga en
//  pantalla (como el diagrama 3D: los datos en vivo se escriben en un calculo propio y el archivo no
//  se toca), y se guardan por libro, hoja y esos valores: rehacer la vista previa sin cambios no
//  recalcula nada.
// ============================================================================

public sealed partial class ArmadorMemoria
{
    /// <summary>
    /// ¿El libro lleva dibujos para la memoria (el diagrama 3D, un dibujo de CadLink registrado o los croquis de sus hojas)?
    /// Para mostrar la casilla de la seccion. No lee las hojas.
    /// </summary>
    public static bool TieneFiguras(LibroConFormato libro) =>
        TieneDiagrama(libro) || DibujosDeLaMemoria.AlgunoEn(libro) || libro.Hojas.Any(h => libro.TieneDibujo(h.Nombre));

    // Las figuras ya hechas, por libro y hoja: su firma, las figuras y los avisos.
    private readonly Dictionary<string, (string Firma, List<FiguraDeCadLink> Figuras, List<string> Avisos)> _dibujos = new(StringComparer.Ordinal);

    // Ronda 25: «Figuras 3D» de la memoria que se arma (ProyectoMemoria.Figuras3D).
    private string? _figuras3D;

    // El ultimo calculo de un libro con sus valores en vivo (las hojas de un libro se dibujan seguidas).
    private (string Clave, Calculo.LibroCalculo Calculo)? _calculoDeDibujos;

    private void AgregarDibujos(MemoriaArmada doc, string ruta, LibroConFormato libro, HojaConFormato hoja,
        IReadOnlyDictionary<string, IReadOnlyDictionary<(int Fila, int Columna), object?>>? vivos, string numero, string titulo,
        Func<string> siguienteFigura, IReadOnlyList<RangoCeldas>? rangos = null)
    {
        var dibujos = DibujosDeLaMemoria.Registrados.Where(d => d.PuedeLlevar(libro, hoja.Nombre)).ToList();

        if (dibujos.Count == 0)
        {
            return;
        }

        string firma;
        var otros = _librosDeLaMemoria.Where(x => !string.Equals(Clave(x), Clave(ruta), StringComparison.Ordinal)).ToList();

        try
        {
            var fi = new FileInfo(ruta);
            firma = fi.LastWriteTimeUtc.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|"
                    + fi.Length.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|" + Huella(DatosEnVivo(ruta, vivos))
                    + "|3d:" + (_figuras3D ?? "hoja");

            // Un dibujo que usa los otros libros de la memoria (los desplazamientos, el modelo de los modos) se rehace si cambian.
            if (dibujos.Any(d => d is DesplazamientosEnLaMemoria))
            {
                firma += "|" + string.Join(";", otros.Select(x => File.Exists(x)
                    ? x + "@" + new FileInfo(x).LastWriteTimeUtc.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture) + "," + new FileInfo(x).Length.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    : x));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Avisar(doc, $"{numero} {titulo}: los dibujos de la hoja «{hoja.Nombre}» no salen: {ex.Message}");
            return;
        }

        var cual = Clave(ruta) + "|" + hoja.Nombre + (rangos is null ? string.Empty : "|" + string.Join(",", rangos));
        (string Firma, List<FiguraDeCadLink> Figuras, List<string> Avisos) hechas;

        lock (_candado)
        {
            _dibujos.TryGetValue(cual, out hechas);
        }

        if (hechas.Firma != firma)
        {
            var figuras = new List<FiguraDeCadLink>();
            var avisos = new List<string>();
            var calc = CalculoConVivos(ruta, vivos, firma, out var error);

            if (calc is null)
            {
                avisos.Add($"no se pudo leer «{Path.GetFileName(ruta)}» ({error}).");
            }
            else
            {
                var hd = new HojaParaDibujar(ruta, libro, hoja, calc)
                {
                    Rangos = rangos,
                    OtrosLibros = otros,
                    AbrirLibro = r => Libro(r, out _),
                    Estilo3D = _figuras3D,
                };

                foreach (var d in dibujos)
                {
                    try
                    {
                        figuras.AddRange(d.Figuras(hd, avisos));
                    }
                    catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or ArithmeticException or FormatException
                                                   or IndexOutOfRangeException or KeyNotFoundException or NullReferenceException)
                    {
                        // Un dibujo que no se pudo armar no tumba la memoria: la seccion sale sin el.
                        avisos.Add($"no se pudo hacer {d.Nombre}: {ex.Message}");
                    }
                }
            }

            hechas = (firma, figuras, avisos);

            lock (_candado)
            {
                _dibujos[cual] = hechas;
            }
        }

        foreach (var a in hechas.Avisos)
        {
            Avisar(doc, $"{numero} {titulo}: hoja «{hoja.Nombre}»: {a}");
        }

        foreach (var f in hechas.Figuras.Where(x => x.Escenas.Count > 0))
        {
            // Un croquis (el mapa de las zonas sismicas): sin numero ni pie, como los croquis de las hojas.
            if (f.Croquis)
            {
                foreach (var escena in f.Escenas)
                {
                    doc.Cuerpo.Add(new BloqueCroquis(escena, Path.GetFileName(ruta), hoja.Nombre, f.Pie));
                }

                continue;
            }

            var bloque = new BloqueDibujo(f, siguienteFigura(), f.Pie, Path.GetFileName(ruta), hoja.Nombre);
            doc.Cuerpo.Add(bloque);
            doc.Figuras.Add(bloque);
        }
    }

    /// <summary>
    /// Despues de una hoja de espectro del MDOC (y de su grafica y su mapa): de donde salen la a0r y la c (las captura el usuario
    /// de su PRODISIS: CadLink no trae sus datos) y, si se usaron, que FRes y FSit son los de PRODISIS (RespuestaEnRocaDeHoja).
    /// Sale con o sin la casilla de los dibujos: es parte de los datos de la hoja.
    /// </summary>
    private void AgregarNotaDePRODISIS(MemoriaArmada doc, string ruta, LibroConFormato libro, HojaConFormato hoja,
        IReadOnlyDictionary<string, IReadOnlyDictionary<(int Fila, int Columna), object?>>? vivos)
    {
        // Sin leer el libro: solo las hojas «ESPECTRO (…» de un libro con CORTANTE BASAL (el de sismo), como el mapa.
        if (!hoja.Nombre.Trim().StartsWith("ESPECTRO (", StringComparison.OrdinalIgnoreCase)
            || !libro.Hojas.Any(h => h.Nombre.Trim().StartsWith("CORTANTE BASAL", StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        string firma;

        try
        {
            var fi = new FileInfo(ruta);
            firma = fi.LastWriteTimeUtc.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|"
                    + fi.Length.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|" + Huella(DatosEnVivo(ruta, vivos));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return;
        }

        if (CalculoConVivos(ruta, vivos, firma, out _) is { } calc && Calculo.RespuestaEnRocaDeHoja.NotaDeLaMemoria(calc, hoja.Nombre) is { } nota)
        {
            doc.Cuerpo.Add(new BloqueParrafo(nota, TipoParrafo.Normal));
        }
    }

    /// <summary>El calculo del libro con los datos que Excel tiene en pantalla (no las formulas), o null con el motivo.</summary>
    private Calculo.LibroCalculo? CalculoConVivos(string ruta,
        IReadOnlyDictionary<string, IReadOnlyDictionary<(int Fila, int Columna), object?>>? vivos, string firma, out string? error)
    {
        error = null;
        var clave = Clave(ruta) + "|" + firma;

        lock (_candado)
        {
            if (_calculoDeDibujos is { } ya && ya.Clave == clave)
            {
                return ya.Calculo;
            }
        }

        Calculo.LibroCalculo calc;

        try
        {
            calc = Calculo.LibroCalculo.Abrir(ruta);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or System.Xml.XmlException
                                       or InvalidOperationException)
        {
            error = ex.Message;
            return null;
        }

        foreach (var ((h, f, c), v) in DatosEnVivo(ruta, vivos))
        {
            if (v is ErrorExcel || calc.Hoja(h) is null || calc.EsFormula(h, f, c) || Calculo.LibroCalculo.Iguales(calc.Valor(h, f, c), v))
            {
                continue;
            }

            calc.Escribir(h, f, c, ComoSeEscribe(v), out _);
        }

        lock (_candado)
        {
            _calculoDeDibujos = (clave, calc);
        }

        return calc;
    }
}
