using System.Diagnostics;
using System.Text.RegularExpressions;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Calculo;

// ============================================================================
//  CADA HOJA DE CALCULO COMO UNA APP (COMO MDOC VIENTO)
//
//  En lugar de la cuadricula de Excel, la hoja se muestra como una aplicacion: sus apartados
//  («1. DATOS GENERALES Y MATERIALES») como tarjetas; cada renglon con su nombre
//  («Claro corto, a1»), el dato para escribir (o la lista para elegir), el resultado, su
//  unidad, la revision («CUMPLE / NO CUMPLE» en verde o rojo) y la referencia de la norma; las
//  tablas (espectro, muros por nivel) como tablas; y los botones de macro en el apartado donde
//  estan en la hoja. Los calculos los hace CadLink en codigo (LibroCalculo), con la logica de
//  las formulas del libro; el libro de Excel no se abre.
//
//  Todo sale de la hoja misma, sin nada escrito para un libro en particular, asi que sirve
//  para los libros de la empresa y para los que se agreguen despues:
//    - un DATO es una celda sin formula que usan las formulas, que tiene una lista, o un numero
//      con el color de los datos de la hoja (el relleno de casi todas las que usan las formulas);
//    - un RESULTADO es una celda con formula (las de puro numero, «=0.9», son un valor fijo);
//      las formulas de puro texto («="t·m"», como pone TRABES sus unidades) son texto;
//    - lo demas es texto: el nombre del renglon (lo que esta a la izquierda), la unidad (un
//      texto corto a la derecha) y las notas (lo que sigue);
//    - el titulo de un apartado es un renglon con un solo texto corto, en mayusculas o en
//      negritas o con relleno (no «WT», que es el denominador de una fraccion);
//    - una fraccion se escribe en Excel en dos renglones (el nombre arriba con una raya abajo,
//      el denominador abajo, y el resultado combinado en los dos): se junta en «V0/WT»;
//    - un renglon con cuatro o mas datos o resultados es parte de una tabla; los que le siguen
//      pegados con menos valores (un muro al que aun le faltan datos) tambien; su encabezado
//      son los renglones de textos de arriba (hasta dos, como «LONGITUD» y «L (m)»);
//    - un encabezado de tres o mas renglones (o con datos dentro, como la lista de la varilla de
//      MC-PB de Rev. Muros) se lee como en la hoja: los grupos combinados sobre sus columnas, los
//      nombres, los simbolos con su unidad; las listas y resultados del encabezado van arriba de su
//      columna y el renglon de las notas, como la ayuda de cada columna (TablaApp.Niveles);
//    - las hojas con dos columnas de calculo lado a lado (TRABES: el armado a la izquierda y
//      las revisiones a la derecha, separadas por columnas vacias) se leen como dos paneles:
//      primero todo el izquierdo y luego el derecho, como se leeria en papel.
//  Al exportar a Excel sale el libro de la empresa con su formato y los datos de la app.
// ============================================================================

/// <summary>
/// Un dato o un resultado de la app. «FormulaDelLibro»: en un dato que es una formula del libro que se puede
/// forzar (CeldasForzables), esa formula («=IF(…)»); «Forzada»: se escribio a mano encima; «Daria»: lo que daria
/// la formula con los datos de ahora (solo si esta forzada); «Origen»: quien la puso, si no fue el usuario a mano
/// («como PRODISIS»: FSit y FRes de ESPECTRO (ER), RespuestaEnRocaDeHoja).
/// </summary>
public sealed record CampoApp(int Fila, int Columna, bool EsDato, string Texto, string Crudo, string Estado, IReadOnlyList<string>? Opciones,
    string? FormulaDelLibro = null, bool Forzada = false, string? Daria = null, string? Origen = null);

/// <summary>
/// Un renglon de la app: nombre, sus datos o resultados, unidad y nota. «Entre»: los textos
/// que van entre sus valores, por columna («B menor =» entre dos datos).
/// </summary>
public sealed record RenglonApp(int Fila, string Etiqueta, IReadOnlyList<CampoApp> Valores, string? Unidad, string? Nota,
    IReadOnlyDictionary<int, string>? Entre = null)
{
    /// <summary>Un total que la pagina resalta (ronda 27: las cargas muertas, la viva maxima y la de diseño del libro de cargas).</summary>
    public bool Total { get; init; }
}

/// <summary>
/// Una tabla de la hoja. Encabezados por columna (con «\n» si vienen de dos renglones); cada
/// celda es un CampoApp, un texto (string: el nombre del muro, el nivel) o null.
/// </summary>
public sealed record TablaApp(IReadOnlyList<int> Columnas, IReadOnlyList<string> Encabezados, IReadOnlyList<IReadOnlyList<object?>> Filas, int Omitidas,
    int Fila1 = 0, int Fila2 = 0)
{
    /// <summary>
    /// El encabezado de varios renglones, como en la hoja (grupos, nombres, simbolos, las listas de la
    /// columna y sus notas), o null si la tabla trae el de uno o dos renglones de siempre (Encabezados).
    /// </summary>
    public EncabezadoDeTabla? Niveles { get; init; }

    /// <summary>
    /// El encabezado es el de la tabla anterior (EJE Y debajo de EJE X): sus listas son las mismas celdas
    /// y en la pagina van como espejo de las de la primera (no entran dos veces en Celdas).
    /// </summary>
    public bool EncabezadoRepetido { get; init; }

    /// <summary>
    /// El texto de la celda combinada que en la hoja abarca a lo alto toda la tabla, a su izquierda (la
    /// condicion 4 de IRREGULARIDADES junto a sus pisos), o null. En la pagina va a la izquierda, a lo alto de
    /// todos los renglones de la tabla, como en la hoja.
    /// </summary>
    public string? Lateral { get; init; }

    /// <summary>
    /// El resultado combinado que en la hoja abarca a lo alto toda la tabla, a su derecha (la revision de la
    /// condicion: «NO CUMPLE»), o null. Va a la derecha, a lo alto de la tabla; entra en las celdas de la app.
    /// </summary>
    public CampoApp? Veredicto { get; init; }

    /// <summary>
    /// En una tabla con texto a la izquierda (Lateral): las celdas combinadas de la hoja dentro de la tabla, por
    /// su celda de arriba a la izquierda, con cuantos renglones y columnas de la tabla abarcan; null en las demas.
    /// </summary>
    public IReadOnlyDictionary<(int Fila, int Columna), (int Renglones, int Columnas)>? Abarca { get; init; }

    /// <summary>Las celdas de dato o resultado del encabezado que son de esta tabla (no las de un encabezado repetido), por columna.</summary>
    public IEnumerable<CampoApp> Controles => Niveles is { } n && !EncabezadoRepetido
        ? Columnas.Where(n.Controles.ContainsKey).SelectMany(c => n.Controles[c])
        : Enumerable.Empty<CampoApp>();

    /// <summary>
    /// El nombre de una columna de la hoja para un renglon de la app (el de un control del encabezado):
    /// el nombre y el simbolo («BARRA HORIZ., #»), sin la flecha de las listas.
    /// </summary>
    public string NombreDeColumna(int columna)
    {
        var i = Columnas.ToList().IndexOf(columna);
        var partes = (i >= 0 && i < Encabezados.Count ? Encabezados[i] : string.Empty)
            .Split('\n').Select(x => x.Replace("▼", string.Empty).Trim()).Where(x => x.Length > 0).ToList();
        return string.Join(", ", partes);
    }
}

/// <summary>
/// Una celda del encabezado de varios renglones: su texto, las columnas de la hoja que abarca (la celda
/// combinada, de Columna1 a Columna2), el nivel donde empieza (0 arriba) y cuantos niveles abarca.
/// </summary>
public sealed record CeldaDeEncabezado(string Texto, int Columna1, int Columna2, int Nivel, int Alto);

/// <summary>
/// El encabezado de varios renglones de una tabla, como lo trae la hoja (MC-PB de Rev. Muros: el grupo
/// «CORTANTE Y REFUERZO DISTRIBUIDO» combinado sobre sus columnas, el nombre «BARRA HORIZ.», el simbolo
/// «# ▼» y, abajo, la lista de la varilla y las notas de cada columna). Por columna de la hoja:
/// «Controles», las celdas de dato o resultado del encabezado que valen para toda la columna (la varilla
/// del refuerzo distribuido, la malla y su area en CS); «UnidadDeLista», el texto corto junto a un control
/// («caras», «kg/cm²»); «Ayudas», las notas de la columna (de donde sale, el inciso de la norma).
/// </summary>
public sealed record EncabezadoDeTabla(int Altura, IReadOnlyList<CeldaDeEncabezado> Celdas, IReadOnlyDictionary<int, IReadOnlyList<CampoApp>> Controles,
    IReadOnlyDictionary<int, string> UnidadDeLista, IReadOnlyDictionary<int, string> Ayudas, int Fila1, int Fila2);

/// <summary>Una serie de una grafica con sus valores de ahora (X e Y en pares; en lineas y barras, X es el numero de categoria).</summary>
public sealed record SerieApp(string Nombre, string Color, double AnchoPt, bool Marcadores, IReadOnlyList<double> X, IReadOnlyList<double> Y,
    IReadOnlyList<string>? Categorias)
{
    /// <summary>Lleva linea; false en las de solo puntos (las demandas de los libros nuevos).</summary>
    public bool Linea { get; init; } = true;

    /// <summary>
    /// Donde empieza cada tramo de la linea despues del primero (indices de X e Y): los puntos que no
    /// son numero (#N/A, vacios) no se dibujan y cortan la linea ahi. Vacia si la serie va seguida.
    /// </summary>
    public IReadOnlyList<int> Cortes { get; init; } = Array.Empty<int>();

    /// <summary>El relleno del marcador, «RRGGBB» (el de la serie si el libro no da otro).</summary>
    public string? ColorMarcador { get; init; }

    /// <summary>El borde del marcador, «RRGGBB», o null sin borde.</summary>
    public string? BordeMarcador { get; init; }

    /// <summary>El tamaño del marcador, puntos (c:marker/c:size).</summary>
    public double TamanoMarcador { get; init; } = 5;

    /// <summary>La figura del marcador: circle, square, diamond, triangle...</summary>
    public string Simbolo { get; init; } = "circle";

    /// <summary>El color de la serie en el tema oscuro de la app (CadLink_Colores del libro), o null si es el mismo.</summary>
    public string? ColorOscuro { get; init; }

    /// <summary>El del marcador en el tema oscuro, o null si es el mismo.</summary>
    public string? ColorMarcadorOscuro { get; init; }
}

/// <summary>
/// Una grafica de la hoja, dibujada por CadLink con los valores que calcula al momento (como la
/// dibuja Excel, pero en vivo: cambia al escribir un dato). «Indice»: su lugar en la hoja.
/// </summary>
public sealed record GraficaApp(int Indice, GraficaExcel Definicion, IReadOnlyList<SerieApp> Series);

