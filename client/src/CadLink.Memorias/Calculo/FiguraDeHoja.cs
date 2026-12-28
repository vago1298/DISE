using System.Globalization;
using System.Text;
using CadLink.Diseno;
using CadLink.Diseno.Concreto.Columnas;
using CadLink.Diseno.Graficos;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Calculo;

// ============================================================================
//  EL DIAGRAMA DE INTERACCION 3D DENTRO DE LA HOJA (EL BLOQUE «CadLink_3D»)
//
//  Las hojas nuevas (las que se adaptaron de STRUCTURAL DESIGN: columnas y muros de concreto
//  armado) declaran con nombres definidos su seccion armada y sus demandas, y la vista de la hoja
//  dibuja con ellas el diagrama de interaccion 3D en el apartado donde la hoja pone su ancla. Los
//  valores son formulas de la hoja: se leen con lo que calcula CadLink (LibroCalculo), asi que el
//  dibujo cambia con cada dato, como las graficas. La convencion es la de bloque_cadlink_3d en
//  tools/hojas_ntc/libro.py:
//
//    CadLink_3D            la celda de la hoja visible donde va el dibujo (su apartado);
//    CadLink_3D_Seccion    clave y valor: Forma (RECTANGULAR, CIRCULAR o POLIGONAL), B y H (cm,
//                          la rectangular), D (cm, la circular), Fc y Fy (kg/cm²), Zunchos (SI/NO),
//                          Titulo y Tipo (DISENO o NOMINAL);
//    CadLink_3D_Barras     X, Y y diametro de cada varilla, cm: en la rectangular desde la esquina
//                          de abajo a la izquierda, en la circular desde el centro, en la poligonal
//                          en las coordenadas del contorno. Sin diametro (o cero) no cuenta;
//    CadLink_3D_Contorno   X y Y de cada vertice de la poligonal, cm;
//    CadLink_3D_Demandas   nombre, Pu (t, compresion positiva), Mux y Muy (t·m) y la D/C de la
//                          hoja; sin nombre no cuenta y sin D/C la calcula el motor;
//    CadLink_3D_Vista      azimut y elevacion (grados) y la demanda resaltada (1, 2...), EN LA HOJA
//                          VISIBLE y fuera del area de impresion. Son datos: los botones del dibujo
//                          mandan {f, c, v} a estas celdas, como cualquier dato, y la ventana las
//                          escribe en la hoja que se ve.
//
//  SI EL BLOQUE ESTA MAL (una forma que no existe, sin varillas, una medida que no es numero, una
//  seccion que el motor no puede armar), en lugar del dibujo va un aviso en español con todo lo que
//  falta: un bloque mal escrito nunca tumba la vista de la hoja. Lo que no impide dibujar (una D/C
//  de la hoja que no es numero, una vista que no se entiende) va como nota y se dibuja igual.
//
//  EL CACHE. La superficie tarda decenas de milisegundos y la vista se arma con cada dato y con
//  cada boton: se guarda por la firma de la seccion (forma, medidas, materiales, zunchos, tipo y
//  varillas). Girar o resaltar otra demanda no vuelve a calcular nada; una demanda nueva solo se
//  revisa contra la superficie que ya esta (DiagramaDeInteraccion3D.ConDemandas).
//
//  LAS D/C. Las de la hoja si vienen, para que el color de cada punto y los numeros coincidan con su
//  tabla (DiagramaDeInteraccion3D.ConRelaciones); las que no, las del motor (RelacionRadial).
//
//  CON EL LIBRO ABIERTO EN EXCEL (la ventana pasa «vivos»: ahi calcula Excel) los valores de la
//  hoja visible salen de Excel, pero la hoja oculta del bloque y las celdas de la vista (fuera del
//  area de impresion) no vienen en «vivos»: salen de lo que calcula CadLink del archivo guardado.
//  Los botones no se ponen, porque lo que escribieran iria a Excel y el dibujo no se moveria.
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>
/// El diagrama de interaccion 3D que la hoja declara con su bloque «CadLink_3D» (ver FiguraDeHoja):
/// va en el apartado donde cae su ancla. Si el bloque esta mal, <see cref="Diagrama"/> es null y
/// <see cref="Aviso"/> dice que le falta.
/// </summary>
public sealed class FiguraInteraccionApp
{
    /// <summary>El renglon del ancla (CadLink_3D) en la hoja.</summary>
    public int Fila { get; init; }

