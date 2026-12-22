using System.Globalization;

namespace CadLink.Memorias.Excel;

// ============================================================================
//  DE UNA HOJA DE EXCEL A UNA TABLA DE LA MEMORIA
//
//  Toma un rango de la hoja (el que se pidio, o el area de impresion, o lo usado) y lo deja
//  listo para pintarse en HTML o en Word: solo renglones y columnas visibles, anchos y altos
//  en puntos, combinadas como colspan/rowspan y el texto ya con su formato de numero.
//
//  Los valores «en vivo» (lo que esta en Excel ahora mismo, aunque no se haya guardado) se
//  pasan en «vivos» y ganan sobre los guardados en el archivo.
// ============================================================================

/// <summary>Una celda de la tabla de la memoria. Las celdas tapadas por una combinada no existen (null).</summary>
public sealed class CeldaTabla
{
    public string Texto { get; init; } = string.Empty;
    public EstiloCelda Estilo { get; init; } = EstiloCelda.PorOmision;
    public int ColSpan { get; set; } = 1;
    public int RowSpan { get; set; } = 1;
    /// <summary>Alineacion horizontal ya decidida: left, center, right o justify.</summary>
    public string Alineacion { get; init; } = "left";
    /// <summary>Color del texto si el formato de numero lo cambia ([Rojo]), o null.</summary>
    public string? ColorFormato { get; init; }
    /// <summary>Bordes finales, ya combinando los de las celdas cubiertas por la combinada.</summary>
    public BordeExcel Derecho { get; set; }
    public BordeExcel Abajo { get; set; }
    /// <summary>La celda de Excel de donde sale (la primera, si es combinada).</summary>
    public int Fila { get; init; }
    public int Columna { get; init; }
    /// <summary>Es formula: no se edita, la calcula Excel.</summary>
    public bool EsFormula { get; init; }
}

public sealed class FilaTabla
{
    public double AltoPt { get; init; }
    public List<CeldaTabla?> Celdas { get; } = new();
}

public sealed class TablaMemoria
{
    public string Hoja { get; init; } = string.Empty;
    public RangoCeldas Rango { get; init; }
    public List<double> AnchosPt { get; } = new();

    /// <summary>La columna y el renglon de Excel de cada columna y renglon de la tabla (para poner los botones).</summary>
    public List<int> ColumnasExcel { get; } = new();
    public List<int> FilasExcel { get; } = new();

    /// <summary>
    /// La posicion en puntos, dentro de la tabla, de un punto de la hoja (columna o renglon y su
    /// desplazamiento). Lo que cae en columnas o renglones ocultos o fuera se pega a la orilla.
    /// </summary>
    public double X(int columna, double despl)
    {
        var x = 0.0;

        for (var i = 0; i < ColumnasExcel.Count; i++)
        {
            if (ColumnasExcel[i] == columna)
            {
                return x + Math.Min(despl, AnchosPt[i]);
            }

            if (ColumnasExcel[i] > columna)
            {
                return x;
            }

            x += AnchosPt[i];
        }

        return x;
    }

    public double Y(int fila, double despl)
    {
        var y = 0.0;

        for (var i = 0; i < FilasExcel.Count; i++)
        {
            if (FilasExcel[i] == fila)
            {
                return y + Math.Min(despl, Filas[i].AltoPt);
            }

            if (FilasExcel[i] > fila)
            {
                return y;
            }

            y += Filas[i].AltoPt;
        }

        return y;
    }
    public List<FilaTabla> Filas { get; } = new();
    /// <summary>Se recorto porque pasaba del maximo de renglones.</summary>
    public bool Recortada { get; init; }

    /// <summary>Formulas sin resultado guardado (el libro no se ha guardado en Excel).</summary>
    public int FormulasSinValor { get; set; }

    public double AnchoTotalPt => AnchosPt.Sum();

