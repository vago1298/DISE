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
    /// Lo que se le pide a Excel en vivo por cada area de impresion: el area mas los renglones y
    /// columnas de titulo que se repiten (para que sus valores tambien esten al dia).
    /// </summary>
    public static List<RangoCeldas> Cajas(LibroConFormato libro, HojaConFormato hoja, string? rangoPedido)
    {
        var info = libro.Info(hoja.Nombre);
        return Rangos(libro, hoja, rangoPedido).Select(a => Caja(a, info)).ToList();
    }

    private static RangoCeldas Caja(RangoCeldas a, InfoHoja? info)
    {
        var f1 = info?.FilasDeTitulo is { } tf && tf.Desde < a.Fila1 ? tf.Desde : a.Fila1;
        var c1 = info?.ColumnasDeTitulo is { } tc && tc.Desde < a.Columna1 ? tc.Desde : a.Columna1;
        return new RangoCeldas(f1, c1, a.Fila2, a.Columna2);
    }

    /// <summary>
    /// Los pedazos en que sale una hoja en la memoria, cada uno una imagen (o tabla) que cabe en
    /// la hoja carta, como los imprime Excel:
    /// <list type="bullet">
    /// <item>uno por area de impresion (un libro puede partir una tabla ancha en bloques de
    /// columnas); las areas sin columnas visibles propias no salen;</item>
    /// <item>con las columnas y renglones de titulo («Imprimir titulos») delante, si el area no
    /// los trae;</item>
    /// <item>si el area es mas alta que la hoja (puesta al ancho de la hoja), en varios pedazos
    /// (Paginar), cada uno con sus titulos si los tiene; nunca a media celda combinada ni a
    /// media grafica;</item>
    /// <item>sin los renglones que no son dato: castillos sin medidas (SeccionesDelLibro) y,
    /// en hojas con columna de titulo, los renglones cuya celda de titulo es una formula que dio
    /// vacio (el muro que no existe).</item>
    /// </list>
    /// Cada pedazo es un rango (la «caja») con los renglones y columnas de adentro que no salen.
    /// «altoMaximoPt»: lo que cabe a lo alto, ya reducido al ancho de la hoja.
    /// «soloAreasConValores»: las areas que solo tienen dibujos no salen (cuando las graficas de
    /// la hoja van aparte, cada una por su nombre).
    /// «terminaEn»: desde el renglon que dice eso ya no sale nada (CatalogoMemoria.FinesDeHoja).
    /// «hasta»: la tabla llega hasta el ultimo renglon cuyo valor bajo ese encabezado es a lo mas ese numero; los de abajo no salen
    /// (CatalogoMemoria.CortesDeTabla: los espectros hasta Te = 3 s).
    /// «noSalen»: los bloques de la hoja que no aplican con los datos (BloquesOpcionales): los que
    /// abarcan todo el ancho quitan sus renglones; los que solo ocupan unas columnas (el reforzamiento
    /// con placas de la hoja TRABE, a la derecha) dejan esas celdas en blanco (PiezaDeHoja.CeldasFuera),
    /// y sus renglones sin nada mas tampoco salen.
    /// </summary>
    public static List<PiezaDeHoja> Piezas(LibroConFormato libro, HojaConFormato hoja, string? rangoPedido,
        Func<RangoCeldas, IReadOnlyDictionary<(int Fila, int Columna), object?>?>? vivosDe = null,
        double anchoUtilPt = 504, double altoMaximoPt = 600, bool soloAreasConValores = false, string? terminaEn = null,
        IReadOnlyList<RangoCeldas>? noSalen = null, (string Encabezado, double Hasta)? hasta = null)
    {
        var info = libro.Info(hoja.Nombre);
        var res = new List<PiezaDeHoja>();
        var pedido = RangoCeldas.TryParse(rangoPedido, out _);
        var tf = pedido ? null : info?.FilasDeTitulo;
        var tc = pedido ? null : info?.ColumnasDeTitulo;

        foreach (var area in Rangos(libro, hoja, rangoPedido))
        {
            var caja = pedido ? area : Caja(area, info);
            var vivos = vivosDe?.Invoke(caja);

            bool Visible(int c) => !hoja.ColumnasOcultas.Contains(c) && hoja.AnchoColumna(c) > 0.01;
            bool FilaVisible(int f) => !hoja.FilasOcultas.Contains(f) && hoja.AltoFila(f) > 0.01;

            var propias = Enumerable.Range(area.Columna1, area.Columnas).Where(Visible).ToList();

            // Un area con solo columnas de titulo (o ninguna visible) no aporta nada.
            if (propias.Count == 0
                || (tc is { } t0 && area.Columna1 > t0.Hasta && propias.All(c => c >= t0.Desde && c <= t0.Hasta)))
            {
                continue;
            }

            // Columnas de la caja que no son del area ni de titulo (las de en medio).
            var columnasFuera = new SortedSet<int>(Enumerable.Range(caja.Columna1, caja.Columnas)
                .Where(c => c < area.Columna1 && !(tc is { } t && c >= t.Desde && c <= t.Hasta)));

            object? Valor(int f, int c)
            {
                if (vivos is not null && vivos.TryGetValue((f, c), out var v))
                {
                    return v;
                }

                return hoja.Celdas.TryGetValue((f, c), out var cel) ? cel.Valor : null;
            }

            // Renglones que no son dato.
            var fuera = new SortedSet<int>(SeccionesDelLibro.FilasSinDatos(hoja, area, vivos));

            // Los bloques que no aplican: a todo lo ancho de la caja, sus renglones no salen; los de unas
            // columnas, esas celdas en blanco (y el renglon tampoco sale si no tiene nada mas).
            var enBlanco = new List<RangoCeldas>();

            foreach (var z in noSalen ?? Array.Empty<RangoCeldas>())
            {
                if (z.Fila2 < area.Fila1 || z.Fila1 > area.Fila2 || z.Columna2 < caja.Columna1 || z.Columna1 > caja.Columna2)
                {
                    continue;
                }

                var f1 = Math.Max(z.Fila1, area.Fila1);
                var f2 = Math.Min(z.Fila2, area.Fila2);

                if (z.Columna1 <= caja.Columna1 && z.Columna2 >= caja.Columna2)
                {
                    for (var f = f1; f <= f2; f++)
                    {
                        fuera.Add(f);
                    }

                    continue;
                }

                var zc = new RangoCeldas(f1, Math.Max(z.Columna1, caja.Columna1), f2, Math.Min(z.Columna2, caja.Columna2));

                for (var f = f1; f <= f2; f++)
                {
                    var conAlgo = Enumerable.Range(caja.Columna1, caja.Columnas)
                        .Any(c => (c < zc.Columna1 || c > zc.Columna2) && !columnasFuera.Contains(c) && Visible(c) && TieneValor(Valor(f, c)))
                        || hoja.Dibujos.Any(d => d.Celdas.Fila1 <= f && f <= d.Celdas.Fila2 && (d.Celdas.Columna2 < zc.Columna1 || d.Celdas.Columna1 > zc.Columna2)
                                                 && d.Celdas.Columna2 >= caja.Columna1 && d.Celdas.Columna1 <= caja.Columna2);

                    if (!conAlgo)
                    {
                        fuera.Add(f);
                    }
                }

                enBlanco.Add(zc);
            }

            var noSalenFilas = fuera;

            if (tc is { } tcol)
            {
                var desde = Math.Max(area.Fila1, (tf?.Hasta ?? area.Fila1 - 1) + 1);

                for (var f = desde; f <= area.Fila2; f++)
                {
                    if (hoja.Celdas.TryGetValue((f, tcol.Desde), out var cel) && cel.EsFormula
                        && Valor(f, tcol.Desde) is string { Length: 0 })
                    {
                        noSalenFilas.Add(f);
                    }
                }
            }

            // Lo que se ve, de arriba abajo; los titulos de arriba, si el area no los trae.
            var titulo = tf is { } tr && tr.Desde < area.Fila1
                ? Enumerable.Range(tr.Desde, tr.Hasta - tr.Desde + 1).Where(FilaVisible).ToList()
                : new List<int>();
            var cuerpo = Enumerable.Range(area.Fila1, area.Filas).Where(f => FilaVisible(f) && !noSalenFilas.Contains(f)).ToList();

            // Lo del final de la hoja que no va en la memoria (la trazabilidad de los datos de
            // IRREGULARIDADES): por su texto, porque el renglon cambia con el numero de niveles.
            if (terminaEn is { Length: > 0 } fin)
            {
                var corte = cuerpo.FindIndex(f => Enumerable.Range(caja.Columna1, caja.Columnas)
                    .Any(c => Valor(f, c) is string t && string.Equals(t.Trim(), fin, StringComparison.OrdinalIgnoreCase)));

                if (corte >= 0)
                {
                    cuerpo.RemoveRange(corte, cuerpo.Count - corte);
                }
            }

            // La tabla hasta un valor (ronda 23: los espectros hasta Te = 3 s): debajo del encabezado, desde el primer renglon cuyo valor
            // pasa del limite ya no sale nada. Por el valor, no por el renglon.
            if (hasta is { Encabezado.Length: > 0 } h)
            {
                var encabezado = cuerpo.SelectMany(f => Enumerable.Range(caja.Columna1, caja.Columnas).Select(c => (f, c)))
                    .Where(x => Valor(x.f, x.c) is string t && string.Equals(t.Trim(), h.Encabezado, StringComparison.OrdinalIgnoreCase))
                    .Select(x => ((int Fila, int Columna)?)x).FirstOrDefault();

                if (encabezado is { } e)
                {
                    var corte = cuerpo.FindIndex(f => f > e.Fila && NumeroDeCelda(Valor(f, e.Columna)) is { } v && v > h.Hasta + 1e-6);

                    if (corte >= 0)
                    {
                        cuerpo.RemoveRange(corte, cuerpo.Count - corte);
                    }
                }
            }

            // Las graficas, imagenes y cuadros de texto que caen en las columnas de la caja.
            var dibujos = hoja.Dibujos.Where(d => d.Celdas.Columna2 >= caja.Columna1 && d.Celdas.Columna1 <= caja.Columna2).ToList();

            // Los renglones vacios del final del area no salen (un area de impresion holgada,
            // como la de una tabla que crece con el numero de niveles); un renglon con una
            // grafica o un cuadro de texto encima no esta vacio. Si el area no tiene ningun
            // valor (solo graficas), se deja como esta, salvo que las graficas vayan aparte.
            bool ConValor(int f) => Enumerable.Range(caja.Columna1, caja.Columnas)
                .Any(c => !columnasFuera.Contains(c) && TieneValor(Valor(f, c)));
            bool ConAlgo(int f) => ConValor(f) || dibujos.Any(d => d.Celdas.Fila1 <= f && f <= d.Celdas.Fila2);

            if (cuerpo.Any(ConValor))
            {
                while (cuerpo.Count > 0 && cuerpo[^1] > (tf?.Hasta ?? 0) && !ConAlgo(cuerpo[^1]))
                {
                    cuerpo.RemoveAt(cuerpo.Count - 1);
                }
            }
            else if (soloAreasConValores)
            {
                continue;
            }

            if (cuerpo.Count == 0)
            {
                continue;
            }

            // Alto que cabe, segun lo que se reduce la imagen para caber a lo ancho.
            var visibles = Enumerable.Range(caja.Columna1, caja.Columnas).Where(c => Visible(c) && !columnasFuera.Contains(c)).ToList();
            var ancho = visibles.Sum(c => AnchoEnPuntos(hoja.AnchoColumna(c)));
            // La imagen se pone al ANCHO de la hoja (se agranda o se achica): lo que cabe a lo
            // alto es proporcional.
            var limite = altoMaximoPt * Math.Max(0.2, ancho / anchoUtilPt);

            // Los titulos de arriba que trae el area (sus primeros renglones) se repiten en los
            // pedazos de abajo.
            var repetir = tf is { } tr2 ? cuerpo.Where(f => f >= tr2.Desde && f <= tr2.Hasta).ToList() : new List<int>();

            // Donde no se puede cortar: a media celda combinada (los bloques de la tabla de
            // irregularidades) o a media grafica (la del cortante basal).
            var noCortar = new HashSet<int>();

            foreach (var (f1, f2) in hoja.Combinadas
                         .Where(cb => cb.Fila2 > cb.Fila1 && cb.Columna2 >= caja.Columna1 && cb.Columna1 <= caja.Columna2)
                         .Select(cb => (cb.Fila1, cb.Fila2))
                         .Concat(dibujos.Select(d => (d.Celdas.Fila1, d.Celdas.Fila2))))
            {
                for (var f = Math.Max(f1 + 1, area.Fila1); f <= Math.Min(f2, area.Fila2); f++)
                {
                    noCortar.Add(f);
                }
            }

            // Lo que se ve de cada renglon: vacio (ni valores ni dibujos en lo que se ve) o con un
            // solo texto (el titulo de un apartado: «EXCENTRICIDAD ACCIDENTAL NEGATIVA»).
            int Llenas(int f) => visibles.Count(c => TieneValor(Valor(f, c)));
            bool Vacio(int f) => Llenas(f) == 0 && !dibujos.Any(d => d.Celdas.Fila1 <= f && f <= d.Celdas.Fila2);
            bool Titular(int f) => Llenas(f) == 1 && visibles.Any(c => Valor(f, c) is string { Length: > 0 } s && s.Trim().Length > 0);

            var trozos = Paginar(cuerpo, titulo, titulo.Count > 0 ? titulo : repetir, repetir.ToHashSet(), hoja.AltoFila, limite,
                f => !noCortar.Contains(f), Vacio, Titular);

            foreach (var trozo in trozos)
            {
                var dentro = trozo.ToHashSet();
                var r = new RangoCeldas(trozo.Min(), caja.Columna1, trozo.Max(), caja.Columna2);
                var filasFuera = new SortedSet<int>(Enumerable.Range(r.Fila1, r.Filas).Where(f => !dentro.Contains(f)));
                var blancas = enBlanco.Where(z => z.Fila2 >= r.Fila1 && z.Fila1 <= r.Fila2)
                    .Select(z => new RangoCeldas(Math.Max(z.Fila1, r.Fila1), z.Columna1, Math.Min(z.Fila2, r.Fila2), z.Columna2))
                    .Where(z => Enumerable.Range(z.Fila1, z.Filas).Any(dentro.Contains))
                    .ToList();
                res.Add(new PiezaDeHoja(r, caja, filasFuera, columnasFuera) { CeldasFuera = blancas });
            }
        }

        return res;
    }

    /// <summary>
    /// Lo que un pedazo puede pasarse del alto de la hoja (20 %) para no partirse: sale apenas
    /// mas chico (al 83 % del ancho, o mas; en la memoria modelo el cortante basal va al 91 %)
    /// pero entero. Asi no quedan dos o tres renglones solos en otra pagina, y una grafica que
    /// llega al pie de la hoja (la del cortante basal, X y Y) va en la misma pagina que lo de
    /// arriba, como en la memoria modelo.
    /// </summary>
    public const double Holgura = 1.2;

    /// <summary>
    /// Parte los renglones que se ven de un area («cuerpo») en paginas de «limite» pt, como se
    /// haria a mano para que cada pagina salga grande y se lea:
    /// <list type="number">
    /// <item>si lo que queda cabe (con la holgura), va entero;</item>
    /// <item>si no, se corta antes del ultimo titulo de apartado (un renglon con un solo texto,
    /// despues de un renglon vacio: «EXCENTRICIDAD ACCIDENTAL NEGATIVA») que deje la pagina
    /// llena al menos al 60 %;</item>
    /// <item>si no hay, en el ultimo renglon que la deje llena al menos al 85 % (una tabla larga,
    /// renglon por renglon, con su encabezado repetido);</item>
    /// <item>si tampoco (una grafica o un bloque combinado a media pagina), en el primer corte
    /// que se pase de la pagina sin pasarse de la holgura: el pedazo sale apenas mas chico;</item>
    /// <item>y si no, en el ultimo titulo de apartado que llene un 30 %, en el ultimo corte que
    /// quepa o en el primero que se pueda.</item>
    /// </list>
    /// Nunca antes de un renglon de titulo («repetir»), ni con el pedazo sin datos, ni donde
    /// «sePuedeCortarAntes» diga que no (a media celda combinada o a media grafica). El primer
    /// pedazo empieza con «primerEncabezado» y los demas con «encabezado».
    /// </summary>
    private static List<List<int>> Paginar(IReadOnlyList<int> cuerpo, IReadOnlyList<int> primerEncabezado, IReadOnlyList<int> encabezado,
        IReadOnlySet<int> titulos, Func<int, double> alto, double limite, Func<int, bool> sePuedeCortarAntes,
        Func<int, bool> vacio, Func<int, bool> titular)
    {
        var res = new List<List<int>>();
        var s = 0;
        var cabeza = primerEncabezado;

        // Los renglones de titulo que trae el area van enteros en el primer pedazo, con al menos
        // un renglon de datos abajo: antes no se corta (los pedazos de despues los repiten, y
        // si se cortara antes saldrian dos veces). Lo de arriba de los titulos (el nombre de la
        // hoja) no cuenta como dato.
        var ultimoTitulo = -1;

        for (var k = 0; k < cuerpo.Count; k++)
        {
            if (titulos.Contains(cuerpo[k]))
            {
                ultimoTitulo = k;
            }
        }

        while (s < cuerpo.Count)
        {
            var altoCabeza = cabeza.Sum(alto);
            var total = altoCabeza + cuerpo.Skip(s).Sum(alto);

            if (total <= limite * Holgura)
            {
                res.Add(cabeza.Concat(cuerpo.Skip(s)).ToList());
                break;
            }

            // Los cortes que se pueden hacer, «antes de cuerpo[k]», con lo que mide el pedazo
            // hasta ahi. Mas alla de la holgura ya no hace falta buscar (basta el primero).
            var cortes = new List<(int K, double Alto, bool Apartado)>();
            var acumulado = altoCabeza + alto(cuerpo[s]);
            var conDatos = s > ultimoTitulo && !titulos.Contains(cuerpo[s]);

            for (var k = s + 1; k < cuerpo.Count; k++)
            {
                var f = cuerpo[k];

                if (conDatos && k > ultimoTitulo && !titulos.Contains(f) && sePuedeCortarAntes(f))
                {
                    var previo = cuerpo[k - 1];
                    cortes.Add((k, acumulado, vacio(previo) && alto(previo) >= 10 && titular(f)));

                    if (acumulado > limite * Holgura)
                    {
                        break;
                    }
                }

                acumulado += alto(f);
                conDatos |= k > ultimoTitulo && !titulos.Contains(f);
            }

            int? Ultimo(Func<(int K, double Alto, bool Apartado), bool> cumple) =>
                cortes.Where(cumple).Select(c => (int?)c.K).LastOrDefault();
            int? Primero(Func<(int K, double Alto, bool Apartado), bool> cumple) =>
                cortes.Where(cumple).Select(c => (int?)c.K).FirstOrDefault();

            var corte = Ultimo(c => c.Apartado && c.Alto <= limite && c.Alto >= 0.6 * limite)
                        ?? Ultimo(c => c.Alto <= limite && c.Alto >= 0.85 * limite)
                        ?? Primero(c => c.Alto > limite && c.Alto <= limite * Holgura)
                        ?? Ultimo(c => c.Apartado && c.Alto <= limite && c.Alto >= 0.3 * limite)
                        ?? Ultimo(c => c.Alto <= limite)
                        ?? Primero(c => c.Alto > limite);

            if (corte is not { } kc)
            {
                res.Add(cabeza.Concat(cuerpo.Skip(s)).ToList());
                break;
            }

            res.Add(cabeza.Concat(cuerpo.Skip(s).Take(kc - s)).ToList());
            s = kc;
            cabeza = encabezado;
        }

        return res;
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

    /// <summary>El numero de una celda (un numero, o un texto que lo es), o null.</summary>
    private static double? NumeroDeCelda(object? v) => v switch
    {
        double d => d,
        int i => i,
        string t when double.TryParse(t.Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var x) => x,
        _ => null,
    };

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
        IReadOnlyDictionary<(int Fila, int Columna), object?>? vivos = null, IReadOnlyCollection<int>? ocultar = null,
        IReadOnlyCollection<int>? ocultarColumnas = null, IReadOnlyList<RangoCeldas>? enBlanco = null)
    {
        var estilos = libro.Estilos;

        var columnas = Enumerable.Range(rango.Columna1, rango.Columnas)
            .Where(c => !hoja.ColumnasOcultas.Contains(c) && hoja.AnchoColumna(c) > 0.01 && ocultarColumnas?.Contains(c) != true)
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

                // Un bloque que no aplica (PiezaDeHoja.CeldasFuera): la celda va vacia, sin bordes ni relleno (si es
                // una combinada, con su tamaño, para que el renglon cubra la cuadricula).
                if (enBlanco is { Count: > 0 } && enBlanco.Any(z => z.Contiene(f, c)))
                {
                    fila.Celdas.Add(new CeldaTabla { ColSpan = span.Col, RowSpan = span.Row, Fila = origenF, Columna = origenC });
                    continue;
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

/// <summary>
/// Un pedazo de una hoja en la memoria: «Rango» (lo que se copia), «Caja» (lo que se le pide
/// a Excel en vivo: el area con sus titulos) y lo de adentro del rango que no sale.
/// </summary>
public sealed record PiezaDeHoja(RangoCeldas Rango, RangoCeldas Caja, IReadOnlySet<int> FilasFuera, IReadOnlySet<int> ColumnasFuera)
{
    /// <summary>
    /// Las celdas del pedazo que van en blanco: un bloque que no aplica y solo ocupa unas columnas (el
    /// reforzamiento con placas de la hoja TRABE). En la tabla salen vacias; la imagen de Excel no puede
    /// ocultar un pedazo de renglon, asi que ArmadorMemoria la pide en partes (PartesDeLaImagen).
    /// </summary>
    public IReadOnlyList<RangoCeldas> CeldasFuera { get; init; } = Array.Empty<RangoCeldas>();

    /// <summary>Para la cache de imagenes: el rango y lo que se oculta.</summary>
    public string Firma => $"{Rango}|f{Comprimir(FilasFuera)}|c{Comprimir(ColumnasFuera)}"
                           + (CeldasFuera.Count == 0 ? string.Empty : "|b" + string.Join(",", CeldasFuera));

    private static string Comprimir(IReadOnlySet<int> s)
    {
        var sb = new System.Text.StringBuilder();
        int? ini = null, prev = null;

        foreach (var x in s.OrderBy(v => v))
        {
            if (prev is { } p && x == p + 1)
            {
                prev = x;
                continue;
            }

            if (ini is not null)
            {
                sb.Append(ini).Append('-').Append(prev).Append(',');
            }

            ini = prev = x;
        }

        if (ini is not null)
        {
            sb.Append(ini).Append('-').Append(prev);
        }

        return sb.ToString();
    }
}