    /// <summary>La columna del ancla.</summary>
    public int Columna { get; init; }

    /// <summary>«Columna 40 × 60»: el Titulo de la seccion, o «Diagrama de interacción 3D».</summary>
    public string Titulo { get; init; } = FiguraDeHoja.TituloPorOmision;

    /// <summary>La seccion con su superficie y las demandas revisadas (con las D/C de la hoja), o null si el bloque esta mal.</summary>
    public DiagramaDeInteraccion3D? Diagrama { get; init; }

    /// <summary>Lo que le falta al bloque, en español (cuando no hay diagrama).</summary>
    public string? Aviso { get; init; }

    /// <summary>Lo que no impide dibujar pero se dice (una D/C de la hoja que no es numero, una vista que no se entiende).</summary>
    public IReadOnlyList<string> Notas { get; init; } = Array.Empty<string>();

    /// <summary>El giro de la vista alrededor del eje P, grados (de −180 a 180).</summary>
    public double Azimut { get; init; } = VistaDelDiagrama3D.AzimutInicial;

    /// <summary>La elevacion de la vista, grados (de −89 a 89).</summary>
    public double Elevacion { get; init; } = VistaDelDiagrama3D.ElevacionInicial;

    /// <summary>La demanda resaltada: su indice en Diagrama.Demandas (desde 0), o null sin demandas.</summary>
    public int? Resaltada { get; init; }

    /// <summary>La celda del azimut en la hoja que se ve, o null si los botones no la pueden escribir.</summary>
    public (int Fila, int Columna)? CeldaAzimut { get; init; }

    /// <summary>La celda de la elevacion, o null si los botones no la pueden escribir.</summary>
    public (int Fila, int Columna)? CeldaElevacion { get; init; }

    /// <summary>La celda de la demanda resaltada, o null si los botones no la pueden escribir.</summary>
    public (int Fila, int Columna)? CeldaDemanda { get; init; }

    /// <summary>Por que los botones no mueven el dibujo (el libro esta abierto en Excel, la vista no esta en esta hoja), o null.</summary>
    public string? SinBotones { get; init; }

    /// <summary>Cuantas D/C vienen de la hoja; las demas las calculo el motor.</summary>
    public int RelacionesDeLaHoja { get; init; }

    /// <summary>
    /// Lo que cambia el dibujo: la seccion, las demandas con sus D/C, la vista, las celdas de los
    /// botones y los avisos. No lleva el tema: lo agrega GeneradorApp, que es quien lo sabe.
    /// </summary>
    public string Huella { get; init; } = string.Empty;
}

/// <summary>Lee el bloque «CadLink_3D» de una hoja y arma su diagrama de interaccion 3D.</summary>
internal static class FiguraDeHoja
{
    public const string NombreAncla = "CadLink_3D";
    public const string NombreSeccion = "CadLink_3D_Seccion";
    public const string NombreBarras = "CadLink_3D_Barras";
    public const string NombreContorno = "CadLink_3D_Contorno";
    public const string NombreDemandas = "CadLink_3D_Demandas";
    public const string NombreVista = "CadLink_3D_Vista";

    public const string TituloPorOmision = "Diagrama de interacción 3D";

    // La malla de la ventana del diagrama (VentanaDiagramaInteraccion): un meridiano cada 10° y 32
    // puntos por meridiano. El dibujo de la hoja es el mismo.
    private const int Meridianos = 36;
    private const int PuntosPorMeridiano = 32;