    /// <summary>
    /// Matriz de quien ocupa cada posicion: la celda que empieza ahi, o la combinada que la
    /// tapa (con la fila y columna donde empieza). Hace falta para el Word, que pide una celda
    /// de continuacion en cada renglon de una combinada vertical.
    /// </summary>
    public (CeldaTabla Celda, int Fila, int Columna)?[,] Ocupacion()
    {
        var m = new (CeldaTabla, int, int)?[Filas.Count, AnchosPt.Count];

        for (var f = 0; f < Filas.Count; f++)
        {
            for (var c = 0; c < Filas[f].Celdas.Count && c < AnchosPt.Count; c++)
            {
                var celda = Filas[f].Celdas[c];

                if (celda is null)
                {
                    continue;
                }

                for (var df = 0; df < celda.RowSpan && f + df < Filas.Count; df++)
                {
                    for (var dc = 0; dc < celda.ColSpan && c + dc < AnchosPt.Count; dc++)
                    {
                        m[f + df, c + dc] = (celda, f, c);
                    }
                }
            }
        }

        return m;
    }
}

public static class TablaDeHoja
{
    /// <summary>Renglones como maximo por tabla, para que una hoja enorme no ahogue la memoria.</summary>
    public const int MaximoFilas = 1500;

    /// <summary>Columnas como maximo por tabla.</summary>
    public const int MaximoColumnas = 80;

    /// <summary>
    /// Los rangos que se van a copiar de una hoja: el pedido, o el area de impresion, o lo usado.
    /// </summary>
    public static List<RangoCeldas> Rangos(LibroConFormato libro, HojaConFormato hoja, string? rangoPedido)
    {
        if (RangoCeldas.TryParse(rangoPedido, out var pedido))
        {
            return new List<RangoCeldas> { pedido };
        }

        var info = libro.Info(hoja.Nombre);

        if (info is not null && info.AreaDeImpresion.Count > 0)
        {
            return info.AreaDeImpresion.ToList();
        }

        var usado = RangoUsado(hoja);
        return usado is null ? new List<RangoCeldas>() : new List<RangoCeldas> { usado.Value };
    }

    /// <summary>
    /// Lo que se ve de la hoja en la pestaña «Hojas de cálculo»: todo lo que se imprime (todas
    /// sus areas, no solo la primera) y, ademas, hasta donde llegan sus botones de macro y sus
    /// dibujos, para que se vean y se puedan pulsar aunque esten fuera de lo que se imprime.
    /// </summary>
    public static RangoCeldas? RangoDeVista(LibroConFormato libro, HojaConFormato hoja,
        IEnumerable<BotonMacro>? botones = null, IEnumerable<ImagenDeHoja>? dibujos = null)
    {
        var rangos = Rangos(libro, hoja, null);

        if (rangos.Count == 0)
        {
            return null;
        }

        int f1 = rangos.Min(r => r.Fila1), c1 = rangos.Min(r => r.Columna1);
        int f2 = rangos.Max(r => r.Fila2), c2 = rangos.Max(r => r.Columna2);

        foreach (var (bf1, bc1, bf2, bc2) in (botones ?? Enumerable.Empty<BotonMacro>()).Select(b => (b.Fila1, b.Columna1, b.Fila2, b.Columna2))
                     .Concat((dibujos ?? Enumerable.Empty<ImagenDeHoja>()).Select(d => (d.Fila1, d.Columna1, d.Fila2, d.Columna2))))
        {
            // Un dibujo muy lejos (fuera de las 200 columnas o 2000 renglones) no agranda la vista.
            if (bc2 > 200 || bf2 > 2000)
            {
                continue;
            }

            f1 = Math.Min(f1, bf1);
            c1 = Math.Min(c1, bc1);
            f2 = Math.Max(f2, bf2);
            c2 = Math.Max(c2, bc2);
        }

        return new RangoCeldas(f1, c1, f2, c2);
    }