/// <summary>
/// Un dibujo de la hoja en la app: los dibujos de Excel que se tocan o se enciman (un croquis con
/// sus cotas y sus textos, una ecuacion, una imagen), dibujados por CadLink en SVG
/// (DibujosDeHoja). «Textos»: lo que muestra ahora cada texto ligado de la figura, en el orden de
/// Figura.Ligados (cambian con los datos, como las celdas).
/// </summary>
public sealed record DibujoApp(FiguraDeDibujos Figura, IReadOnlyList<string> Textos)
{
    /// <summary>El id de un texto ligado en la pagina y en Valores: uno por texto ligado de la hoja.</summary>
    public static string Id(TextoLigado l) => "dl" + l.Indice.ToString(System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>Un apartado de la app: su titulo y lo que lleva (renglones, notas y tablas, en orden).</summary>
public sealed class BloqueApp
{
    public string? Titulo { get; init; }

    /// <summary>El renglon de la hoja donde empieza (el del titulo, o el primero que lleva).</summary>
    public int Fila { get; init; }

    /// <summary>0, o 1 en el panel derecho de las hojas con dos columnas de calculo.</summary>
    public int Panel { get; init; }

    /// <summary>En orden: RenglonApp, TablaApp, GraficaApp, DibujoApp, FiguraInteraccionApp, ModosApp, RefuerzoMuroApp, SismoApp, GraficaDelSismoApp, DesplazamientosApp, CapasApp, LosasApp o string (una nota).</summary>
    public List<object> Partes { get; } = new();

    /// <summary>Los botones de macro que estan en este apartado de la hoja (los corre Excel, como siempre).</summary>
    public List<BotonMacro> Botones { get; } = new();
}

public sealed record AppDeHoja(string Libro, string Hoja, IReadOnlyList<BloqueApp> Bloques)
{
    /// <summary>
    /// «¿De donde sale?»: la formula en palabras de cada resultado, lo que mueve cada dato y la D/C de
    /// cada revision (ExplicacionDeHoja). No entra en la firma: la pagina la recibe entera y sus
    /// valores van con los de las celdas.
    /// </summary>
    public ExplicacionDeHoja Explicacion { get; init; } = ExplicacionDeHoja.Vacia;

    /// <summary>
    /// Lo que tardo cada paso de Armar, en milisegundos y en orden («recalcular», «celdas», «renglones y
    /// tablas», «graficas», «dibujos», «diagrama 3D», «refuerzo», «explicacion»...): para saber que pesa
    /// en un libro (tools/prueba-memorias, modo «tiempos»). No entra en la firma.
    /// </summary>
    public IReadOnlyList<(string Paso, double Milisegundos)> Tiempos { get; init; } = Array.Empty<(string, double)>();

    public IEnumerable<CampoApp> Celdas => Bloques.SelectMany(b => b.Partes).SelectMany(p => p switch
    {
        RenglonApp r => r.Valores,
        TablaApp t => t.Controles.Concat(t.Filas.SelectMany(f => f).OfType<CampoApp>()).Concat(t.Veredicto is { } v ? new[] { v } : Enumerable.Empty<CampoApp>()),
        _ => Enumerable.Empty<CampoApp>(),
    });

    public IEnumerable<BotonMacro> Botones => Bloques.SelectMany(b => b.Botones);

    public IEnumerable<GraficaApp> Graficas => Bloques.SelectMany(b => b.Partes).OfType<GraficaApp>();

    /// <summary>El diagrama de interaccion 3D de la hoja (su bloque CadLink_3D), o null si no lo trae.</summary>
    public FiguraInteraccionApp? Figura => Bloques.SelectMany(b => b.Partes).OfType<FiguraInteraccionApp>().FirstOrDefault();

    /// <summary>Los dibujos de la hoja que salen en la app (croquis, ecuaciones, imagenes), en el orden de la pagina.</summary>
    public IEnumerable<DibujoApp> Dibujos => Bloques.SelectMany(b => b.Partes).OfType<DibujoApp>();

    /// <summary>Los modos de vibrar animados de la hoja (el libro de modos: ModosDeHoja), o null si no los trae.</summary>
    public ModosApp? Modos => Bloques.SelectMany(b => b.Partes).OfType<ModosApp>().FirstOrDefault();

    /// <summary>El dibujo del refuerzo del muro (Rev. Muros y MUROS DE CONCRETO ARMADO: RefuerzoDeHoja), o null si no lo trae.</summary>
    public RefuerzoMuroApp? Refuerzo => Bloques.SelectMany(b => b.Partes).OfType<RefuerzoMuroApp>().FirstOrDefault();

    /// <summary>Los dibujos de las capas de cada sistema (el libro de cargas de las NTC 2023: CargasNtc2023, ronda 27), en el orden de la pagina.</summary>
    public IEnumerable<CapasApp> Capas => Bloques.SelectMany(b => b.Partes).OfType<CapasApp>();

    /// <summary>Las tablas de DESPLAZAMIENTOS HORIZONTALES con su modelo 3D (DesplazamientosEnLaVista), o null si la hoja no es esa.</summary>
    public DesplazamientosApp? Desplazamientos => Bloques.SelectMany(b => b.Partes).OfType<DesplazamientosApp>().FirstOrDefault();

    /// <summary>Ronda 27: los tableros leidos de ETABS o SAP2000 y su diseño por lotes (LosasEnLaVista), o null si la hoja no es la de losas.</summary>
    public LosasApp? Losas => Bloques.SelectMany(b => b.Partes).OfType<LosasApp>().FirstOrDefault();

    /// <summary>El recuadro del analisis sismico (las hojas de espectro del MDOC: SismoDeHoja), o null si no lo trae.</summary>
    public SismoApp? Sismo => Bloques.SelectMany(b => b.Partes).OfType<SismoApp>().FirstOrDefault();

    public int Datos => Celdas.Count(c => c.EsDato);

    public int Resultados => Celdas.Count(c => !c.EsDato);

    /// <summary>
    /// Cambia si cambia lo que se ve (no los valores): con la misma firma solo se actualizan los
    /// valores. El diagrama 3D solo dice que esta (lo demas suyo va con los valores, como las
    /// graficas): en una hoja sin el bloque la firma es la de siempre. Los dibujos, por su huella (la
    /// del dibujo de la hoja, que cambia si cambian sus formas, el tema o la rejilla): sus textos
    /// ligados van con los valores. En una hoja sin dibujos la firma tambien es la de siempre. Los
    /// modos de vibrar, por la huella de sus datos (el modelo y sus desplazamientos solo van con la
    /// pagina: al extraer otra vez, la pagina se rehace); el modo, el factor y la velocidad de la hoja
    /// van con los valores. Las hojas sin modos tienen la firma de siempre.
    /// </summary>
    public string Firma => Libro + "|" + Hoja + "|" + string.Join(",", Celdas.Select(c => $"{c.Fila}.{c.Columna}{(c.EsDato ? "d" : "r")}"))
                           + "|" + string.Join(",", Botones.Select(b => b.Macro))
                           + "|" + string.Join(",", Graficas.Select(g => g.Indice + ":" + g.Series.Count))
                           + (Figura is { } f ? "|3d:" + f.Fila.ToString(System.Globalization.CultureInfo.InvariantCulture) : string.Empty)
                           + (Dibujos.Any() ? "|dib:" + string.Join(",", Dibujos.Select(d => d.Figura.Huella)) : string.Empty)
                           + (Modos is { } m ? "|modos:" + m.Huella + (m.Secciones is { } sec ? "|sec:" + sec.Huella : string.Empty) : string.Empty)
                           + (Refuerzo is { } rf ? "|ref:" + rf.Firma : string.Empty)
                           + (Sismo is not null ? "|sismo" : string.Empty)
                           // Lo leido de ETABS o SAP2000 para DESPLAZAMIENTOS HORIZONTALES va con la pagina: al leer otra vez, se rehace.
                           + (Desplazamientos is { } dz ? "|despl:" + dz.Huella : string.Empty)
                           // Las capas de los sistemas del libro de cargas (ronda 27): si cambia una capa, la pagina se rehace con su dibujo.
                           + (Capas.Any() ? "|capas:" + string.Join(",", Capas.Select(c => c.Huella)) : string.Empty)
                           // Ronda 27: los tableros leidos de ETABS y lo que se cambio en su apartado van con la pagina (se rehace).
                           + (Losas is { } ls ? "|losas:" + ls.Huella : string.Empty)
                           // Forzar o volver a automatico cambia lo que explica la pagina («¿de dónde sale?» y lo que mueve cada dato).
                           + (Celdas.Any(c => c.Forzada) ? "|fz:" + string.Join(",", Celdas.Where(c => c.Forzada).Select(c => $"{c.Fila}.{c.Columna}")) : string.Empty);

    private static readonly Regex NoCumple = new(@"\bNO\s+CUMPLE\b|^NO\s+PASA|\bINSUFICIENTE\b|^NO\s+APLICA\b(?!.)|\bFALLA\b|^\s*=>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex Cumple = new(@"\bCUMPLE\b|\bOK\b|\bSI\s+PASA\b|^PASA\b|\bSUFICIENTE\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>«CUMPLE», «72.0% No cumple», «<=OK», «=>Replantear aceros»...: verde, rojo o nada.</summary>
    public static string EstadoDe(string texto) =>
        NoCumple.IsMatch(texto) ? "no-cumple" : Cumple.IsMatch(texto) ? "cumple" : string.Empty;

    public const int MaximoFilasDeTabla = 300;

    /// <summary>
    /// Arma la app de una hoja con los valores que tiene ahora el calculo. «botones»: los de
    /// macro de la hoja (BotonesMacro.Leer). «vivos»: los valores de Excel cuando el libro
    /// esta abierto en el Excel del usuario (ahi calcula Excel); si no, los calcula CadLink.
    /// </summary>
    public static AppDeHoja Armar(LibroCalculo calc, LibroConFormato formato, string hoja, string libro,
        IReadOnlyList<BotonMacro>? botones = null, IReadOnlyDictionary<(int Fila, int Columna), object?>? vivos = null)
    {
        var hf = formato.Hoja(hoja);

        if (hf is null)
        {
            return new AppDeHoja(libro, hoja, Array.Empty<BloqueApp>());
        }

        // Lo que tarda cada paso (AppDeHoja.Tiempos).
        var reloj = Stopwatch.StartNew();
        var tiempos = new List<(string Paso, double Milisegundos)>();
        var ultimaMarca = 0.0;

        void Marca(string paso)
        {
            var ahora = reloj.Elapsed.TotalMilliseconds;
            tiempos.Add((paso, ahora - ultimaMarca));
            ultimaMarca = ahora;
        }

        var area = TablaDeHoja.RangoDeVista(formato, hf) ?? new RangoCeldas(1, 1, 1, 1);
        IReadOnlyDictionary<(int Fila, int Columna), object?> valores = vivos ?? calc.Valores(hf.Nombre, area);
        Marca("recalcular");
        var columnas = Enumerable.Range(area.Columna1, area.Columnas)
            .Where(c => !hf.ColumnasOcultas.Contains(c) && hf.AnchoColumna(c) > 0.01).ToList();
        var filas = Enumerable.Range(area.Fila1, area.Filas)
            .Where(f => !hf.FilasOcultas.Contains(f) && hf.AltoFila(f) >= 0.5).ToList();

        string TextoDe(int f, int c, object? v) =>
            Limpio(TablaDeHoja.Texto(v, formato.Estilos.Estilo(hf.EstiloEn(f, c)), formato.Fecha1904).Texto);

        string? Relleno(int f, int c) => formato.Estilos.Estilo(hf.EstiloEn(f, c)).Relleno;

        // El color de los datos de la hoja («celdas verdes = datos», dice la losa): el relleno
        // de casi todas las celdas que usan las formulas. Un numero con ese relleno tambien es
        // dato aunque ninguna formula lo use todavia (la carga viva media de la losa), como lo ve
        // quien llena la hoja en Excel.
        // Con ese color, una formula del libro tambien es dato: se escribe a mano encima (CeldasForzables).
        var (colorDeDatos, colorParaForzar) = CeldasForzables.Colores(calc, formato, hf, filas, columnas);

        // Un texto con el color de los datos junto a su nombre («Proyecto =», «Identificación =» de la
        // losa nervada y de la viga HSS) también es dato: lo escribe quien llena la hoja aunque ninguna
        // fórmula lo use. Sin un nombre con «=» a su izquierda, un texto con ese color es una leyenda
        // («Dato de entrada»), no un dato.
        bool TextoConNombre(int f, int c)
        {
            for (var k = c - 1; k >= area.Columna1; k--)
            {
                if (valores.TryGetValue((f, k), out var x) && x is string s && s.Trim().Length > 0)
                {
                    return Regex.IsMatch(s, @"=\s*$");
                }
            }

            return false;
        }

        // Lo que es cada celda para la app: un CampoApp (dato o resultado), un texto o nada.
        object? Celda(int f, int c)
        {
            valores.TryGetValue((f, c), out var v);
            var clase = calc.Clase(hf.Nombre, f, c);
            IReadOnlyList<string>? opciones = null;
            var dato = false;

            // Una formula que el libro presenta como dato (la cantidad de bastones de TRABE): se ve como dato con
            // su valor calculado y la marca «automático»; al escribir, el valor reemplaza la formula (forzada).
            string? delLibro = null;

            if (RespuestaEnRocaDeHoja.OrigenDe(calc, hf.Nombre, f, c) is not null)
            {
                // FSit y FRes de ESPECTRO (ER), siempre como PRODISIS (ronda 18): los pone CadLink, no se escriben; se ven como
                // resultado con el formato de la hoja («2.79», no la caja con 2.78827… y «↺ automático»).
                var puesto = v is null ? string.Empty : TextoDe(f, c, v);
                return puesto.Length == 0 ? null : new CampoApp(f, c, false, puesto, v is double pd ? ConvExcel.NumeroATexto(pd) : puesto, string.Empty, null,
                    Origen: RespuestaEnRocaDeHoja.Origen);
            }

            if (CeldasForzables.Es(calc, formato, hf, colorParaForzar, f, c))
            {
                calc.PermitirForzar(hf.Nombre, f, c);
                delLibro = calc.FormulaDelLibro(hf.Nombre, f, c);
            }
            else if (calc.Forzada(hf.Nombre, f, c) is { } puesta)
            {
                // Una formula del libro con un valor encima que no es de las que el usuario fuerza (y no es FSit ni FRes de ER, que
                // van arriba como resultado): se ve forzada, con lo que daria la formula y ↺ para volver a ella.
                delLibro = puesta;
            }

            if (delLibro is not null)
            {
                opciones = calc.Opciones(hf.Nombre, f, c);
                dato = true;
            }
            else if (clase is ClaseDeCelda.Valor or ClaseDeCelda.Escrita)
            {
                opciones = calc.Opciones(hf.Nombre, f, c);
                dato = opciones is not null || clase == ClaseDeCelda.Escrita || calc.EsDato(hf.Nombre, f, c)
                       || (v is double && colorDeDatos is not null && string.Equals(Relleno(f, c), colorDeDatos, StringComparison.OrdinalIgnoreCase))
                       || (v is string && clase == ClaseDeCelda.Valor && colorDeDatos is not null
                           && string.Equals(Relleno(f, c), colorDeDatos, StringComparison.OrdinalIgnoreCase) && TextoConNombre(f, c));
            }

            var texto = v is null ? string.Empty : TextoDe(f, c, v);

            // Una formula de puro numero («=0.9», el FR de la losa) es un valor fijo: se muestra
            // como resultado. Una de puro texto («="t·m"») es texto.
            var resultado = delLibro is null && (clase == ClaseDeCelda.Resultado || (clase == ClaseDeCelda.Constante && v is double or bool));

            if (!resultado && !dato)
            {
                return texto.Length > 0 ? texto : null;
            }

            // Un resultado vacio («» de un renglon sin datos) no se muestra; un dato vacio si (se escribe).
            if (!dato && texto.Length == 0)
            {
                return null;
            }

            var crudo = calc.FormulaEscrita(hf.Nombre, f, c) ?? v switch
            {
                double d => ConvExcel.NumeroATexto(d),
                null => string.Empty,
                _ => ConvExcel.Texto(v),
            };

            if (delLibro is null)
            {
                return new CampoApp(f, c, dato, texto, crudo, dato ? string.Empty : EstadoDe(texto), opciones);
            }

            var forzada = calc.Forzada(hf.Nombre, f, c) is not null;
            var daria = forzada && vivos is null && calc.ValorDeLaFormulaDelLibro(hf.Nombre, f, c) is { } x ? TextoDe(f, c, x) : null;
            return new CampoApp(f, c, true, texto, crudo, string.Empty, opciones, delLibro, forzada, daria,
                forzada ? RespuestaEnRocaDeHoja.OrigenDe(calc, hf.Nombre, f, c) : null);
        }

        // Las hojas de espectro del MDOC (el recuadro del analisis sismico): sus datos se acomodan en apartados
        // (FormularioDeEspectro), tambien los que estan fuera del area de impresion (la a0r de PRODISIS y las crujias,
        // en U8:V10; el ρ maximo, en AK12): se piden aparte (con el libro abierto en Excel, lo de Excel donde lo hay).
        var sismo = SismoDeHoja.Leer(calc, formato, hf, vivos);

        if (sismo is not null)
        {
            var ampliados = new Dictionary<(int Fila, int Columna), object?>(valores);

            foreach (var (k, v) in calc.Valores(hf.Nombre, new RangoCeldas(1, 1, Math.Max(1, sismo.Curva.PrimeraFila - 2), FormularioDeEspectro.UltimaColumna)))
            {
                ampliados.TryAdd(k, v);
            }

            valores = ampliados;
        }

        var contenido = new Dictionary<int, SortedDictionary<int, object>>();

        // Las celdas tapadas por una celda combinada (todas menos la de arriba a la izquierda) no se ven en Excel y
        // tampoco en la app: una macro que escribe en todo el rango combinado (IRREGULARIDADES pone «CAPITULO 3.3.2
        // MDOC CFE 2015» en B2:G2) dejaria el mismo texto repetido, y una lista copiada a todo C3:F3 saldria cuatro veces.
        var tapadas = new HashSet<(int Fila, int Columna)>();

        foreach (var r in hf.Combinadas)
        {
            for (var f = Math.Max(r.Fila1, area.Fila1); f <= Math.Min(r.Fila2, area.Fila2); f++)
            {
                for (var c = Math.Max(r.Columna1, area.Columna1); c <= Math.Min(r.Columna2, area.Columna2); c++)
                {
                    if (f != r.Fila1 || c != r.Columna1)
                    {
                        tapadas.Add((f, c));
                    }
                }
            }
        }

        foreach (var f in filas)
        {
            SortedDictionary<int, object>? fila = null;

            foreach (var c in columnas)
            {
                if (!tapadas.Contains((f, c)) && Celda(f, c) is { } x)
                {
                    (fila ??= new SortedDictionary<int, object>())[c] = x;
                }
            }

            if (fila is not null)
            {
                contenido[f] = fila;
            }
        }

        Marca("celdas");
        var combinadas = new Dictionary<(int Fila, int Columna), RangoCeldas>();

        foreach (var r in hf.Combinadas)
        {
            combinadas.TryAdd((r.Fila1, r.Columna1), r);
        }

        var lector = new Lector(hf, formato, contenido, combinadas, filas.Count > 0 ? filas[0] : area.Fila1);

        (int Desde, int Hasta)? hueco = null;

        if (columnas.Count > 0)
        {
            hueco = Hueco(columnas, contenido, combinadas);

            foreach (var (f, desde, hasta, panel) in Piezas(filas, columnas, contenido, combinadas, hueco))
            {
                lector.Leer(f, desde, hasta, panel);
            }

            lector.Terminar();
        }

        lector.Bloques.RemoveAll(b => b.Partes.Count == 0 && b.Titulo is null);
        Marca("renglones y tablas");

        // Los modos de vibrar animados reemplazan a la grafica de su ancla: esa ni se lee.
        var modos = ModosDeHoja.Leer(calc, formato, hf, vivos);
        Marca("modos");

        // Igual el recuadro del analisis sismico (leido arriba): la grafica del libro con las series que el dibuja no va.
        Marca("sismo");
        PonerBotones(lector.Bloques, botones, hueco, area.Fila1);
        PonerGraficas(lector.Bloques, GraficasEnVivo(calc, formato, hf, vivos, modos is null && sismo is null ? null
            : g => (modos is not null && ModosDeHoja.Reemplaza(modos, g)) || (sismo is not null && SismoDeHoja.Reemplaza(sismo, g))), hueco, area.Fila1);
        Marca("graficas");
        PonerDibujos(lector.Bloques, DibujosEnVivo(calc, formato, hf, libro, valores, vivos), hueco, area.Fila1);
        Marca("dibujos");
        PonerFigura(lector.Bloques, FiguraDeHoja.Leer(calc, formato, hf, vivos), hueco, area.Fila1);
        Marca("diagrama 3D");
        RefuerzoDeHoja.Poner(lector.Bloques, RefuerzoDeHoja.Leer(calc, formato, hf, vivos), hueco, area.Fila1);
        Marca("refuerzo");
        PonerModos(lector.Bloques, modos, hueco, area.Fila1);
        PonerSismo(lector.Bloques, sismo, hueco, area.Fila1);

        if (sismo is not null)
        {
            FormularioDeEspectro.Poner(lector.Bloques, calc, hf, sismo, valores, Celda,
                (f, c) => !hf.ColumnasOcultas.Contains(c) && hf.AnchoColumna(c) > 0.01 && !hf.FilasOcultas.Contains(f) && hf.AltoFila(f) >= 0.5, combinadas);
        }

        PonerEnSuApartado(lector.Bloques, libro, hf.Nombre);

        // El libro de cargas de las NTC 2023 (ronda 27): el dibujo de las capas de cada sistema en su tarjeta.
        CargasNtc2023.Poner(lector.Bloques, CargasNtc2023.DeLaHoja(calc, hf.Nombre));
        Marca("capas");

        // DESPLAZAMIENTOS HORIZONTALES del libro de sismo: cada tabla con su modelo 3D a un lado (DesplazamientosEnLaVista, ronda 22).
        DesplazamientosEnLaVista.Poner(lector.Bloques, DesplazamientosEnLaVista.Leer(calc, hf.Nombre, lector.Bloques));
        // La losa en dos direcciones y la nervada: los tableros leidos de ETABS o SAP2000 y su diseño por lotes, arriba (ronda 27).
        LosasEnLaVista.Poner(lector.Bloques, LosasEnLaVista.Leer(calc, hf.Nombre));
        var explicacion = ExplicacionDeHoja.Leer(calc, formato, hf, lector.Bloques, vivos is not null);
        Marca("explicacion");
        return new AppDeHoja(libro, hf.Nombre, lector.Bloques) { Explicacion = explicacion, Tiempos = tiempos };
    }

    // ---------------------------------------------------------------- los modos de vibrar animados

    /// <summary>
    /// Los modos van en el apartado donde cae su ancla (GRAF_ANCLA), en lugar de la grafica que ahi
    /// dibujan las macros de Excel (ModosDeHoja.Reemplaza: la que abarca el ancla, o la que se llama
    /// GRAF_MODO; GraficasEnVivo ya no la lee): esa grafica es la deformada quieta del ultimo dibujo de
    /// Excel, y la animacion la reemplaza en la app (en Excel y en la memoria sigue). Va al principio
    /// del apartado, justo debajo de sus botones: en la hoja el dibujo esta abajo de los botones que lo
    /// mueven (Dibujar, Animar, Girar...) y en la app los botones de un apartado van arriba de la
    /// tarjeta; asi se ve sin bajar los renglones de la tabla de modos.
    /// </summary>
    private static void PonerModos(List<BloqueApp> bloques, ModosApp? modos, (int Desde, int Hasta)? hueco, int primeraFila)
    {
        if (modos is null)
        {
            return;
        }

        if (bloques.Count == 0)
        {
            bloques.Add(new BloqueApp { Fila = primeraFila });
        }

        var panel = hueco is { } h && modos.Columna > (h.Desde + h.Hasta) / 2 ? 1 : 0;
        var destino = bloques.LastOrDefault(x => x.Panel == panel && x.Fila <= modos.Fila)
                      ?? bloques.LastOrDefault(x => x.Fila <= modos.Fila)
                      ?? bloques[0];
        destino.Partes.Insert(0, modos);
    }

    /// <summary>
    /// El recuadro del analisis sismico va al principio del apartado de la zona sismica (C5): arriba de los
    /// datos que mueven el espectro, para ver el mapa, la ficha y la curva mientras se cambian.
    /// </summary>
    private static void PonerSismo(List<BloqueApp> bloques, SismoApp? sismo, (int Desde, int Hasta)? hueco, int primeraFila)
    {
        if (sismo is null)
        {
            return;
        }

        if (bloques.Count == 0)
        {
            bloques.Add(new BloqueApp { Fila = primeraFila });
        }

        var panel = hueco is { } h && sismo.Columna > (h.Desde + h.Hasta) / 2 ? 1 : 0;
        var destino = bloques.LastOrDefault(x => x.Panel == panel && x.Fila <= sismo.Fila)
                      ?? bloques.LastOrDefault(x => x.Fila <= sismo.Fila)
                      ?? bloques[0];
        destino.Partes.Insert(0, sismo);
    }

    /// <summary>
    /// Las imagenes que ImagenesDeLaApp manda a otro apartado (la captura de PRODISIS, junto a los datos del sitio
    /// que salen de ella): al principio de ese apartado, donde van a un lado de sus renglones (InteractivaHtml.AlLado).
    /// Si el apartado de donde sale se queda vacio (el del titulo de la hoja, sin nada mas), no queda una tarjeta vacia.
    /// Tampoco si se queda vacio porque sus imagenes no salen (ER desde la ronda 15: su titulo solo tenia la captura de
    /// PRODISIS, que ya no sale); solo en las hojas de la lista de ImagenesDeLaApp, las demas no cambian.
    /// </summary>
    private static void PonerEnSuApartado(List<BloqueApp> bloques, string libro, string hoja)
    {
        if (ImagenesDeLaApp.DeLaHoja(libro, hoja).Any())
        {
            bloques.RemoveAll(b => b.Partes.Count == 0 && b.Botones.Count == 0);
        }

        foreach (var origen in bloques.ToList())
        {
            foreach (var d in origen.Partes.OfType<DibujoApp>().ToList())
            {
                var titulo = d.Figura.Dibujos.Select(x => ImagenesDeLaApp.De(libro, hoja, x.Nombre)?.Apartado).FirstOrDefault(a => a is not null);

                if (titulo is null || bloques.FirstOrDefault(b => b.Titulo == titulo) is not { } destino || ReferenceEquals(destino, origen))
                {
                    continue;
                }

                origen.Partes.Remove(d);
                destino.Partes.Insert(0, d);

                if (origen.Partes.Count == 0 && origen.Botones.Count == 0)
                {
                    bloques.Remove(origen);
                }
            }
        }
    }

    // ---------------------------------------------------------------- los dibujos de la hoja

    /// <summary>
    /// Los dibujos de la hoja para la app, con lo que muestra ahora cada texto ligado. El SVG sale
    /// de lo guardado (DibujosDeHoja.Leer lo dibuja una vez por hoja); aqui solo se ponen los textos
    /// ligados: el de la celda con su formato de numero, con los valores que calcula CadLink (o los
    /// de Excel, «vivos», si el libro esta abierto en el Excel del usuario).
    /// </summary>
    /// <remarks>
    /// No salen las figuras que solo traen marcos y lineas sueltas (una o dos formas sin texto, sin
    /// imagen y sin relleno de color, como un rectangulo que enmarca unas celdas o una flecha que las
    /// señala): en la app las celdas no estan donde las dibujo la hoja, y el marco o la flecha
    /// quedarian solos en una tarjeta. Los croquis (grupos con sus formas), los cuadros de texto, las
    /// ecuaciones y las imagenes si salen, salvo las imagenes de tablas y textos de la norma de la lista de
    /// ImagenesDeLaApp (el libro de sismo). En la vista como hoja va todo, cada cosa en su lugar.
    /// </remarks>
    private static List<DibujoApp> DibujosEnVivo(LibroCalculo calc, LibroConFormato formato, HojaConFormato hf, string libro,
        IReadOnlyDictionary<(int Fila, int Columna), object?> valores, IReadOnlyDictionary<(int Fila, int Columna), object?>? vivos)
    {
        var res = new List<DibujoApp>();
        var dibujos = DibujosDeHoja.Leer(formato, hf.Nombre);

        // Las imagenes de tablas y textos de la norma de la lista (ImagenesDeLaApp) no salen: lo demas se junta sin ellas.
        var figuras = DibujosDeHoja.FigurasSin(formato, dibujos, d => ImagenesDeLaApp.NoSale(libro, hf.Nombre, d.Nombre)).Where(f => !f.SoloMarcas).ToList();

        if (figuras.Count == 0)
        {
            return res;
        }

        // Las celdas de los textos ligados que no estan entre lo que ya se calculo para la app (fuera
        // del area, u otra hoja): se piden de una vez por hoja, en el rango que las abarca.
        var otras = new Dictionary<string, Dictionary<(int Fila, int Columna), object?>>(StringComparer.Ordinal);

        foreach (var g in figuras.SelectMany(f => f.Ligados).GroupBy(l => l.Hoja))
        {
            var faltan = g.Where(l => g.Key != hf.Nombre || !valores.ContainsKey((l.Fila, l.Columna))).ToList();

            if (faltan.Count > 0 && calc.Hoja(g.Key) is not null)
            {
                otras[g.Key] = calc.Valores(g.Key, new RangoCeldas(faltan.Min(l => l.Fila), faltan.Min(l => l.Columna),
                    faltan.Max(l => l.Fila), faltan.Max(l => l.Columna)));
            }
        }

        string Texto(TextoLigado l)
        {
            object? v = null;
            var hay = (l.Hoja == hf.Nombre && vivos is not null && vivos.TryGetValue((l.Fila, l.Columna), out v))
                      || (l.Hoja == hf.Nombre && valores.TryGetValue((l.Fila, l.Columna), out v))
                      || (otras.TryGetValue(l.Hoja, out var o) && o.TryGetValue((l.Fila, l.Columna), out v));

            if (!hay && calc.Hoja(l.Hoja) is null)
            {
                // Una hoja que el calculo no conoce: lo que guardo Excel en el dibujo.
                return l.Guardado;
            }

            var hoja = formato.Hoja(l.Hoja);
            var estilo = formato.Estilos.Estilo(hoja?.EstiloEn(l.Fila, l.Columna) ?? 0);
            return TablaDeHoja.Texto(v, estilo, formato.Fecha1904).Texto;
        }

        foreach (var f in figuras)
        {
            res.Add(new DibujoApp(f, f.Ligados.Select(Texto).ToList()));
        }

        return res;
    }

    /// <summary>
    /// Cada dibujo va en el apartado donde esta en la hoja, como las graficas: el ultimo que empieza
    /// en su primer renglon o antes, en su panel; dentro de el, antes de la tabla junto a la que esta
    /// o en su lugar por renglon.
    /// </summary>
    private static void PonerDibujos(List<BloqueApp> bloques, List<DibujoApp> dibujos, (int Desde, int Hasta)? hueco, int primeraFila)
    {
        if (dibujos.Count == 0)
        {
            return;
        }

        if (bloques.Count == 0)
        {
            bloques.Add(new BloqueApp { Fila = primeraFila });
        }

        static int Desde(object p) => p switch
        {
            RenglonApp r => r.Fila,
            TablaApp t => t.Fila1,
            GraficaApp g => g.Definicion.Celdas.Fila1,
            DibujoApp d => d.Figura.Celdas.Fila1,
            _ => 0,
        };

        foreach (var d in dibujos.OrderBy(d => d.Figura.Celdas.Fila1).ThenBy(d => d.Figura.Celdas.Columna1))
        {
            var (f1, f2) = (d.Figura.Celdas.Fila1, d.Figura.Celdas.Fila2);
            var panel = hueco is { } h && d.Figura.Celdas.Columna1 > (h.Desde + h.Hasta) / 2 ? 1 : 0;
            var destino = bloques.LastOrDefault(x => x.Panel == panel && x.Fila <= f1)
                          ?? bloques.LastOrDefault(x => x.Fila <= f1)
                          ?? bloques[0];
            var i = destino.Partes.FindIndex(p => p is TablaApp t && t.Fila1 <= f2 && t.Fila2 >= f1);

            if (i < 0)
            {
                i = destino.Partes.FindIndex(p => p is not string && Desde(p) > f1);
            }

            destino.Partes.Insert(i < 0 ? destino.Partes.Count : i, d);
        }
    }

    // ---------------------------------------------------------------- el diagrama de interaccion 3D

    /// <summary>
    /// El diagrama va en el apartado donde la hoja pone su ancla (CadLink_3D), como una grafica: el
    /// ultimo que empieza en su renglon o antes, en su panel, y dentro de el antes de lo que sigue
    /// abajo del ancla.
    /// </summary>
    private static void PonerFigura(List<BloqueApp> bloques, FiguraInteraccionApp? figura, (int Desde, int Hasta)? hueco, int primeraFila)
    {
        if (figura is null)
        {
            return;
        }

        if (bloques.Count == 0)
        {
            bloques.Add(new BloqueApp { Fila = primeraFila });
        }

        var panel = hueco is { } h && figura.Columna > (h.Desde + h.Hasta) / 2 ? 1 : 0;
        var destino = bloques.LastOrDefault(x => x.Panel == panel && x.Fila <= figura.Fila)
                      ?? bloques.LastOrDefault(x => x.Fila <= figura.Fila)
                      ?? bloques[0];
        var i = destino.Partes.FindIndex(p => p switch
        {
            RenglonApp r => r.Fila > figura.Fila,
            TablaApp t => t.Fila1 > figura.Fila,
            GraficaApp g => g.Definicion.Celdas.Fila1 > figura.Fila,
            _ => false,
        });
        destino.Partes.Insert(i < 0 ? destino.Partes.Count : i, figura);
    }

    // ---------------------------------------------------------------- graficas en vivo

    /// <summary>
    /// Las graficas de la hoja con los valores de ahora de cada serie, leidos de las celdas de
    /// donde salen (los calcula CadLink; con el libro abierto en Excel, los de Excel para esta
    /// hoja). Asi la grafica cambia al momento al escribir un dato, como en Excel. Una serie sin
    /// ningun par de numeros no se dibuja; los puntos que no son numero (#N/A, vacios) no se
    /// dibujan y cortan la linea, como pide dispBlanksAs="gap" en los libros nuevos (las demandas
    /// que no van en una serie de puntos se dejan fuera con NA()).
    /// </summary>
    private static List<GraficaApp> GraficasEnVivo(LibroCalculo calc, LibroConFormato formato, HojaConFormato hf,
        IReadOnlyDictionary<(int Fila, int Columna), object?>? vivos, Func<GraficaExcel, bool>? omitir = null)
    {
        var res = new List<GraficaApp>();

        if (hf.Graficas.Count == 0)
        {
            return res;
        }

        var leidos = new Dictionary<(string Hoja, RangoCeldas Rango), Dictionary<(int Fila, int Columna), object?>>();
        var oscuros = ColoresOscuros(calc, formato);

        // Los valores de un rango de una serie, en orden (una columna o un renglon).
        List<object?> Celdas(string? formula)
        {
            if (GraficasDeHoja.Referencia(formula, hf.Nombre) is not { } r)
            {
                return new List<object?>();
            }

            if (!leidos.TryGetValue(r, out var v))
            {
                v = calc.Valores(r.Hoja, r.Rango);
                leidos[r] = v;
            }

            var lista = new List<object?>();
            var enColumna = r.Rango.Columnas == 1 || r.Rango.Filas > 1;
            var n = enColumna ? r.Rango.Filas : r.Rango.Columnas;

            for (var k = 0; k < n; k++)
            {
                var (f, c) = enColumna ? (r.Rango.Fila1 + k, r.Rango.Columna1) : (r.Rango.Fila1, r.Rango.Columna1 + k);
                object? x;

                if (vivos is not null && r.Hoja == hf.Nombre && vivos.TryGetValue((f, c), out var vv))
                {
                    x = vv;
                }
                else
                {
                    v.TryGetValue((f, c), out x);
                }

                lista.Add(x);
            }

            return lista;
        }

        static double? Numero(object? x) => x switch
        {
            double d when !double.IsNaN(d) && !double.IsInfinity(d) => d,
            bool b => b ? 1 : 0,
            _ => null,
        };

        for (var i = 0; i < hf.Graficas.Count; i++)
        {
            var g = hf.Graficas[i];

            // La que otra parte reemplaza (la de los modos de vibrar) ni se lee: su Indice sigue siendo su lugar en la hoja.
            if (omitir is not null && omitir(g))
            {
                continue;
            }

            var series = new List<SerieApp>();

            foreach (var s in g.Series)
            {
                var ys = Celdas(s.RefY);
                var xs = s.RefX is null ? null : Celdas(s.RefX);
                var conCategorias = g.Tipo != "dispersion";
                var x = new List<double>();
                var y = new List<double>();
                var cat = conCategorias ? new List<string>() : null;
                var cortes = new List<int>();
                var hueco = false;

                for (var k = 0; k < ys.Count; k++)
                {
                    if (Numero(ys[k]) is not { } yk)
                    {
                        hueco = true;
                        continue;
                    }

                    if (conCategorias)
                    {
                        x.Add(k + 1);
                        cat!.Add(xs is not null && k < xs.Count && xs[k] is { } c0
                            ? ConvExcel.Texto(c0)
                            : (k + 1).ToString(System.Globalization.CultureInfo.InvariantCulture));
                    }
                    else if (xs is null)
                    {
                        x.Add(k + 1);
                    }
                    else if (k < xs.Count && Numero(xs[k]) is { } xk)
                    {
                        x.Add(xk);
                    }
                    else
                    {
                        hueco = true;
                        continue;
                    }

                    // Un punto despues de uno que no era numero empieza otro tramo (los huecos del
                    // principio y del final no cortan nada).
                    if (hueco && y.Count > 0)
                    {
                        cortes.Add(y.Count);
                    }

                    hueco = false;
                    y.Add(yk);
                }

                if (y.Count == 0)
                {
                    continue;
                }

                // El nombre de la serie, de su celda si sale de una (cambia con los datos).
                var nombre = s.Nombre;

                if (s.RefNombre is not null && Celdas(s.RefNombre).FirstOrDefault(v => v is not null) is { } nv
                    && ConvExcel.Texto(nv) is { Length: > 0 } tn)
                {
                    nombre = tn;
                }

                var marcador = s.ColorMarcador ?? s.Color;
                series.Add(new SerieApp(nombre, s.Color, s.AnchoPt, s.Marcadores, x, y, cat)
                {
                    Linea = s.Linea,
                    Cortes = cortes,
                    ColorMarcador = marcador,
                    BordeMarcador = s.BordeMarcador,
                    TamanoMarcador = s.TamanoMarcador,
                    Simbolo = s.Simbolo,
                    ColorOscuro = oscuros.TryGetValue(s.Color, out var co) && !co.Equals(s.Color, StringComparison.OrdinalIgnoreCase) ? co : null,
                    ColorMarcadorOscuro = oscuros.TryGetValue(marcador, out var cm) && !cm.Equals(marcador, StringComparison.OrdinalIgnoreCase) ? cm : null,
                });
            }

            if (series.Count > 0)
            {
                res.Add(new GraficaApp(i, g, series));
            }
        }

        return res;
    }

    /// <summary>
    /// Los colores de las graficas en el tema oscuro de la app, del libro: el nombre definido
    /// CadLink_Colores de los libros nuevos, dos columnas con el color del tema claro (el que lleva
    /// la serie en el libro: el de Excel y la memoria, papel blanco) y el del oscuro, «RRGGBB»; si el
    /// rango tiene mas columnas, cuentan las dos ultimas. Son los pares de STRUCTURAL DESIGN
    /// (desktop_app/src/index.css), que los libros copian. Un libro sin el nombre se ve igual en los
    /// dos temas.
    /// </summary>
    private static Dictionary<string, string> ColoresOscuros(LibroCalculo calc, LibroConFormato formato)
    {
        var pares = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        if (!formato.Nombres.TryGetValue("CadLink_Colores", out var r) || r.Rango.Columnas < 2 || r.Rango.Filas > 200)
        {
            return pares;
        }

        var v = calc.Valores(r.Hoja, r.Rango);

        static string? Color(object? x) => x switch
        {
            string s when Regex.IsMatch(s.Trim().TrimStart('#'), "^[0-9A-Fa-f]{6}$") => s.Trim().TrimStart('#').ToUpperInvariant(),

            // «334155» escrito como numero.
            double d when d >= 0 && d <= 999999 && d == Math.Floor(d) => d.ToString("000000", System.Globalization.CultureInfo.InvariantCulture),
            _ => null,
        };

        for (var f = r.Rango.Fila1; f <= r.Rango.Fila2; f++)
        {
            if (Color(v.GetValueOrDefault((f, r.Rango.Columna2 - 1))) is { } claro && Color(v.GetValueOrDefault((f, r.Rango.Columna2))) is { } oscuro)
            {
                pares.TryAdd(claro, oscuro);
            }
        }

        return pares;
    }

    /// <summary>
    /// Cada grafica va en el apartado donde esta en la hoja (como los botones) y, dentro de el,
    /// antes de la tabla junto a la que esta (la del espectro: asi se ve sin bajar los 300
    /// renglones de la tabla) o en su lugar por renglon.
    /// </summary>
    private static void PonerGraficas(List<BloqueApp> bloques, List<GraficaApp> graficas, (int Desde, int Hasta)? hueco, int primeraFila)
    {
        if (graficas.Count == 0)
        {
            return;
        }

        if (bloques.Count == 0)
        {
            bloques.Add(new BloqueApp { Fila = primeraFila });
        }

        static int Desde(object p) => p switch
        {
            RenglonApp r => r.Fila,
            TablaApp t => t.Fila1,
            _ => 0,
        };

        foreach (var g in graficas.OrderBy(g => g.Definicion.Celdas.Fila1))
        {
            var (f1, f2) = (g.Definicion.Celdas.Fila1, g.Definicion.Celdas.Fila2);
            var panel = hueco is { } h && g.Definicion.Celdas.Columna1 > (h.Desde + h.Hasta) / 2 ? 1 : 0;
            var destino = bloques.LastOrDefault(x => x.Panel == panel && x.Fila <= f1)
                          ?? bloques.LastOrDefault(x => x.Fila <= f1)
                          ?? bloques[0];
            var i = destino.Partes.FindIndex(p => p is TablaApp t && t.Fila1 <= f2 && t.Fila2 >= f1);

            if (i < 0)
            {
                i = destino.Partes.FindIndex(p => Desde(p) > f1);
            }

            destino.Partes.Insert(i < 0 ? destino.Partes.Count : i, g);
        }
    }

    /// <summary>El texto como se lee: sin saltos de renglon ni espacios de mas.</summary>
    private static string Limpio(string t) => Regex.Replace(t, @"\s+", " ").Trim();

    // ---------------------------------------------------------------- dos paneles lado a lado

    /// <summary>Hasta donde llega una celda: su columna, o la ultima de su celda combinada.</summary>
    private static int HastaColumna(Dictionary<(int Fila, int Columna), RangoCeldas> combinadas, int f, int c) =>
        combinadas.TryGetValue((f, c), out var r) ? r.Columna2 : c;

    /// <summary>
    /// Las columnas vacias que separan dos paneles de calculo, o null si la hoja es de un solo
    /// panel (casi todas). Para que sean dos paneles, cada lado tiene que ser un calculo por si
    /// mismo (renglones con su nombre y su valor) y los dos tienen que ir lado a lado en
    /// varios renglones: asi no se parte una hoja por una columna angosta que solo separa el
    /// valor de su unidad, ni una tabla ancha (sus renglones empiezan con numeros).
    /// </summary>
    private static (int Desde, int Hasta)? Hueco(List<int> columnas, Dictionary<int, SortedDictionary<int, object>> contenido,
        Dictionary<(int Fila, int Columna), RangoCeldas> combinadas)
    {
        if (columnas.Count < 8 || contenido.Count < 8)
        {
            return null;
        }

        // Lo que usa cada columna; los renglones de una sola cosa (un titulo combinado a lo
        // ancho de la hoja) pueden cruzar el hueco.
        var usadas = new HashSet<int>();

        foreach (var (f, fila) in contenido)
        {
            if (fila.Count == 1)
            {
                continue;
            }

            foreach (var c in fila.Keys)
            {
                for (var k = c; k <= HastaColumna(combinadas, f, c); k++)
                {
                    usadas.Add(k);
                }
            }
        }

        if (usadas.Count == 0)
        {
            return null;
        }

        var primera = usadas.Min();
        var ultima = usadas.Max();
        (int Desde, int Hasta)? mejor = null;
        var mejorJuntos = 0;

        for (var i = 0; i < columnas.Count; i++)
        {
            if (columnas[i] <= primera || columnas[i] >= ultima || usadas.Contains(columnas[i]))
            {
                continue;
            }

            // Un hueco: columnas seguidas sin nada.
            var j = i;

            while (j + 1 < columnas.Count && columnas[j + 1] < ultima && !usadas.Contains(columnas[j + 1]))
            {
                j++;
            }

            var (g1, g2) = (columnas[i], columnas[j]);
            i = j;
            var juntos = 0;
            var lados = new int[2, 2];

            foreach (var (f, fila) in contenido)
            {
                if (fila.Count == 1)
                {
                    continue;
                }

                var izq = fila.Where(x => x.Key < g1).ToList();
                var der = fila.Where(x => x.Key > g2).ToList();

                if (izq.Count > 0 && der.Count > 0)
                {
                    juntos++;
                }

                Contar(izq, 0);
                Contar(der, 1);
            }

            void Contar(List<KeyValuePair<int, object>> xs, int lado)
            {
                var k = xs.FindIndex(x => x.Value is CampoApp);

                if (k < 0)
                {
                    return;
                }

                lados[lado, 0]++;

                if (k > 0 && xs[0].Value is string)
                {
                    lados[lado, 1]++;
                }
            }

            var valido = juntos >= 4 && lados[0, 0] >= 4 && lados[1, 0] >= 4
                         && lados[0, 1] * 2 >= lados[0, 0] && lados[1, 1] * 2 >= lados[1, 0];

            if (valido && juntos > mejorJuntos)
            {
                mejor = (g1, g2);
                mejorJuntos = juntos;
            }
        }

        return mejor;
    }

    /// <summary>
    /// El orden en que se leen los renglones: (renglon, columnas desde-hasta, panel). Con dos
    /// paneles, los renglones seguidos que no cruzan el hueco se leen primero a la izquierda y
    /// luego a la derecha; los que lo cruzan (el titulo de la hoja) van completos en su lugar.
    /// Van tambien los renglones vacios: separan las tablas de lo que sigue.
    /// </summary>
    private static List<(int Fila, int Desde, int Hasta, int Panel)> Piezas(List<int> filas, List<int> columnas,
        Dictionary<int, SortedDictionary<int, object>> contenido, Dictionary<(int Fila, int Columna), RangoCeldas> combinadas,
        (int Desde, int Hasta)? hueco)
    {
        var (c1, c2) = (columnas[0], columnas[^1]);
        var res = new List<(int Fila, int Desde, int Hasta, int Panel)>();

        if (hueco is not { } h)
        {
            res.AddRange(filas.Select(f => (f, c1, c2, 0)));
            return res;
        }

        var banda = new List<int>();

        void Vaciar()
        {
            res.AddRange(banda.Select(f => (f, c1, h.Desde - 1, 0)));
            res.AddRange(banda.Select(f => (f, h.Hasta + 1, c2, 1)));
            banda.Clear();
        }

        foreach (var f in filas)
        {
            var cruza = contenido.TryGetValue(f, out var fila)
                        && fila.Keys.Any(c => c <= h.Hasta && HastaColumna(combinadas, f, c) >= h.Desde);

            if (!cruza)
            {
                banda.Add(f);
                continue;
            }

            Vaciar();
            res.Add((f, c1, c2, 0));
        }

        Vaciar();
        return res;
    }

    // ---------------------------------------------------------------- botones de macro

    /// <summary>
    /// Cada boton va en el apartado donde esta en la hoja (el ultimo que empieza en su renglon
    /// o antes, en su panel): «Leer deflexiones de ETABS» queda en las deflexiones.
    /// </summary>
    private static void PonerBotones(List<BloqueApp> bloques, IReadOnlyList<BotonMacro>? botones, (int Desde, int Hasta)? hueco, int primeraFila)
    {
        if (botones is not { Count: > 0 })
        {
            return;
        }

        if (bloques.Count == 0)
        {
            bloques.Add(new BloqueApp { Fila = primeraFila });
        }

        foreach (var b in botones.OrderBy(b => b.Fila1).ThenBy(b => b.Columna1))
        {
            // En su panel; si esta arriba de todo lo del panel (un boton junto al titulo de la
            // hoja), en el apartado de arriba que le toca.
            var panel = hueco is { } h && b.Columna1 > (h.Desde + h.Hasta) / 2 ? 1 : 0;
            var destino = bloques.LastOrDefault(x => x.Panel == panel && x.Fila <= b.Fila1)
                          ?? bloques.LastOrDefault(x => x.Panel == 0 && x.Fila <= b.Fila1)
                          ?? bloques[0];
            destino.Botones.Add(b);
        }
    }

    // ---------------------------------------------------------------- de renglones a apartados

    private enum Previo
    {
        Nada,
        Renglon,
        Tabla,
        Texto,
    }

    /// <summary>Lee los renglones en orden y arma los apartados.</summary>
    private sealed class Lector
    {
        private readonly HojaConFormato _hf;
        private readonly LibroConFormato _formato;
        private readonly Dictionary<int, SortedDictionary<int, object>> _contenido;
        private readonly Dictionary<(int Fila, int Columna), RangoCeldas> _combinadas;

        private BloqueApp _actual;
        private int _panel;

        // Que fue el renglon anterior; si fue vacio, que hubo antes y cuantos vacios van.
        private Previo _previo = Previo.Nada;
        private Previo _antesDelVacio = Previo.Nada;
        private int _vacios;

        // La tabla que se esta juntando, sus columnas y su encabezado.
        private readonly List<(int Fila, SortedDictionary<int, object> Celdas)> _tabla = new();
        private readonly HashSet<int> _columnasTabla = new();
        private List<SortedDictionary<int, string>>? _encabezadoTabla;

        // Si la tabla que se junta siguió con un renglón de texto largo (ver EsDeTabla).
        private bool _conTextoLargo;

        // Los renglones de puros textos que pueden ser el encabezado de la tabla que sigue; si
        // no lo son, quedan como notas en su lugar (bloque e indice donde iban). «Campos»: los datos o
        // resultados de un renglon del encabezado de varios renglones (la lista de la varilla de MC-PB),
        // o null en los de puros textos; si no fue encabezado, queda como el renglon que hubiera sido.
        private readonly List<(BloqueApp Bloque, int Indice, int Fila, SortedDictionary<int, string> Textos, List<CampoApp>? Campos)> _pendientes = new();

        // El encabezado de varios renglones de la tabla que se junta (o null) y si es el de la anterior.
        private EncabezadoDeTabla? _nivelesTabla;
        private bool _nivelesRepetidos;
        private EncabezadoDeTabla? _ultimosNiveles;

        // El ultimo encabezado usado y las columnas de esa tabla: la siguiente tabla con las
        // mismas columnas (EJE Y despues de EJE X) lo repite.
        private List<SortedDictionary<int, string>>? _ultimoEncabezado;
        private HashSet<int>? _ultimasColumnas;

        // La tabla con texto a la izquierda que se esta juntando (ver EmpiezaLateral), o null: hasta que renglon de la
        // hoja llega, su texto y columnas, y los renglones leidos.
        private (int Hasta, int Panel, string Texto, int Columna2, List<(int Fila, SortedDictionary<int, object> Celdas)> Renglones)? _lateral;

        // El ultimo renglon y los textos de su nombre por columna (para una fraccion).
        private RenglonApp? _ultimo;
        private SortedDictionary<int, string>? _ultimoNombre;

        public Lector(HojaConFormato hf, LibroConFormato formato, Dictionary<int, SortedDictionary<int, object>> contenido,
            Dictionary<(int Fila, int Columna), RangoCeldas> combinadas, int primeraFila)
        {
            _hf = hf;
            _formato = formato;
            _contenido = contenido;
            _combinadas = combinadas;
            _actual = new BloqueApp { Fila = primeraFila };
            Bloques.Add(_actual);
        }

        public List<BloqueApp> Bloques { get; } = new();

        private EstiloCelda Estilo(int f, int c) => _formato.Estilos.Estilo(_hf.EstiloEn(f, c));

        public void Leer(int f, int desde, int hasta, int panel)
        {
            // Los renglones de una tabla con texto a la izquierda van a ella hasta su ultimo renglon.
            if (_lateral is { } lat)
            {
                if (f <= lat.Hasta && panel == lat.Panel)
                {
                    if (_contenido.TryGetValue(f, out var deLaTabla))
                    {
                        var suyas = new SortedDictionary<int, object>();

                        foreach (var (c, x) in deLaTabla)
                        {
                            if (c > lat.Columna2 && c >= desde && c <= hasta)
                            {
                                suyas[c] = x;
                            }
                        }

                        lat.Renglones.Add((f, suyas));
                    }

                    if (f >= lat.Hasta)
                    {
                        CerrarLateral();
                    }

                    return;
                }

                CerrarLateral();
            }

            if (panel != _panel)
            {
                // Empieza el otro panel: lo de antes se cierra y se abre un apartado nuevo.
                Terminar();
                _panel = panel;
                _actual = new BloqueApp { Fila = f, Panel = panel };
                Bloques.Add(_actual);
                _ultimoEncabezado = null;
                _ultimasColumnas = null;
                _previo = Previo.Nada;
                _antesDelVacio = Previo.Nada;
                _vacios = 0;
            }

            SortedDictionary<int, object>? celdas = null;

            if (_contenido.TryGetValue(f, out var fila))
            {
                foreach (var (c, x) in fila)
                {
                    if (c >= desde && c <= hasta)
                    {
                        (celdas ??= new SortedDictionary<int, object>())[c] = x;
                    }
                }
            }

            if (celdas is null)
            {
                // Un renglon vacio: lo que sigue ya no se pega a la tabla ni es el denominador.
                if (_previo != Previo.Nada)
                {
                    _antesDelVacio = _previo;
                    _vacios = 0;
                }

                _vacios++;
                _previo = Previo.Nada;
                return;
            }

            if (EmpiezaLateral(f, celdas, desde, hasta) is { } r)
            {
                CerrarTabla();
                NotasPendientes();
                _lateral = (r.Fila2, _panel, (string)celdas.First().Value, r.Columna2, new List<(int Fila, SortedDictionary<int, object> Celdas)>
                {
                    (f, new SortedDictionary<int, object>(celdas.Where(x => x.Key > r.Columna2).ToDictionary(x => x.Key, x => x.Value))),
                });
                return;
            }

            var campos = celdas.Values.OfType<CampoApp>().ToList();
            var textos = new SortedDictionary<int, string>();

            foreach (var (c, x) in celdas)
            {
                if (x is string s)
                {
                    textos[c] = s;
                }
            }

            // Un renglon de encabezados en el que uno es una celda que usan las formulas
            // («Te (s)», que el espectro busca por su nombre): es encabezado, no dato.
            if (textos.Count >= 3 && campos is [{ EsDato: true } unico] && unico.Crudo.Length > 0 && LibroCalculo.NumeroEscrito(unico.Crudo) is null)
            {
                textos[unico.Columna] = unico.Texto;
                campos.Clear();
            }

            // Un renglon con datos dentro de un encabezado de varios renglones (la lista de la varilla del
            // refuerzo distribuido de MC-PB, abajo de los nombres; la malla y sus caras en CS): espera a la
            // tabla, como los renglones de textos del encabezado.
            if (campos.Count > 0 && EsDeEncabezado(f, textos, campos))
            {
                _pendientes.Add((_actual, _actual.Partes.Count, f, textos, campos));
                _previo = Previo.Texto;
                return;
            }

            if (EsDeTabla(celdas, textos, campos))
            {
                if (_tabla.Count == 0)
                {
                    EmpezarTabla(celdas.Keys);
                }

                _tabla.Add((f, celdas));
                _columnasTabla.UnionWith(celdas.Keys);
                _previo = Previo.Tabla;
                return;
            }

            CerrarTabla();

            if (campos.Count == 0)
            {
                Textos(f, textos);
            }
            else
            {
                Renglon(f, textos, campos);
            }
        }

        /// <summary>
        /// Si el renglon va en una tabla: cuatro o mas valores; o pegado a la tabla con algunos de
        /// sus valores (un muro o un castillo al que le faltan datos); o justo abajo de un
        /// renglon de encabezados que tiene titulo para cada una de sus celdas («Story | Bx |
        /// By»). No son de tabla los renglones con un texto largo (una condicion con su revision,
        /// IRREGULARIDADES) ni los de formulario, con varios nombres y sus valores en el mismo
        /// renglon («Tipo de suelo: [I]  QY: 2  Vs: [500]»).
        /// </summary>
        private bool EsDeTabla(SortedDictionary<int, object> celdas, SortedDictionary<int, string> textos, List<CampoApp> campos)
        {
            // Un texto largo no va en tabla, salvo en un renglón que sigue a una tabla con encabezado con
            // sus mismas celdas: la referencia larga de una revisión en el RESUMEN de la losa nervada
            // («6.7.8.1.3 (interpretado como en ACI 318: …)») no corta la tabla en dos. Una tabla que
            // siguió así llega a lo más al máximo de renglones que se ven: lo demás sigue como renglones,
            // a la vista (no se esconde detrás de «… y N renglones más»).
            if (_conTextoLargo && _tabla.Count >= MaximoFilasDeTabla)
            {
                return false;
            }

            var largo = textos.Values.Any(t => t.Length > 80);

            if (largo && _previo == Previo.Tabla && _encabezadoTabla is not null && _tabla.Count > 0 && campos.Count > 0
                && celdas.Keys.SequenceEqual(_tabla[^1].Celdas.Keys))
            {
                _conTextoLargo = true;
                largo = false;
            }

            if (campos.Count == 0 || largo || textos.Values.Count(t => Regex.IsMatch(t, @"[:=]\s*$")) >= 2)
            {
                return false;
            }

            if (campos.Count >= 4)
            {
                return true;
            }

            if (_previo == Previo.Tabla)
            {
                // Sus celdas caen en las columnas de la tabla (alguna suelta a un lado, tambien) y
                // son mas valores que textos (un concepto y su referencia, y sus valores).
                return textos.Count <= campos.Count + 1 && celdas.Keys.Count(_columnasTabla.Contains) >= Math.Ceiling(celdas.Count * 0.75);
            }

            // Abajo de un renglon de encabezados (puede haber un renglon vacio en medio, como en
            // MOMENTOS TORSIONANTES): cada valor tiene su titulo; el nombre del renglon («Story5»,
            // «en5=») puede no tenerlo.
            var trasEncabezado = _previo == Previo.Texto || (_previo == Previo.Nada && _antesDelVacio == Previo.Texto && _vacios <= 1);

            if (!trasEncabezado || _pendientes.Count == 0 || _pendientes[^1].Textos.Count < 2
                || !ReferenceEquals(_pendientes[^1].Bloque, _actual) || _pendientes[^1].Indice != _actual.Partes.Count)
            {
                return false;
            }

            // Un encabezado son titulos cortos de columna, no un nombre con su valor («Carga viva
            // media, W = | 80 | NTC-Criterios...»); y un renglon de tabla tiene dos o mas valores.
            var encabezado = _pendientes[^1].Textos;

            if (campos.Count < 2 || encabezado.Values.Any(t => t.Length > 30 || Regex.IsMatch(t, @"[:=]\s*$")))
            {
                return false;
            }

            var valores = celdas.Keys.Skip(celdas.Values.First() is string ? 1 : 0).ToList();
            return valores.Count > 0 && valores.All(encabezado.ContainsKey);
        }

        // ------------------------------------------------------ el encabezado de varios renglones

        private static readonly Regex FinDeNombre = new(@"[:=]\s*$", RegexOptions.CultureInvariant);

        // Un numero escrito como texto («1,174», «0», «-0.049», «15%»); un inciso («6.5.7.1.3») no lo es.
        private static readonly Regex NumeroEnTexto = new(@"^\s*[-−+]?(\d{1,3}(,\d{3})+|\d+)(\.\d+)?\s*%?\s*$", RegexOptions.CultureInvariant);

        // Lo que tiene una nota de columna: un inciso o una ecuacion («6.5.7.2.1», «≤ 25», «n·ab/(pt req·t)»),
        // de donde sale el valor («DATOS E56», «hoja CV», «captura por muro»), o es larga.
        private static readonly Regex PareceNota = new(@"\d\.\d|[≤≥·]|\b(ec|tabla|datos|captura|vac[ií]o|hoja|etabs|materiales|criterio|notaci[oó]n|ver)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>Si una celda de un renglon (su texto empieza en la columna k y llega a la de su celda combinada) cae en la columna c.</summary>
        private bool Cubre(int fila, SortedDictionary<int, string> textos, int c)
        {
            foreach (var k in textos.Keys)
            {
                if (k > c)
                {
                    break;
                }

                if (c <= HastaColumna(_combinadas, fila, k))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Los renglones pendientes seguidos que terminan en el pendiente «ultimo» (de arriba abajo): en el
        /// mismo apartado y sin mas de dos renglones vacios entre uno y otro.
        /// </summary>
        private List<(BloqueApp Bloque, int Indice, int Fila, SortedDictionary<int, string> Textos, List<CampoApp>? Campos)> Corrida(int ultimo)
        {
            var res = new List<(BloqueApp Bloque, int Indice, int Fila, SortedDictionary<int, string> Textos, List<CampoApp>? Campos)>();

            for (var i = ultimo; i >= 0; i--)
            {
                var p = _pendientes[i];

                if (res.Count > 0 && (res[0].Fila - p.Fila > 3 || !ReferenceEquals(p.Bloque, res[0].Bloque)))
                {
                    break;
                }

                res.Insert(0, p);
            }

            return res;
        }

        /// <summary>
        /// Si un renglon con datos es parte de un encabezado de varios renglones: va pegado abajo de dos o
        /// mas renglones de textos (puede haber un renglon vacio en medio), es casi todo textos (las notas
        /// de cada columna, sin «nombre =»), trae pocos datos o resultados y cada uno cae bajo un titulo de
        /// columna de arriba (su texto o una celda combinada que lo abarca, como el grupo «CORTANTE Y
        /// REFUERZO DISTRIBUIDO»). Un formulario («Tipo de suelo: [I]») o un renglon de tabla no lo son.
        /// </summary>
        private bool EsDeEncabezado(int f, SortedDictionary<int, string> textos, List<CampoApp> campos)
        {
            var tras = _previo == Previo.Texto || (_previo == Previo.Nada && _antesDelVacio == Previo.Texto && _vacios <= 2);

            if (!tras || _pendientes.Count == 0 || f - _pendientes[^1].Fila > 3
                || !ReferenceEquals(_pendientes[^1].Bloque, _actual) || _pendientes[^1].Indice != _actual.Partes.Count)
            {
                return false;
            }

            // Sus textos son notas o titulos, no valores (un renglon de la tabla de ETABS de Conexiones trae
            // el piso, el nombre «1,174» y las combinaciones como textos, abajo de su encabezado).
            if (campos.Count > 4 || textos.Count < 3 || textos.Count < 2 * campos.Count
                || textos.Values.Any(t => FinDeNombre.IsMatch(t)) || textos.Values.Count(t => NumeroEnTexto.IsMatch(t)) * 5 > textos.Count)
            {
                return false;
            }

            var arriba = Corrida(_pendientes.Count - 1);
            return arriba.Count >= 2 && campos.All(c => arriba.Any(p => Cubre(p.Fila, p.Textos, c.Columna)));
        }

        /// <summary>Si el ultimo renglon de un encabezado es el de las notas de cada columna (la mitad o mas de sus textos lo parecen).</summary>
        private static bool EsDeNotas(SortedDictionary<int, string> textos) =>
            textos.Count > 0 && textos.Values.Count(t => t.Length > 20 || PareceNota.IsMatch(t)) * 2 >= textos.Count;

        /// <summary>
        /// El encabezado de varios renglones de la tabla que empieza (columnas «cols»), o null si no lo
        /// trae: los renglones pendientes seguidos de arriba que abarcan buena parte de sus columnas (una
        /// cuarta parte, con sus celdas combinadas: el renglon de los grupos), hasta seis; tres o mas, o
        /// alguno con datos. El ultimo, si es de notas, da la ayuda de cada columna. Con uno o dos
        /// renglones de puros textos queda el encabezado de siempre (EmpezarTabla).
        /// </summary>
        private (List<(BloqueApp Bloque, int Indice, int Fila, SortedDictionary<int, string> Textos, List<CampoApp>? Campos)> Usados, EncabezadoDeTabla Encabezado)?
            Niveles(HashSet<int> cols)
        {
            if (_pendientes.Count == 0 || cols.Count < 3)
            {
                return null;
            }

            var corrida = new List<(BloqueApp Bloque, int Indice, int Fila, SortedDictionary<int, string> Textos, List<CampoApp>? Campos)>();

            foreach (var p in Corrida(_pendientes.Count - 1).AsEnumerable().Reverse())
            {
                var cubiertas = cols.Count(c => Cubre(p.Fila, p.Textos, c) || (p.Campos?.Any(x => x.Columna == c) ?? false));

                if (p.Campos is null && (cubiertas < 2 || cubiertas * 4 < cols.Count))
                {
                    break;
                }

                corrida.Insert(0, p);

                if (corrida.Count == 6)
                {
                    break;
                }
            }

            var conNotas = corrida.Count >= 3 && EsDeNotas(corrida[^1].Textos);
            var niveles = conNotas ? corrida.Take(corrida.Count - 1).ToList() : corrida;

            if (niveles.Count < 2 || (corrida.Count < 3 && corrida.All(p => p.Campos is null))
                || niveles.Any(p => p.Textos.Values.Any(t => FinDeNombre.IsMatch(t))))
            {
                return null;
            }

            // Cada texto de un nivel es una celda: abarca las columnas de su celda combinada y, hacia
            // abajo, los niveles que alcanza su celda combinada («MURO» de A4:A6 abarca el de los nombres).
            var celdas = new List<CeldaDeEncabezado>();

            for (var n = 0; n < niveles.Count; n++)
            {
                var p = niveles[n];

                foreach (var (c, t) in p.Textos)
                {
                    var abajo = _combinadas.TryGetValue((p.Fila, c), out var r) ? r.Fila2 : p.Fila;
                    celdas.Add(new CeldaDeEncabezado(t, c, HastaColumna(_combinadas, p.Fila, c), n, 1 + niveles.Skip(n + 1).Count(q => q.Fila <= abajo)));
                }
            }

            var controles = new SortedDictionary<int, IReadOnlyList<CampoApp>>();

            foreach (var g in corrida.Where(p => p.Campos is not null).SelectMany(p => p.Campos!).GroupBy(x => x.Columna))
            {
                controles[g.Key] = g.ToList();
            }

            // Las notas: el texto corto junto a un control es su unidad («caras», «kg/cm²»); lo demas, la ayuda de su columna.
            var unidades = new SortedDictionary<int, string>();
            var ayudas = new SortedDictionary<int, string>();

            if (conNotas)
            {
                foreach (var (c, t) in corrida[^1].Textos)
                {
                    if (controles.ContainsKey(c) && t.Length <= 12 && !PareceNota.IsMatch(t))
                    {
                        unidades[c] = t;
                    }
                    else
                    {
                        ayudas[c] = t;
                    }
                }
            }

            return (corrida, new EncabezadoDeTabla(niveles.Count, celdas, controles, unidades, ayudas, corrida[0].Fila, corrida[^1].Fila));
        }

        // ------------------------------------------------------ la tabla con texto a la izquierda

        /// <summary>
        /// Si el renglon empieza una tabla con texto a la izquierda, como las condiciones de IRREGULARIDADES que se
        /// capturan por nivel: su primera celda es un texto largo (40 letras o mas: la condicion) combinado a lo alto
        /// de dos o mas renglones (B8:B13), y a su derecha, en esos renglones, va lo demas (el encabezado «Nivel ·
        /// Entrante o saliente (m) · …», un renglon por piso y la revision combinada a lo alto, G8:G13), con algun dato o
        /// resultado. Da la celda combinada, o null. Asi el texto abarca los renglones de los pisos, como en la hoja,
        /// con cualquier cantidad de pisos (la celda combinada llega hasta el ultimo).
        /// </summary>
        private RangoCeldas? EmpiezaLateral(int f, SortedDictionary<int, object> celdas, int desde, int hasta)
        {
            var (k, x) = celdas.First();

            if (x is not string t || t.Length < 40 || !_combinadas.TryGetValue((f, k), out var r) || r.Fila2 <= f || r.Columna1 != k)
            {
                return null;
            }

            var hay = false;
            var campo = false;

            for (var g = f; g <= r.Fila2; g++)
            {
                if (_contenido.TryGetValue(g, out var fila))
                {
                    foreach (var (c, v) in fila)
                    {
                        if (c > r.Columna2 && c >= desde && c <= hasta)
                        {
                            hay = true;
                            campo |= v is CampoApp;
                        }
                    }
                }
            }

            return hay && campo && celdas.Keys.Any(c => c > r.Columna2) ? r : null;
        }

        /// <summary>
        /// Arma la tabla con texto a la izquierda: el texto a lo alto; la revision de la derecha (un resultado del
        /// primer renglon combinado hasta el ultimo) a lo alto, a la derecha; si el primer renglon es de puros textos,
        /// el encabezado; las celdas combinadas de adentro, con lo que abarcan. Un nivel escrito como numero bajo el
        /// encabezado «Nivel» sale como «Nivel 5».
        /// </summary>
        private void CerrarLateral()
        {
            if (_lateral is not { } lat)
            {
                return;
            }

            _lateral = null;
            var renglones = lat.Renglones.Where(x => x.Celdas.Count > 0).ToList();
            CampoApp? veredicto = null;

            if (renglones.Count > 0 && renglones[0].Celdas.Count > 0)
            {
                var (f0, primera) = renglones[0];

                if (primera.Values.Last() is CampoApp { EsDato: false } v && _combinadas.TryGetValue((f0, v.Columna), out var rv) && rv.Fila2 >= lat.Hasta)
                {
                    veredicto = v;
                    primera.Remove(v.Columna);
                }
            }

            var cols = renglones.SelectMany(x => x.Celdas.Keys).Distinct().OrderBy(c => c).ToList();
            var conEncabezado = renglones.Count > 0 && renglones[0].Celdas.Count > 0 && renglones[0].Celdas.Values.All(x => x is string);
            var enc = conEncabezado ? cols.Select(c => renglones[0].Celdas.TryGetValue(c, out var x) ? ((string)x).Trim() : string.Empty).ToList() : new List<string>();
            var datos = conEncabezado ? renglones.Skip(1).ToList() : renglones;
            var deNivel = enc.Count > 0 && string.Equals(enc[0], "Nivel", StringComparison.OrdinalIgnoreCase);
            // Un nombre con su dato a la derecha («H:» y 15.2 con formato «0.00 "m"»): la caja muestra el numero sin su
            // formato, asi que la unidad va con el nombre («H (m)»), como va a un lado del dato en un renglon.
            string Nombre(int fila, int i, string s)
            {
                if (i + 1 < cols.Count && s.TrimEnd().EndsWith(':') && datos.FirstOrDefault(d => d.Fila == fila).Celdas is { } celdas
                    && celdas.TryGetValue(cols[i + 1], out var siguiente) && siguiente is CampoApp { EsDato: true }
                    && UnidadDeFormato(Estilo(fila, cols[i + 1]).FormatoNumero) is { } u)
                {
                    return s.TrimEnd().TrimEnd(':').TrimEnd() + " (" + u + ")";
                }

                return Regex.Replace(s, @"\s*=\s*$", string.Empty);
            }

            var filas = datos.Select(d => (IReadOnlyList<object?>)cols.Select((c, i) => d.Celdas.TryGetValue(c, out var x)
                ? x is string s
                    ? (object)(i == 0 && deNivel && Regex.IsMatch(s.Trim(), @"^\d+$") ? "Nivel " + s.Trim() : Nombre(d.Fila, i, s))
                    : x
                : null).ToList()).ToList();

            // Lo que abarca cada celda combinada de adentro, en renglones y columnas de la tabla (el encabezado cuenta).
            var filasDeLaTabla = renglones.Select(x => x.Fila).ToList();
            var abarca = new Dictionary<(int Fila, int Columna), (int Renglones, int Columnas)>();

            foreach (var (g, celdas) in renglones)
            {
                foreach (var c in celdas.Keys)
                {
                    if (_combinadas.TryGetValue((g, c), out var r))
                    {
                        var alto = filasDeLaTabla.Count(x => x >= g && x <= r.Fila2);
                        var ancho = cols.Count(x => x >= c && x <= r.Columna2);

                        if (alto > 1 || ancho > 1)
                        {
                            abarca[(g, c)] = (Math.Max(1, alto), Math.Max(1, ancho));
                        }
                    }
                }
            }

            _actual.Partes.Add(new TablaApp(cols, enc, filas, 0, lat.Renglones[0].Fila, lat.Hasta)
            {
                Lateral = Limpio(lat.Texto),
                Veredicto = veredicto,
                Abarca = abarca,
            });
            _previo = Previo.Nada;
            _antesDelVacio = Previo.Nada;
            _vacios = 0;
        }

        /// <summary>Cierra lo pendiente (al cambiar de panel y al final).</summary>
        public void Terminar()
        {
            CerrarLateral();
            CerrarTabla();
            NotasPendientes();
        }

        private void Textos(int f, SortedDictionary<int, string> textos)
        {
            // Los encabezados que se quedaron lejos ya no son de ninguna tabla.
            if (_pendientes.Count > 0 && f - _pendientes[^1].Fila > 8)
            {
                NotasPendientes();
            }

            if (textos.Count > 1)
            {
                // Varios textos: el encabezado de una tabla que sigue, o una nota.
                _pendientes.Add((_actual, _actual.Partes.Count, f, textos, null));
                _previo = Previo.Texto;
                return;
            }

            var (c, t) = textos.First();

            if (_previo == Previo.Renglon && Abajo(f, c, t))
            {
                _previo = Previo.Texto;
                return;
            }

            if (EsTitulo(t, Estilo(f, c)))
            {
                _actual = new BloqueApp { Titulo = t, Fila = f, Panel = _panel };
                Bloques.Add(_actual);
            }
            else
            {
                _actual.Partes.Add(t);
            }

            _previo = Previo.Texto;
        }

        /// <summary>
        /// El texto bajo el nombre del renglon anterior, cuyo resultado esta combinado hasta
        /// aqui: el denominador de una fraccion (con la raya entre los dos: «V0/WT») o la
        /// segunda linea del nombre. Se junta al nombre.
        /// </summary>
        private bool Abajo(int f, int c, string t)
        {
            if (_ultimo is null || _ultimoNombre is not { Count: > 0 } nombre || c >= _ultimo.Valores[0].Columna)
            {
                return false;
            }

            var combinado = _ultimo.Valores.Any(x => _combinadas.TryGetValue((x.Fila, x.Columna), out var r) && r.Fila2 >= f);

            if (!combinado)
            {
                return false;
            }

            var arriba = nombre.Keys.LastOrDefault(k => k <= c, nombre.Keys.First());
            var raya = Estilo(f, c).Arriba.Hay || Estilo(_ultimo.Fila, arriba).Abajo.Hay;
            nombre[arriba] = raya ? Parentesis(nombre[arriba]) + "/" + Parentesis(t) : nombre[arriba] + " " + t;
            var nuevo = _ultimo with { Etiqueta = Etiqueta(nombre) };
            var i = _actual.Partes.FindLastIndex(p => ReferenceEquals(p, _ultimo));

            if (i < 0)
            {
                return false;
            }

            _actual.Partes[i] = nuevo;
            _ultimo = nuevo;
            return true;
        }

        /// <summary>El texto fijo al final del formato de numero («#,##0.0 "kg/m²"» → «kg/m²»), o null.</summary>
        private static string? UnidadDeFormato(string formato)
        {
            var m = Regex.Match(formato.Split(';')[0], "\"\\s*([^\"]{1,12})\"\\s*$");
            var u = m.Success ? m.Groups[1].Value.Trim() : string.Empty;
            return u.Length > 0 && !u.Any(char.IsDigit) ? u : null;
        }

        private static string Parentesis(string s) => Regex.IsMatch(s, @"^[\p{L}\p{N}'’_.]+$") ? s : "(" + s + ")";

        private static string Etiqueta(SortedDictionary<int, string> nombre) =>
            Regex.Replace(string.Join(" ", nombre.Values), @"\s*[=:]\s*$", string.Empty).Trim();

        /// <summary>
        /// Un titulo: corto, con alguna palabra (3 letras o mas: «EJE X») y en mayusculas, en
        /// negritas o con relleno. «WT», «Ln = L - (c1 + c2)/2» o una aclaracion en minusculas
        /// son notas.
        /// </summary>
        private static bool EsTitulo(string t, EstiloCelda e)
        {
            if (t.Length > 90 || !Regex.IsMatch(t, @"\p{L}{3,}"))
            {
                return false;
            }

            var letras = t.Count(char.IsLetter);
            var mayusculas = t.Count(char.IsUpper);
            return mayusculas >= 0.8 * letras || e.Negrita || e.Relleno is not null;
        }

        private void Renglon(int f, SortedDictionary<int, string> textos, List<CampoApp> campos)
        {
            NotasPendientes();
            var r = ArmarRenglon(f, textos, campos, out var nombre);
            _actual.Partes.Add(r);
            _ultimo = r;
            _ultimoNombre = nombre;
            _previo = Previo.Renglon;
        }

        private RenglonApp ArmarRenglon(int f, SortedDictionary<int, string> textos, List<CampoApp> campos) => ArmarRenglon(f, textos, campos, out _);

        /// <summary>El renglon de la app con su nombre (lo de la izquierda), sus valores, su unidad y su nota.</summary>
        private RenglonApp ArmarRenglon(int f, SortedDictionary<int, string> textos, List<CampoApp> campos, out SortedDictionary<int, string> nombre)
        {
            var primera = campos[0].Columna;
            var ultima = campos[^1].Columna;
            nombre = new SortedDictionary<int, string>();
            var entre = new SortedDictionary<int, string>();
            var derecha = new List<string>();

            foreach (var (c, t) in textos)
            {
                if (t == "=")
                {
                    continue;
                }

                if (c < primera)
                {
                    nombre[c] = t;
                }
                else if (c < ultima)
                {
                    entre[c] = Regex.Replace(t, @"\s*=\s*$", " =");
                }
                else
                {
                    derecha.Add(t);
                }
            }

            string? unidad = null;

            // Si el formato del valor ya trae su unidad («#,##0.0 "kg/m²"»), un texto corto distinto a
            // la derecha no es la unidad sino una nota: la fórmula («teq·γc», «bo·d», «t/2») o de dónde
            // sale el valor («IMCA5»), como en la losa nervada y en la viga HSS.
            var delFormato = UnidadDeFormato(Estilo(f, campos[^1].Columna).FormatoNumero);
            var otraQueLaDelFormato = delFormato is not null && derecha.Count > 0
                                      && !string.Equals(derecha[0].Trim(), delFormato, StringComparison.OrdinalIgnoreCase);

            // La unidad: un texto corto a la derecha que no es numero, ni articulo de la norma, ni
            // el nombre de otro valor («cm», «kg/m²», «t»; no «3.4.2.1» ni «Tr:»).
            if (derecha.Count > 0 && !otraQueLaDelFormato && derecha[0].Length <= 12 && !derecha[0].Contains(' ')
                && !char.IsDigit(derecha[0][0]) && !Regex.IsMatch(derecha[0], @"\d\.\d|[:=]$"))
            {
                unidad = derecha[0];
                derecha.RemoveAt(0);
            }

            // La caja de un dato muestra el numero sin su formato: si la unidad viene en el formato
            // de la celda («0.0 "kg/m²"»), va a un lado.
            if (unidad is null && campos[^1].EsDato)
            {
                unidad = delFormato;
            }

            var nota = string.Join(" · ", derecha);
            return new RenglonApp(f, Etiqueta(nombre), campos, unidad, nota.Length > 0 ? nota : null, entre.Count > 0 ? entre : null);
        }

        /// <summary>
        /// El encabezado de la tabla que empieza: los renglones de textos de arriba que caen en
        /// sus columnas (hasta dos), o el de la tabla anterior si tiene las mismas columnas.
        /// </summary>
        private void EmpezarTabla(IEnumerable<int> columnasPrimera)
        {
            var cols = columnasPrimera.ToHashSet();

            bool Cabe(IEnumerable<SortedDictionary<int, string>> renglones) =>
                cols.Count(c => renglones.Any(r => r.ContainsKey(c))) * 2 >= cols.Count;

            // Un renglon es de encabezado si tiene texto en buena parte de las columnas de la
            // tabla (no la linea de las ecuaciones que va arriba de algunas columnas).
            _encabezadoTabla = null;
            _nivelesTabla = null;
            _nivelesRepetidos = false;
            var minimo = Math.Max(2, (int)Math.Ceiling(cols.Count * 0.4));
            var usados = _pendientes.Skip(Math.Max(0, _pendientes.Count - 2)).Where(p => p.Campos is null && p.Textos.Keys.Count(cols.Contains) >= minimo).ToList();

            if (Niveles(cols) is { } niveles)
            {
                // El encabezado de varios renglones, como en la hoja (grupos, nombres, simbolos, listas y notas).
                _nivelesTabla = niveles.Encabezado;
                _encabezadoTabla = niveles.Usados.Select(p => p.Textos).ToList();

                foreach (var u in niveles.Usados)
                {
                    _pendientes.Remove(u);
                }
            }
            else if (usados.Count > 0 && Cabe(usados.Select(p => p.Textos)))
            {
                _encabezadoTabla = usados.Select(p => p.Textos).ToList();

                foreach (var u in usados)
                {
                    _pendientes.Remove(u);
                }
            }
            else if (_ultimoEncabezado is not null && _ultimasColumnas is { } antes
                     && cols.Count(antes.Contains) >= 0.8 * cols.Count && cols.Count >= 0.6 * antes.Count)
            {
                // Las mismas columnas que la tabla anterior (EJE Y despues de EJE X).
                _encabezadoTabla = _ultimoEncabezado;
                _nivelesTabla = _ultimosNiveles;
                _nivelesRepetidos = _ultimosNiveles is not null;
            }

            NotasPendientes();

            if (_encabezadoTabla is not null && !ReferenceEquals(_encabezadoTabla, _ultimoEncabezado))
            {
                _ultimosNiveles = _nivelesTabla;
            }

            _ultimoEncabezado = _encabezadoTabla ?? _ultimoEncabezado;
        }

        private void CerrarTabla()
        {
            _conTextoLargo = false;

            if (_tabla.Count == 0)
            {
                return;
            }

            // Un solo renglon sin encabezado no es tabla: es un renglon con varios valores.
            if (_tabla.Count == 1 && _encabezadoTabla is null)
            {
                var (f, celdas) = _tabla[0];
                _tabla.Clear();
                _columnasTabla.Clear();
                var textos = new SortedDictionary<int, string>();

                foreach (var (c, x) in celdas)
                {
                    if (x is string s)
                    {
                        textos[c] = s;
                    }
                }

                Renglon(f, textos, celdas.Values.OfType<CampoApp>().ToList());
                return;
            }

            // Con el encabezado de varios renglones, las columnas de sus listas tambien (aunque ningun muro
            // tenga ahi un valor), y el encabezado de cada columna son los textos de los niveles que la
            // abarcan, de arriba abajo: el grupo, el nombre y el simbolo («CORTANTE Y REFUERZO DISTRIBUIDO
            // / REV.»: asi «¿De dónde sale?» dice de cual revision se trata). Las notas van en la ayuda.
            var niveles = _nivelesTabla;
            var cols = _columnasTabla.Union(niveles?.Controles.Keys ?? Enumerable.Empty<int>()).OrderBy(c => c).ToList();
            var enc = niveles is null
                ? cols.Select(c => string.Join("\n", (_encabezadoTabla ?? new List<SortedDictionary<int, string>>())
                    .Select(r => r.TryGetValue(c, out var t) ? t : null).Where(t => t is not null))).ToList()
                : cols.Select(c => string.Join("\n", niveles.Celdas
                    .Where(x => x.Columna1 <= c && c <= x.Columna2)
                    .OrderBy(x => x.Nivel).Select(x => x.Texto))).ToList();
            // Los nombres de los renglones sin su «=» («Mot5=» → «Mot5»).
            var filas = _tabla.Take(MaximoFilasDeTabla)
                .Select(t => (IReadOnlyList<object?>)cols.Select(c => t.Celdas.TryGetValue(c, out var x)
                    ? x is string s ? Regex.Replace(s, @"\s*=\s*$", string.Empty) : x
                    : null).ToList())
                .ToList();
            _actual.Partes.Add(new TablaApp(cols, enc.Any(e => e.Length > 0) ? enc : Array.Empty<string>(), filas,
                Math.Max(0, _tabla.Count - MaximoFilasDeTabla), _tabla[0].Fila, _tabla[^1].Fila)
            {
                Niveles = niveles,
                EncabezadoRepetido = niveles is not null && _nivelesRepetidos,
            });
            _ultimasColumnas = cols.ToHashSet();
            _tabla.Clear();
            _columnasTabla.Clear();
            _encabezadoTabla = null;
            _nivelesTabla = null;
            _nivelesRepetidos = false;
        }

        /// <summary>
        /// Los renglones de textos que no fueron encabezado quedan donde estaban: como renglon si
        /// el primero es un nombre («Comb. =» y la combinacion que escribio la macro de ETABS;
        /// «Archivo del modelo» y su ruta), y si no, como nota.
        /// </summary>
        private void NotasPendientes()
        {
            for (var i = _pendientes.Count - 1; i >= 0; i--)
            {
                var (bloque, indice, f, textos, camposDelRenglon) = _pendientes[i];

                if (camposDelRenglon is not null)
                {
                    // Un renglon con datos que no fue encabezado: el renglon que hubiera sido.
                    bloque.Partes.Insert(Math.Min(indice, bloque.Partes.Count), ArmarRenglon(f, textos, camposDelRenglon));
                    continue;
                }

                var primero = textos.Values.First();
                var pegados = textos.Count == 2 && primero.Length is >= 6 and <= 50
                              && textos.Keys.Last() <= HastaColumna(_combinadas, f, textos.Keys.First()) + 1;
                object parte = Regex.IsMatch(primero, @"[=:]\s*$") || pegados
                    ? new RenglonApp(f, Etiqueta(new SortedDictionary<int, string> { [0] = primero }), Array.Empty<CampoApp>(), null,
                        string.Join(" · ", textos.Values.Skip(1)))
                    : string.Join(" · ", textos.Values);
                bloque.Partes.Insert(Math.Min(indice, bloque.Partes.Count), parte);
            }

            _pendientes.Clear();
        }
    }
}