    // Un nombre que apunte a media hoja no se lee completo: mas renglones que estos no son un bloque.
    private const int MaximoDeRenglones = 2000;

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>
    /// La figura de la hoja si la hoja tiene el ancla CadLink_3D (null si no la tiene): el diagrama,
    /// o un aviso si el bloque esta mal. Nunca lanza por un bloque mal escrito.
    /// </summary>
    /// <param name="vivos">Los valores de Excel de la hoja visible cuando el libro esta abierto en Excel, o null.</param>
    public static FiguraInteraccionApp? Leer(LibroCalculo calc, LibroConFormato formato, HojaConFormato hf,
        IReadOnlyDictionary<(int Fila, int Columna), object?>? vivos)
    {
        if (!formato.Nombres.TryGetValue(NombreAncla, out var ancla) || !MismaHoja(ancla.Hoja, hf.Nombre))
        {
            return null;
        }

        var (fila, columna) = (ancla.Rango.Fila1, ancla.Rango.Columna1);

        try
        {
            return Armar(calc, formato, hf.Nombre, vivos, fila, columna);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or ArithmeticException or FormatException
                                       or IndexOutOfRangeException or KeyNotFoundException)
        {
            // Lo que no se previo abajo (una formula del bloque que el calculo no resuelve): aviso, no excepcion.
            var aviso = "No se puede dibujar el diagrama de interacción 3D: " + ex.Message;
            return new FiguraInteraccionApp { Fila = fila, Columna = columna, Aviso = aviso, Huella = "error|" + aviso };
        }
    }

    // ---------------------------------------------------------------- leer el bloque