    /// <summary>
    /// Lo usado de la hoja: hasta donde hay valores, crecido para abarcar las combinadas que lo
    /// tocan y los bordes que lo rodean. Las celdas con puro formato muy lejos de los datos
    /// (un renglon entero pintado) no cuentan.
    /// </summary>
    public static RangoCeldas? RangoUsado(HojaConFormato hoja)
    {
        int f1 = int.MaxValue, c1 = int.MaxValue, f2 = 0, c2 = 0;

        foreach (var ((f, c), celda) in hoja.Celdas)
        {
            if (!TieneValor(celda.Valor))
            {
                continue;
            }

            f1 = Math.Min(f1, f);
            c1 = Math.Min(c1, c);
            f2 = Math.Max(f2, f);
            c2 = Math.Max(c2, c);
        }

        if (f2 == 0)
        {
            return null;
        }

        var r = new RangoCeldas(f1, c1, f2, c2);

        // Las combinadas que tocan el rango lo agrandan (un titulo combinado de A1:K1 con el
        // texto en A1 tiene que salir completo).
        bool crecio;

        do
        {
            crecio = false;

            foreach (var cb in hoja.Combinadas)
            {
                if (!r.Toca(cb))
                {
                    continue;
                }

                var n = new RangoCeldas(Math.Min(r.Fila1, cb.Fila1), Math.Min(r.Columna1, cb.Columna1),
                    Math.Max(r.Fila2, cb.Fila2), Math.Max(r.Columna2, cb.Columna2));

                if (n != r)
                {
                    r = n;
                    crecio = true;
                }
            }
        }
        while (crecio);

        return r;
    }

    private static bool TieneValor(object? v) => v switch
    {
        null => false,
        string s => s.Trim().Length > 0,
        _ => true,
    };