    private static FiguraInteraccionApp Armar(LibroCalculo calc, LibroConFormato formato, string hoja,
        IReadOnlyDictionary<(int Fila, int Columna), object?>? vivos, int filaAncla, int columnaAncla)
    {
        var problemas = new List<string>();
        var notas = new List<string>();

        // Las celdas de un nombre, renglon por renglon. Las de la hoja visible, de Excel si calcula
        // Excel (vivos); las demas, de lo que calcula CadLink.
        List<object?[]>? Renglones(string nombre, int columnas)
        {
            if (!formato.Nombres.TryGetValue(nombre, out var r))
            {
                return null;
            }

            var valores = calc.Valores(r.Hoja, r.Rango);
            var lista = new List<object?[]>();

            for (var f = r.Rango.Fila1; f <= r.Rango.Fila2 && lista.Count < MaximoDeRenglones; f++)
            {
                var renglon = new object?[columnas];

                for (var j = 0; j < columnas && r.Rango.Columna1 + j <= r.Rango.Columna2; j++)
                {
                    renglon[j] = Valor(r.Hoja, f, r.Rango.Columna1 + j, valores);
                }

                lista.Add(renglon);
            }

            return lista;
        }

        object? Valor(string h, int f, int c, Dictionary<(int Fila, int Columna), object?> valores) =>
            vivos is not null && MismaHoja(h, hoja) && vivos.TryGetValue((f, c), out var v) ? v : valores.GetValueOrDefault((f, c));

        // La seccion: clave y valor (la primera vez que sale cada clave).
        var claves = new Dictionary<string, object?>(StringComparer.Ordinal);
        var renglonesDeSeccion = Renglones(NombreSeccion, 2);

        foreach (var r in renglonesDeSeccion ?? new List<object?[]>())
        {
            if (Clasificar(r[0]) is { Clase: Clase.Numero or Clase.Otro } k)
            {
                claves.TryAdd(Clave(k.Texto), r[1]);
            }
        }

        object? De(string clave) => claves.GetValueOrDefault(clave);

        // El titulo es un texto (o un numero); un error de su formula no tumba el dibujo.
        var titulo = De("TITULO") is not ErrorExcel && Clasificar(De("TITULO")) is { Clase: not Clase.Vacio } tt ? tt.Texto.Trim() : TituloPorOmision;
        var forma = Clasificar(De("FORMA")) is { Clase: not Clase.Vacio } kf ? Clave(kf.Texto) : null;
        var tipo = TipoDeResistencia.Diseno;

        switch (Clasificar(De("TIPO")))
        {
            case { Clase: Clase.Vacio }:
                break;
            case var t when Clave(t.Texto) is "DISENO":
                break;
            case var t when Clave(t.Texto) is "NOMINAL":
                tipo = TipoDeResistencia.Nominal;
                break;
            case var t when Clave(t.Texto) is "PROBABLE":
                tipo = TipoDeResistencia.Probable;
                break;
            case var t:
                problemas.Add($"el tipo «{t.Texto}» no existe (se esperaba DISENO o NOMINAL)");
                break;
        }

        var zunchos = false;

        switch (Clasificar(De("ZUNCHOS")))
        {
            case { Clase: Clase.Vacio }:
                break;
            case var z when Clave(z.Texto) is "SI" or "S" or "TRUE" or "VERDADERO" or "1":
                zunchos = true;
                break;
            case var z when Clave(z.Texto) is "NO" or "N" or "FALSE" or "FALSO" or "0":
                break;
            case var z:
                problemas.Add($"Zunchos dice «{z.Texto}» (se esperaba SI o NO)");
                break;
        }

        if (zunchos && forma is "RECTANGULAR" or "POLIGONAL")
        {
            // SeccionesDelDiagrama solo arma con zunchos la circular (14.7.4).
            notas.Add("Zunchos = SI solo cuenta en la sección circular: esta va con el FR de estribos (tabla 3.8.2.2).");
        }

        double? fc = null, fy = null, b = null, h = null, d = null;
        var contorno = new List<PuntoXY>();

        if (renglonesDeSeccion is null)
        {
            problemas.Add($"falta el nombre {NombreSeccion} (la sección)");
        }
        else
        {
            fc = Medida(De("FC"), "f'c (Fc, kg/cm²)", problemas, positiva: true);
            fy = Medida(De("FY"), "fy (Fy, kg/cm²)", problemas, positiva: true);
        }

        switch (forma)
        {
            case null when renglonesDeSeccion is not null:
                problemas.Add("la sección no dice su forma (Forma: RECTANGULAR, CIRCULAR o POLIGONAL)");
                break;
            case null:
                break;
            case "RECTANGULAR":
                b = Medida(De("B"), "la base B (cm)", problemas, positiva: true);
                h = Medida(De("H"), "la altura H (cm)", problemas, positiva: true);
                break;
            case "CIRCULAR":
                d = Medida(De("D"), "el diámetro D (cm)", problemas, positiva: true);
                break;
            case "POLIGONAL":
                LeerContorno(Renglones(NombreContorno, 2), contorno, problemas);
                break;
            default:
                problemas.Add($"la forma «{Clasificar(De("FORMA")).Texto}» no existe (se esperaba RECTANGULAR, CIRCULAR o POLIGONAL)");
                break;
        }

        var barras = new List<BarraDada>();

        if (Renglones(NombreBarras, 3) is { } renglonesDeBarras)
        {
            LeerBarras(renglonesDeBarras, barras, problemas);
        }
        else
        {
            problemas.Add($"falta el nombre {NombreBarras} (las varillas)");
        }

        var demandas = new List<DemandaDeInteraccion>();
        var relaciones = new List<double?>();
        LeerDemandas(Renglones(NombreDemandas, 5), demandas, relaciones, problemas, notas);

        // La vista: en la hoja que se ve, para que los botones la puedan escribir.
        var vista = LeerVista(calc, formato, hoja, vivos, notas);

        if (problemas.Count > 0 || fc is not { } vfc || fy is not { } vfy)
        {
            var aviso = "No se puede dibujar el diagrama de interacción 3D: " + string.Join("; ", problemas.Take(6))
                        + (problemas.Count > 6 ? $"; y {problemas.Count - 6} más" : string.Empty) + ".";
            return new FiguraInteraccionApp
            {
                Fila = filaAncla, Columna = columnaAncla, Titulo = titulo, Aviso = aviso, Notas = notas,
                Huella = "aviso|" + titulo + "|" + aviso + "|" + string.Join("|", notas),
            };
        }

        // La firma de la seccion: lo que define la superficie. Las demandas y la vista no entran.
        var (vb, vh, vd) = (b ?? 0, h ?? 0, d ?? 0);
        var firma = new StringBuilder(64 + (barras.Count * 32)).Append(forma).Append('|').Append(tipo).Append('|').Append(zunchos && forma == "CIRCULAR")
            .Append('|').Append(R(vfc)).Append('|').Append(R(vfy)).Append('|').Append(R(b)).Append('|').Append(R(h)).Append('|').Append(R(d)).Append('|');

        foreach (var p in contorno)
        {
            firma.Append(R(p.X)).Append(',').Append(R(p.Y)).Append(';');
        }

        firma.Append('|');

        foreach (var x in barras)
        {
            firma.Append(R(x.X)).Append(',').Append(R(x.Y)).Append(',').Append(R(x.Diametro)).Append(';');
        }

        DiagramaDeInteraccion3D diagrama;

        try
        {
            SeccionArmada ArmarSeccion() => forma switch
            {
                "CIRCULAR" => SeccionesDelDiagrama.Circular(vd, barras, vfc, vfy, zunchos),
                "POLIGONAL" => SeccionesDelDiagrama.Poligonal(contorno, barras, vfc, vfy),
                _ => SeccionesDelDiagrama.Rectangular(vb, vh, barras, vfc, vfy),
            };

            diagrama = Superficies.ConDemandas(firma.ToString(), () => new DiagramaDeInteraccion3D(
                ArmarSeccion(), Array.Empty<DemandaDeInteraccion>(), tipo, Meridianos, PuntosPorMeridiano), demandas, relaciones);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or ArithmeticException)
        {
            // Una seccion que el motor no puede armar (un contorno que se cruza, una varilla rara).
            var aviso = "No se puede dibujar el diagrama de interacción 3D: no se pudo armar la superficie de interacción (" + ex.Message + ").";
            return new FiguraInteraccionApp
            {
                Fila = filaAncla, Columna = columnaAncla, Titulo = titulo, Aviso = aviso, Notas = notas,
                Huella = "aviso|" + titulo + "|" + firma + "|" + aviso + "|" + string.Join("|", notas),
            };
        }

        var deLaHoja = relaciones.Count(x => x is not null);

        // La resaltada: la que dice la hoja (1, 2...); si no dice o no existe, la que gobierna.
        int? resaltada = diagrama.Demandas.Count == 0 ? null
            : vista.Demanda is { } k0 && k0 >= 1 && k0 <= diagrama.Demandas.Count ? k0 - 1
            : diagrama.IndiceDelGobernante;

        var huella = new StringBuilder(firma.Length + 64 + (demandas.Count * 48)).Append("ok|").Append(firma).Append('|').Append(titulo).Append('|');

        for (var i = 0; i < diagrama.Demandas.Count; i++)
        {
            var x = diagrama.Demandas[i];
            huella.Append(x.Demanda.Nombre).Append('\u0001').Append(R(x.Demanda.Pu)).Append(',').Append(R(x.Demanda.Mux)).Append(',')
                .Append(R(x.Demanda.Muy)).Append(',').Append(R(x.Relacion)).Append(';');
        }

        huella.Append('|').Append(R(vista.Azimut)).Append('|').Append(R(vista.Elevacion)).Append('|').Append(resaltada?.ToString(Inv))
            .Append('|').Append(vista.CeldaAzimut).Append(vista.CeldaElevacion).Append(vista.CeldaDemanda).Append('|').Append(vista.SinBotones)
            .Append('|').Append(deLaHoja.ToString(Inv)).Append('|').Append(string.Join("|", notas));

        return new FiguraInteraccionApp
        {
            Fila = filaAncla,
            Columna = columnaAncla,
            Titulo = titulo,
            Diagrama = diagrama,
            Notas = notas,
            Azimut = vista.Azimut,
            Elevacion = vista.Elevacion,
            Resaltada = resaltada,
            CeldaAzimut = vista.CeldaAzimut,
            CeldaElevacion = vista.CeldaElevacion,
            CeldaDemanda = vista.CeldaDemanda,
            SinBotones = vista.SinBotones,
            RelacionesDeLaHoja = deLaHoja,
            Huella = huella.ToString(),
        };
    }

    private static void LeerContorno(List<object?[]>? renglones, List<PuntoXY> contorno, List<string> problemas)
    {
        if (renglones is null)
        {
            problemas.Add($"la sección poligonal no tiene su contorno (falta el nombre {NombreContorno})");
            return;
        }

        for (var i = 0; i < renglones.Count; i++)
        {
            var (x, y) = (renglones[i][0], renglones[i][1]);

            if (Clasificar(x).Clase == Clase.Vacio && Clasificar(y).Clase == Clase.Vacio)
            {
                continue;
            }

            var vx = Medida(x, $"la X del vértice {i + 1} del contorno", problemas, positiva: false);
            var vy = Medida(y, $"la Y del vértice {i + 1} del contorno", problemas, positiva: false);

            if (vx is { } a && vy is { } b)
            {
                contorno.Add(new PuntoXY(a, b));
            }
        }

        if (contorno.Count is > 0 and < 3)
        {
            problemas.Add($"el contorno tiene {contorno.Count} vértices (necesita al menos 3)");
        }
        else if (contorno.Count == 0 && renglones.Count > 0)
        {
            problemas.Add("el contorno no tiene vértices");
        }
    }

    private static void LeerBarras(List<object?[]> renglones, List<BarraDada> barras, List<string> problemas)
    {
        var malas = 0;

        for (var i = 0; i < renglones.Count; i++)
        {
            var r = renglones[i];
            var diametro = Clasificar(r[2]);

            // Sin diametro, o cero, el renglon no cuenta (los renglones de sobra de una tabla de varillas).
            if (diametro.Clase == Clase.Vacio || (diametro.Clase == Clase.Numero && diametro.Numero == 0))
            {
                continue;
            }

            if (diametro.Clase == Clase.Otro || diametro.Numero < 0)
            {
                problemas.Add(diametro.Clase == Clase.Otro
                    ? $"el diámetro de la varilla {i + 1} no es un número (dice «{diametro.Texto}»)"
                    : $"el diámetro de la varilla {i + 1} es negativo ({diametro.Texto})");
                malas++;
                continue;
            }

            var x = Medida(r[0], $"la X de la varilla {i + 1}", problemas, positiva: false);
            var y = Medida(r[1], $"la Y de la varilla {i + 1}", problemas, positiva: false);

            if (x is { } vx && y is { } vy)
            {
                barras.Add(new BarraDada(vx, vy, diametro.Numero));
            }
            else
            {
                malas++;
            }
        }

        if (barras.Count == 0 && malas == 0)
        {
            problemas.Add($"no hay varillas (ningún renglón de {NombreBarras} tiene diámetro)");
        }
    }