    /// <summary>
    /// Arma la tabla de un rango de la hoja. «ocultar»: renglones que tampoco salen, ademas de
    /// los ocultos en el libro (los de castillos sin datos, en la memoria).
    /// </summary>
    public static TablaMemoria Extraer(LibroConFormato libro, HojaConFormato hoja, RangoCeldas rango,
        IReadOnlyDictionary<(int Fila, int Columna), object?>? vivos = null, IReadOnlyCollection<int>? ocultar = null)
    {
        var estilos = libro.Estilos;

        var columnas = Enumerable.Range(rango.Columna1, rango.Columnas)
            .Where(c => !hoja.ColumnasOcultas.Contains(c) && hoja.AnchoColumna(c) > 0.01)
            .Take(MaximoColumnas)
            .ToList();

        var todasFilas = Enumerable.Range(rango.Fila1, rango.Filas)
            .Where(f => !hoja.FilasOcultas.Contains(f) && hoja.AltoFila(f) > 0.01 && ocultar?.Contains(f) != true)
            .ToList();

        var recortada = todasFilas.Count > MaximoFilas;
        var filas = recortada ? todasFilas.Take(MaximoFilas).ToList() : todasFilas;

        var tabla = new TablaMemoria { Hoja = hoja.Nombre, Rango = rango, Recortada = recortada };

        foreach (var c in columnas)
        {
            tabla.AnchosPt.Add(AnchoEnPuntos(hoja.AnchoColumna(c)));
        }

        tabla.ColumnasExcel.AddRange(columnas);
        tabla.FilasExcel.AddRange(filas);

        var indiceColumna = new Dictionary<int, int>();

        for (var i = 0; i < columnas.Count; i++)
        {
            indiceColumna[columnas[i]] = i;
        }

        var indiceFila = new Dictionary<int, int>();

        for (var i = 0; i < filas.Count; i++)
        {
            indiceFila[filas[i]] = i;
        }

        // Las combinadas que caen en el rango, por su celda de arriba a la izquierda visible.
        var tapadas = new HashSet<(int, int)>();
        var anclas = new Dictionary<(int, int), (RangoCeldas Region, int ColSpan, int RowSpan)>();

        foreach (var cb in hoja.Combinadas)
        {
            if (!rango.Toca(cb))
            {
                continue;
            }

            var colsVis = columnas.Where(c => c >= cb.Columna1 && c <= cb.Columna2).ToList();
            var filasVis = filas.Where(f => f >= cb.Fila1 && f <= cb.Fila2).ToList();

            if (colsVis.Count == 0 || filasVis.Count == 0)
            {
                continue;
            }

            anclas[(filasVis[0], colsVis[0])] = (cb, colsVis.Count, filasVis.Count);

            foreach (var f in filasVis)
            {
                foreach (var c in colsVis)
                {
                    if (f != filasVis[0] || c != colsVis[0])
                    {
                        tapadas.Add((f, c));
                    }
                }
            }
        }

        foreach (var f in filas)
        {
            var fila = new FilaTabla { AltoPt = hoja.AltoFila(f) };

            foreach (var c in columnas)
            {
                if (tapadas.Contains((f, c)))
                {
                    fila.Celdas.Add(null);
                    continue;
                }

                // En una combinada el valor y el estilo son los de su primera celda, aunque esa
                // celda este oculta.
                var origenF = f;
                var origenC = c;
                var span = (Col: 1, Row: 1);
                RangoCeldas? combinada = null;

                if (anclas.TryGetValue((f, c), out var an))
                {
                    origenF = an.Region.Fila1;
                    origenC = an.Region.Columna1;
                    span = (an.ColSpan, an.RowSpan);
                    combinada = an.Region;
                }

                hoja.Celdas.TryGetValue((origenF, origenC), out var celda);
                var valor = celda.Valor;

                if (vivos is not null && vivos.TryGetValue((origenF, origenC), out var vivo))
                {
                    valor = vivo;
                }

                // Solo la que no trae resultado: un «""» calculado (renglon sin datos) es un resultado.
                if (celda.EsFormula && valor is null)
                {
                    tabla.FormulasSinValor++;
                }

                var estilo = estilos.Estilo(hoja.EstiloEn(origenF, origenC));
                var (texto, color) = Texto(valor, estilo, libro.Fecha1904);

                var nueva = new CeldaTabla
                {
                    Texto = texto,
                    Estilo = estilo,
                    ColSpan = span.Col,
                    RowSpan = span.Row,
                    Alineacion = Alinear(estilo.Horizontal, valor),
                    ColorFormato = color,
                    Derecho = estilo.Derecho,
                    Abajo = estilo.Abajo,
                    Fila = origenF,
                    Columna = origenC,
                    EsFormula = celda.EsFormula,
                };

                if (combinada is { } cmb)
                {
                    // El borde derecho y el de abajo de una combinada los traen las celdas del
                    // borde derecho y de abajo de la combinada, no la primera.
                    var der = estilos.Estilo(hoja.EstiloEn(cmb.Fila1, cmb.Columna2)).Derecho;
                    var aba = estilos.Estilo(hoja.EstiloEn(cmb.Fila2, cmb.Columna1)).Abajo;
                    nueva.Derecho = der.Hay ? der : nueva.Derecho;
                    nueva.Abajo = aba.Hay ? aba : nueva.Abajo;
                }

                fila.Celdas.Add(nueva);
            }

            tabla.Filas.Add(fila);
        }

        Desbordar(tabla, hoja, filas, columnas, estilos);
        return tabla;
    }