    private static void LeerDemandas(List<object?[]>? renglones, List<DemandaDeInteraccion> demandas, List<double?> relaciones,
        List<string> problemas, List<string> notas)
    {
        if (renglones is null)
        {
            // Sin demandas se dibuja la superficie sola (el contorno dice «Sin demandas.»).
            return;
        }

        for (var i = 0; i < renglones.Count; i++)
        {
            var r = renglones[i];
            var nombre = Clasificar(r[0]);

            if (nombre.Clase == Clase.Vacio)
            {
                continue;
            }

            if (r[0] is ErrorExcel e)
            {
                problemas.Add($"el nombre de la demanda {i + 1} da {e.Texto}");
                continue;
            }

            var n = nombre.Texto.Trim();
            var pu = Medida(r[1], $"la Pu de «{n}» (t)", problemas, positiva: false);
            var mux = Medida(r[2], $"el Mux de «{n}» (t·m)", problemas, positiva: false);
            var muy = Medida(r[3], $"el Muy de «{n}» (t·m)", problemas, positiva: false);

            if (pu is not { } p || mux is not { } mx || muy is not { } my)
            {
                continue;
            }

            // La D/C de la hoja: vacia, la del motor; un numero de cero o mas, la de la hoja; otra cosa
            // (un texto, un error) no impide dibujar: va la del motor y se dice.
            var dc = Clasificar(r[4]);
            double? relacion = null;

            if (dc.Clase == Clase.Numero && dc.Numero >= 0)
            {
                relacion = dc.Numero;
            }
            else if (dc.Clase != Clase.Vacio)
            {
                notas.Add($"La D/C de «{n}» que da la hoja no es una relación (dice «{dc.Texto}»): va la que calcula CadLink.");
            }

            demandas.Add(new DemandaDeInteraccion(n, UnidadesMks.TonAKg(p), UnidadesMks.TonMetroAKgCm(mx), UnidadesMks.TonMetroAKgCm(my)));
            relaciones.Add(relacion);
        }
    }

    /// <summary>La vista de la hoja y las celdas que los botones pueden escribir.</summary>
    private sealed record VistaLeida(double Azimut, double Elevacion, int? Demanda, (int Fila, int Columna)? CeldaAzimut,
        (int Fila, int Columna)? CeldaElevacion, (int Fila, int Columna)? CeldaDemanda, string? SinBotones);