    /// <summary>
    /// En Excel, un texto que no cabe en su celda se sigue pintando sobre las de la derecha si
    /// estan vacias. En una tabla de Word o HTML se partiria en renglones y la hoja se veria
    /// distinta, asi que esas celdas vacias se juntan con la del texto, como una combinada.
    /// </summary>
    private static void Desbordar(TablaMemoria tabla, HojaConFormato hoja, List<int> filas, List<int> columnas, EstilosExcel estilos)
    {
        for (var f = 0; f < tabla.Filas.Count; f++)
        {
            var celdas = tabla.Filas[f].Celdas;

            for (var c = 0; c < celdas.Count; c++)
            {
                var celda = celdas[c];

                if (celda is null || celda.ColSpan != 1 || celda.RowSpan != 1 || celda.Texto.Length == 0
                    || celda.Estilo.Ajustar || celda.Alineacion != "left")
                {
                    continue;
                }

                var necesario = AnchoTexto(celda.Texto, celda.Estilo.TamanoPt, celda.Estilo.Negrita);
                var ancho = tabla.AnchosPt[c];
                var hasta = c;

                while (ancho < necesario && hasta + 1 < celdas.Count)
                {
                    var siguiente = celdas[hasta + 1];

                    if (siguiente is null || siguiente.Texto.Length > 0 || siguiente.ColSpan != 1 || siguiente.RowSpan != 1
                        || siguiente.Estilo.Relleno != celda.Estilo.Relleno || TieneBordeInterior(celda, siguiente))
                    {
                        break;
                    }

                    hasta++;
                    ancho += tabla.AnchosPt[hasta];
                }

                if (hasta == c)
                {
                    continue;
                }

                celda.ColSpan = hasta - c + 1;
                var ultima = celdas[hasta]!;
                celda.Derecho = ultima.Derecho;

                for (var k = c + 1; k <= hasta; k++)
                {
                    celdas[k] = null;
                }

                c = hasta;
            }
        }
    }

    private static bool TieneBordeInterior(CeldaTabla izquierda, CeldaTabla derecha) =>
        izquierda.Derecho.Hay || derecha.Estilo.Izquierdo.Hay;

    /// <summary>Ancho aproximado de un texto en puntos (Calibri/Arial: medio em por letra).</summary>
    public static double AnchoTexto(string texto, double tamano, bool negrita) =>
        texto.Length * tamano * (negrita ? 0.56 : 0.5) + 4;

    /// <summary>
    /// El «width» de una columna (en caracteres del digito mas ancho de la fuente normal, 7 px
    /// con Calibri 11, con el margen ya incluido) a puntos, con la formula del estandar:
    /// px = Truncar((256 * ancho + Truncar(128 / 7)) / 256 * 7), y 1 px = 0.75 pt.
    /// </summary>
    public static double AnchoEnPuntos(double ancho) =>
        ancho <= 0 ? 0 : Math.Truncate(((256 * ancho) + Math.Truncate(128.0 / 7)) / 256 * 7) * 0.75;

    private static string Alinear(string horizontal, object? valor) => horizontal switch
    {
        "center" or "centerContinuous" => "center",
        "right" => "right",
        "justify" or "distributed" => "justify",
        "left" or "fill" => "left",
        // General: los numeros a la derecha, los logicos y errores al centro, el texto a la izquierda.
        _ => valor switch
        {
            double => "right",
            bool or ErrorExcel => "center",
            _ => "left",
        },
    };

    /// <summary>El texto visible de un valor con el formato de su celda.</summary>
    public static (string Texto, string? Color) Texto(object? valor, EstiloCelda estilo, bool fecha1904 = false)
    {
        switch (valor)
        {
            case null:
                return (string.Empty, null);
            case double d:
                return FormatoNumero.Formatear(fecha1904 && EsFormatoFecha(estilo.FormatoNumero) ? d + 1462 : d, estilo.FormatoNumero);
            case int i:
                return FormatoNumero.Formatear(i, estilo.FormatoNumero);
            case bool b:
                return (b ? "VERDADERO" : "FALSO", null);
            case ErrorExcel e:
                return (e.Texto, null);
            case string s:
                return (FormatoNumero.FormatearTexto(s, estilo.FormatoNumero), null);
            case DateTime dt:
                return FormatoNumero.Formatear(dt.ToOADate(), estilo.FormatoNumero);
            default:
                return (Convert.ToString(valor, CultureInfo.InvariantCulture) ?? string.Empty, null);
        }
    }

    private static bool EsFormatoFecha(string formato) =>
        formato.IndexOfAny(new[] { 'y', 'd' }) >= 0 && !formato.Contains('0');
}