    private static VistaLeida LeerVista(LibroCalculo calc, LibroConFormato formato, string hoja,
        IReadOnlyDictionary<(int Fila, int Columna), object?>? vivos, List<string> notas)
    {
        var azimut = VistaDelDiagrama3D.AzimutInicial;
        var elevacion = VistaDelDiagrama3D.ElevacionInicial;

        if (!formato.Nombres.TryGetValue(NombreVista, out var r))
        {
            return new VistaLeida(azimut, elevacion, null, null, null, null,
                $"La hoja no tiene {NombreVista}: el dibujo va con la vista inicial y no se gira desde aquí.");
        }

        // Las tres celdas en orden: a lo largo del renglon, o de la columna si el nombre es vertical.
        var celdas = new List<(int Fila, int Columna)>();

        for (var f = r.Rango.Fila1; f <= r.Rango.Fila2 && celdas.Count < 3; f++)
        {
            for (var c = r.Rango.Columna1; c <= r.Rango.Columna2 && celdas.Count < 3; c++)
            {
                celdas.Add((f, c));
            }
        }

        var valores = calc.Valores(r.Hoja, r.Rango);
        object? Valor((int Fila, int Columna) x) =>
            vivos is not null && MismaHoja(r.Hoja, hoja) && vivos.TryGetValue(x, out var v) ? v : valores.GetValueOrDefault(x);

        var leidos = celdas.Select(Valor).Concat(Enumerable.Repeat<object?>(null, 3)).Take(3).Select(Clasificar).ToList();

        if (leidos[0] is { Clase: Clase.Numero } az)
        {
            azimut = Normalizar(az.Numero);
        }
        else if (leidos[0].Clase == Clase.Otro)
        {
            notas.Add($"El azimut de la vista no es un número (dice «{leidos[0].Texto}»): va el inicial.");
        }

        if (leidos[1] is { Clase: Clase.Numero } el)
        {
            elevacion = Math.Clamp(el.Numero, -VistaDelDiagrama3D.ElevacionMaxima, VistaDelDiagrama3D.ElevacionMaxima);
        }
        else if (leidos[1].Clase == Clase.Otro)
        {
            notas.Add($"La elevación de la vista no es un número (dice «{leidos[1].Texto}»): va la inicial.");
        }

        int? demanda = leidos[2] is { Clase: Clase.Numero } dm && Math.Abs(dm.Numero) < 1e9 ? (int)Math.Round(dm.Numero, MidpointRounding.AwayFromZero) : null;

        // Los botones escriben en la hoja que se ve, y CadLink calcula lo que se escribe: la vista tiene
        // que estar en esta hoja, el libro no puede estar abierto en Excel y la celda no puede ser una
        // formula del libro (CadLink no escribe encima).
        string? sinBotones = null;

        if (!MismaHoja(r.Hoja, hoja))
        {
            sinBotones = $"{NombreVista} está en la hoja «{r.Hoja}» y no en esta: los botones solo escriben en la hoja que se ve.";
        }
        else if (vivos is not null)
        {
            sinBotones = "El libro está abierto en Excel: el dibujo es el del último guardado y sus botones no lo mueven (ciérralo en Excel para girarlo aquí).";
        }

        (int Fila, int Columna)? Escribible(int i) =>
            sinBotones is null && i < celdas.Count && calc.Clase(r.Hoja, celdas[i].Fila, celdas[i].Columna) is ClaseDeCelda.Valor or ClaseDeCelda.Escrita
                ? celdas[i]
                : null;

        return new VistaLeida(azimut, elevacion, demanda, Escribible(0), Escribible(1), Escribible(2), sinBotones);
    }

    // ---------------------------------------------------------------- valores

    private enum Clase
    {
        Vacio,
        Numero,
        Otro,
    }

    /// <summary>Lo que es un valor del bloque: vacio («» tambien), un numero (o un texto que es numero) u otra cosa (un texto, un error, VERDADERO).</summary>
    private readonly record struct Leido(Clase Clase, double Numero, string Texto);

    private static Leido Clasificar(object? v) => v switch
    {
        null => new Leido(Clase.Vacio, 0, string.Empty),
        double d when double.IsFinite(d) => new Leido(Clase.Numero, d, ConvExcel.NumeroATexto(d)),
        string s when s.Trim().Length == 0 => new Leido(Clase.Vacio, 0, string.Empty),
        string s when ConvExcel.TextoANumero(s) is { } n && double.IsFinite(n) => new Leido(Clase.Numero, n, s.Trim()),
        _ => new Leido(Clase.Otro, 0, ConvExcel.Texto(v)),
    };

    /// <summary>Una medida o un momento: el numero, o null con el problema anotado.</summary>
    private static double? Medida(object? v, string que, List<string> problemas, bool positiva)
    {
        var x = Clasificar(v);

        switch (x.Clase)
        {
            case Clase.Vacio:
                problemas.Add("falta " + que);
                return null;
            case Clase.Otro:
                problemas.Add($"{que} no es un número (dice «{x.Texto}»)");
                return null;
            case Clase.Numero when positiva && !(x.Numero > 0):
                problemas.Add($"{que} debe ser mayor que cero (dice {x.Texto})");
                return null;
            default:
                return x.Numero;
        }
    }

    /// <summary>«Título» → «TITULO», «f'c» → «FC», «Diseño» → «DISENO»: sin acentos, espacios ni signos, en mayusculas.</summary>
    private static string Clave(string s)
    {
        var sb = new StringBuilder(s.Length);

        foreach (var ch in s.Normalize(NormalizationForm.FormD))
        {
            if (char.IsLetterOrDigit(ch))
            {
                sb.Append(char.ToUpperInvariant(ch));
            }
        }

        return sb.ToString();
    }

    private static bool MismaHoja(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    /// <summary>El azimut entre −180 y 180, como lo deja VistaDelDiagrama3D.</summary>
    internal static double Normalizar(double grados)
    {
        var a = grados % 360;
        return Math.Round(a <= -180 ? a + 360 : a > 180 ? a - 360 : a, 9);
    }

    private static string R(double? v) => v is { } x ? x.ToString("R", Inv) : "-";

    // ---------------------------------------------------------------- el cache de las superficies

    /// <summary>
    /// Las superficies ya armadas, por la firma de su seccion (las ultimas ocho), y para cada una las
    /// ultimas demandas que se le revisaron con las D/C de la hoja: girar no vuelve a calcular ni la
    /// superficie ni las D/C, y da el mismo diagrama. La vista de la hoja se arma fuera del hilo de la
    /// ventana; por eso el candado.
    /// </summary>
    private static class Superficies
    {
        private const int Capacidad = 8;

        private static readonly object Candado = new();
        private static readonly LinkedList<Entrada> Entradas = new();

        private sealed class Entrada
        {
            public required string Firma { get; init; }

            public required DiagramaDeInteraccion3D Base { get; init; }

            public string? ClaveDeDemandas { get; set; }

            public DiagramaDeInteraccion3D? ConDemandas { get; set; }
        }

        public static DiagramaDeInteraccion3D ConDemandas(string firma, Func<DiagramaDeInteraccion3D> armar, IReadOnlyList<DemandaDeInteraccion> demandas,
            IReadOnlyList<double?> relaciones)
        {
            Entrada? e;

            lock (Candado)
            {
                e = Entradas.FirstOrDefault(x => x.Firma == firma);

                if (e is not null)
                {
                    Entradas.Remove(e);
                    Entradas.AddFirst(e);
                }
            }

            if (e is null)
            {
                // Fuera del candado: es lo que tarda. Si dos hilos la arman a la vez, se queda una.
                var nueva = new Entrada { Firma = firma, Base = armar() };

                lock (Candado)
                {
                    e = Entradas.FirstOrDefault(x => x.Firma == firma);

                    if (e is null)
                    {
                        e = nueva;
                        Entradas.AddFirst(e);

                        while (Entradas.Count > Capacidad)
                        {
                            Entradas.RemoveLast();
                        }
                    }
                }
            }

            var clave = string.Join(";", demandas.Select((x, i) => x.Nombre + "\u0001" + R(x.Pu) + "," + R(x.Mux) + "," + R(x.Muy) + ","
                                                                   + R(i < relaciones.Count ? relaciones[i] : null)));

            lock (Candado)
            {
                if (e.ClaveDeDemandas == clave && e.ConDemandas is { } ya)
                {
                    return ya;
                }
            }

            // Las D/C de la hoja, si da alguna (DiagramaDeInteraccion3D.ConRelaciones): las demas, las del motor.
            var con = demandas.Count == 0 ? e.Base : e.Base.ConDemandas(demandas);

            if (relaciones.Any(x => x is not null))
            {
                con = con.ConRelaciones(relaciones);
            }

            lock (Candado)
            {
                e.ClaveDeDemandas = clave;
                e.ConDemandas = con;
            }

            return con;
        }
    }
}
