using System.Globalization;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Salida;

// ============================================================================
//  1.3 ANÁLISIS DE CARGAS CON EL LIBRO DE LAS NTC 2023 (RONDA 27): LAS TABLAS DE LA MEMORIA
//
//  «Que se vea en la memoria bien claro.» Con el libro nuevo (CargasNtc2023) la seccion no copia las hojas: CadLink
//  arma, por cada sistema que el proyecto tiene (¿Lo tiene el proyecto? = SI y con capas), el corte de sus capas
//  (figura numerada) y una tabla limpia, como las de la memoria modelo («Análisis de cargas de Entrepiso»:
//  Material | Espesor | Peso vol. | Carga, y el total), con lo que le faltaba a la memoria modelo para leerse sola:
//  la carga muerta adicional de 5.1.2 con su inciso, el peso propio que calcula ETABS, la carga viva del destino y
//  la carga de diseño. Al final, el RESUMEN (lo que va a ETABS y al diseño de las losas).
//
//  Las tablas son TablaMemoria (las mismas del Word y de la vista previa de las hojas): se parten en las hojas que
//  hagan falta y se escriben igual en los dos. Sin renglones vacios: solo las capas con material.
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>Las tablas de 1.3 con el libro de cargas de las NTC 2023 (ver el encabezado del archivo).</summary>
public static class CargasEnLaMemoria
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Las hojas que pinta CadLink (las demas, como MATERIALES, salen como siempre).</summary>
    public static bool LaPintaCadLink(string hoja) => Pintadas.Contains(hoja.Trim());

    private static readonly HashSet<string> Pintadas = new(StringComparer.OrdinalIgnoreCase)
    {
        CargasNtc2023.HojaDatos, CargasNtc2023.HojaLosas, CargasNtc2023.HojaMuros, CargasNtc2023.HojaEquipos, CargasNtc2023.HojaResumen,
    };

    public const string Letra = "Arial";

    public const double Tamano = 9.5;

    public const string ColorEncabezado = "D9E1F2";

    public const string ColorTotal = "DDEBF7";

    public const string ColorSeccion = "F2F2F2";

    public const string ColorRejilla = "A6A6A6";

    public const string Azul = "1F4E79";

    /// <summary>Como va cada renglon de una tabla.</summary>
    public enum Renglon
    {
        Encabezado,
        Normal,
        Subtotal,
        Seccion,
        Total,
    }

    /// <summary>
    /// Una tabla de la memoria: sus anchos (pt) y sus renglones; en los que traen menos celdas que columnas, la primera abarca las que
    /// faltan (la etiqueta de un total sobre Material, Espesor y Peso vol.). Los numeros van a la derecha, salvo en el encabezado.
    /// </summary>
    public static TablaMemoria Tabla(string hoja, IReadOnlyList<double> anchos, IEnumerable<(Renglon Tipo, IReadOnlyList<string> Celdas)> renglones)
    {
        ArgumentNullException.ThrowIfNull(anchos);
        ArgumentNullException.ThrowIfNull(renglones);
        var t = new TablaMemoria { Hoja = hoja };
        t.AnchosPt.AddRange(anchos);

        for (var c = 0; c < anchos.Count; c++)
        {
            t.ColumnasExcel.Add(c + 1);
        }

        var borde = new BordeExcel("thin", ColorRejilla);
        var n = 0;

        foreach (var (tipo, celdas) in renglones)
        {
            n++;
            var fila = new FilaTabla { AltoPt = tipo == Renglon.Encabezado ? 26 : 15.5 };
            var span = anchos.Count - celdas.Count + 1;
            var col = 1;

            for (var i = 0; i < celdas.Count; i++)
            {
                var abarca = i == 0 ? Math.Max(1, span) : 1;
                var numero = i > 0 && tipo != Renglon.Encabezado && tipo != Renglon.Seccion;
                var estilo = new EstiloCelda
                {
                    Fuente = Letra,
                    TamanoPt = Tamano,
                    Negrita = tipo is Renglon.Encabezado or Renglon.Subtotal or Renglon.Total,
                    Cursiva = tipo == Renglon.Seccion,
                    ColorTexto = tipo == Renglon.Total ? Azul : "000000",
                    Relleno = tipo switch
                    {
                        Renglon.Encabezado => ColorEncabezado,
                        Renglon.Total => ColorTotal,
                        Renglon.Seccion => ColorSeccion,
                        _ => null,
                    },
                    Izquierdo = borde,
                    Derecho = borde,
                    Arriba = borde,
                    Abajo = borde,
                    Horizontal = tipo == Renglon.Encabezado ? "center" : numero ? "right" : "left",
                    VerticalCelda = "center",
                    Ajustar = tipo == Renglon.Encabezado,
                    Sangria = numero || tipo == Renglon.Encabezado ? 0 : 1,
                };
                fila.Celdas.Add(new CeldaTabla
                {
                    Texto = celdas[i],
                    Estilo = estilo,
                    ColSpan = abarca,
                    Alineacion = estilo.Horizontal,
                    Derecho = borde,
                    Abajo = borde,
                    Fila = n,
                    Columna = col,
                });
                col += abarca;

                for (var k = 1; k < abarca; k++)
                {
                    fila.Celdas.Add(null);
                }
            }

            t.Filas.Add(fila);
            t.FilasExcel.Add(n);
        }

        return t;
    }

    private static string Kg(double v) => CargasNtc2023.Kg(v);

    /// <summary>La tabla de un sistema de piso: sus capas, la carga muerta, la carga viva y la de diseño.</summary>
    public static TablaMemoria DeLosa(SistemaDelLibroDeCargas s)
    {
        ArgumentNullException.ThrowIfNull(s);
        var r = new List<(Renglon, IReadOnlyList<string>)>
        {
            (Renglon.Encabezado, new[] { "Material", "Espesor (m)", "Peso vol. (kg/m³)", "Carga (kg/m²)" }),
        };

        foreach (var c in s.Capas)
        {
            r.Add((Renglon.Normal, new[]
            {
                c.Material + (c.PesoPropio ? " (peso propio)" : string.Empty),
                c.Espesor is > 0 ? CargasNtc2023.Metros(c.Espesor.Value) : string.Empty,
                c.PesoVolumetrico is > 0 ? CargasNtc2023.Entero(c.PesoVolumetrico.Value) : string.Empty,
                Kg(c.Carga),
            }));
        }

        r.Add((Renglon.Subtotal, new[] { "Peso de las capas, Σ", Kg(s.Suma) }));

        foreach (var x in s.Extras)
        {
            r.Add((Renglon.Normal, new[] { x.Nota.Length > 0 ? $"{x.Texto} ({x.Nota})" : x.Texto, Kg(x.Carga) }));
        }

        r.Add((Renglon.Total, new[] { s.PesoPropio > 0 ? "CARGA MUERTA TOTAL, CM" : "CARGA MUERTA, CM", Kg(s.CM) }));

        if (s.PesoPropio > 0)
        {
            r.Add((Renglon.Normal, new[] { "Peso propio de la losa (lo calcula ETABS)", Kg(s.PesoPropio) }));
            r.Add((Renglon.Total, new[] { "CARGA MUERTA SIN EL PESO PROPIO (ETABS y diseño de losas)", Kg(s.SinPesoPropio) }));
        }

        r.Add((Renglon.Seccion, new[] { $"Carga viva (NTC-CyA 2023, tabla 6.1.1): {s.Destino}" }));
        r.Add((Renglon.Total, new[] { "Carga viva máxima, Wm", Kg(s.Wm) }));
        r.Add((Renglon.Normal, new[] { "Carga viva instantánea, Wa", Kg(s.Wa) }));
        r.Add((Renglon.Normal, new[] { "Carga viva media, W", Kg(s.W) }));
        r.Add((Renglon.Seccion, new[] { "Cargas para el diseño (NTC-CyA 2023, 3.4)" }));
        r.Add((Renglon.Normal, new[] { "Carga de servicio, CM + Wm", Kg(s.CM + s.Wm) }));
        r.Add((Renglon.Total, new[] { $"Carga de diseño, wu = {F(s.Factores.Cm)} CM + {F(s.Factores.Cv)} Wm", Kg(s.Wu) }));
        r.Add((Renglon.Normal, new[] { $"Carga de diseño con sismo, {F(s.Factores.Acc)} (CM + Wa)", Kg(s.ConSismo) }));
        return Tabla(CargasNtc2023.HojaLosas, AnchosDeCapas, r);
    }

    /// <summary>La tabla de un muro: sus capas, su peso por m² y su carga lineal.</summary>
    public static TablaMemoria DeMuro(SistemaDelLibroDeCargas s)
    {
        ArgumentNullException.ThrowIfNull(s);
        var r = new List<(Renglon, IReadOnlyList<string>)>
        {
            (Renglon.Encabezado, new[] { "Material", "Espesor (m)", "Peso vol. (kg/m³)", "Carga (kg/m²)" }),
        };

        foreach (var c in s.Capas)
        {
            r.Add((Renglon.Normal, new[]
            {
                c.Material,
                c.Espesor is > 0 ? CargasNtc2023.Metros(c.Espesor.Value) : string.Empty,
                c.PesoVolumetrico is > 0 ? CargasNtc2023.Entero(c.PesoVolumetrico.Value) : string.Empty,
                Kg(c.Carga),
            }));
        }

        r.Add((Renglon.Total, new[] { "Peso del muro por m², w (kg/m²)", Kg(s.CM) }));
        r.Add((Renglon.Normal, new[] { "Espesor del muro con sus aplanados, t (m)", CargasNtc2023.Metros(s.Espesor) }));
        r.Add((Renglon.Normal, new[] { "Altura del muro, h (m)", s.Altura.ToString("0.00", Inv) }));
        r.Add((Renglon.Total, new[] { "Carga lineal del muro, w·h (kg/m)", Kg(s.CargaLineal) }));
        return Tabla(CargasNtc2023.HojaMuros, AnchosDeCapas, r);
    }

    /// <summary>Los anchos de las tablas de capas, pt (como la memoria modelo: el material ancho y tres columnas de numeros).</summary>
    public static readonly IReadOnlyList<double> AnchosDeCapas = new[] { 228.0, 66, 76, 76 };

    /// <summary>Los tinacos y equipos que hay (cantidad mayor que cero).</summary>
    public static TablaMemoria? DeEquipos(CargasDelLibro c)
    {
        ArgumentNullException.ThrowIfNull(c);
        var hay = c.Equipos.Where(e => e.TieneAlgo).ToList();

        if (hay.Count == 0)
        {
            return null;
        }

        var r = new List<(Renglon, IReadOnlyList<string>)>
        {
            (Renglon.Encabezado, new[] { "Equipo", "Cantidad", "Peso c/u, lleno (kg)", "Peso total (kg)", "Área de apoyo (m²)", "Carga por área (kg/m²)" }),
        };
        r.AddRange(hay.Select(e => (Renglon.Normal, (IReadOnlyList<string>)new[]
        {
            e.Nombre, e.Cantidad.ToString("0.##", Inv), CargasNtc2023.Entero(e.PesoCadaUno), CargasNtc2023.Entero(e.PesoTotal), e.Area.ToString("0.00", Inv), Kg(e.CargaPorArea),
        })));
        return Tabla(CargasNtc2023.HojaEquipos, new[] { 170.0, 52, 62, 62, 62, 70 }, r);
    }

    /// <summary>El resumen de los sistemas de piso que salen en la memoria: lo que va a ETABS y al diseño de las losas.</summary>
    public static TablaMemoria? ResumenDeLosas(CargasDelLibro c)
    {
        ArgumentNullException.ThrowIfNull(c);
        var losas = c.Losas.Where(s => s.EnLaMemoria).ToList();

        if (losas.Count == 0)
        {
            return null;
        }

        var r = new List<(Renglon, IReadOnlyList<string>)>
        {
            (Renglon.Encabezado, new[] { "Sistema", "CM total", "CM sin peso propio (ETABS y losas)", "CV máx, Wm", "CV media, W", "CV inst., Wa", "wu (diseño)" }),
        };
        r.AddRange(losas.Select(s => (Renglon.Normal, (IReadOnlyList<string>)new[]
        {
            s.Nombre, Kg(s.CM), Kg(s.SinPesoPropio), Kg(s.Wm), Kg(s.W), Kg(s.Wa), Kg(s.Wu),
        })));
        return Tabla(CargasNtc2023.HojaResumen, new[] { 168.0, 52, 72, 52, 54, 50, 54 }, r);
    }

    /// <summary>El resumen de los muros que salen en la memoria.</summary>
    public static TablaMemoria? ResumenDeMuros(CargasDelLibro c)
    {
        ArgumentNullException.ThrowIfNull(c);
        var muros = c.Muros.Where(s => s.EnLaMemoria).ToList();

        if (muros.Count == 0)
        {
            return null;
        }

        var r = new List<(Renglon, IReadOnlyList<string>)>
        {
            (Renglon.Encabezado, new[] { "Muro", "Espesor (m)", "Peso (kg/m²)", "Altura (m)", "Carga lineal (kg/m)" }),
        };
        r.AddRange(muros.Select(s => (Renglon.Normal, (IReadOnlyList<string>)new[]
        {
            s.Nombre, CargasNtc2023.Metros(s.Espesor), Kg(s.CM), s.Altura.ToString("0.00", Inv), Kg(s.CargaLineal),
        })));
        return Tabla(CargasNtc2023.HojaResumen, new[] { 190.0, 66, 70, 62, 80 }, r);
    }

    /// <summary>Los datos del proyecto (la hoja DATOS, si se pidio): el grupo, los factores de carga y la carga muerta adicional.</summary>
    public static TablaMemoria DeDatos(CargasDelLibro c)
    {
        ArgumentNullException.ThrowIfNull(c);
        var r = new List<(Renglon, IReadOnlyList<string>)>
        {
            (Renglon.Encabezado, new[] { "Dato", "Valor" }),
            (Renglon.Normal, new[] { "Grupo de la construcción", c.Grupo }),
            (Renglon.Normal, new[] { "Factor de carga de la carga muerta, FcM (NTC-CyA 2023, 3.4)", F(c.Factores.Cm) }),
            (Renglon.Normal, new[] { "Factor de carga de la carga viva, FcV (NTC-CyA 2023, 3.4)", F(c.Factores.Cv) }),
            (Renglon.Normal, new[] { "Factor de carga con sismo o viento (NTC-CyA 2023, 3.4)", F(c.Factores.Acc) }),
            (Renglon.Normal, new[] { "Carga muerta adicional, losa colada en el lugar (5.1.2), kg/m²", Kg(c.AdicionalLosa) }),
            (Renglon.Normal, new[] { "Carga muerta adicional, capa de mortero (5.1.2), kg/m²", Kg(c.AdicionalMortero) }),
        };
        return Tabla(CargasNtc2023.HojaDatos, new[] { 330.0, 90 }, r);
    }

    private static string F(double v) => v.ToString("0.0#", Inv);

    /// <summary>Lo que mide un renglon de las tablas de capas en la hoja (medido en la vista previa: 336 pt las 21 de la losa de entrepiso), pt.</summary>
    public const double RenglonDeTablaPt = 16;

    /// <summary>
    /// Lo mas alto que va el corte de un sistema para que su subtitulo (30 pt), el corte con su pie (DosPorHoja) y su tabla de «filas»
    /// renglones quepan en una hoja (ArmadorMemoria.AltoUtilPt), sin bajar de 120 pt.
    /// </summary>
    public static double AltoDelCorte(string pie, int filas) =>
        Math.Max(120, ArmadorMemoria.AltoUtilPt - DosPorHoja.HolguraPt - 30 - DosPorHoja.FijoPorFiguraPt - (DosPorHoja.Renglones(pie) * DosPorHoja.RenglonDelPiePt)
                      - ((filas + 1) * RenglonDeTablaPt) - 20);

    /// <summary>El pie del corte de un sistema.</summary>
    public static string Pie(SistemaDelLibroDeCargas s) =>
        s.Tipo == TipoDeSistema.Muro ? $"{s.Nombre}: capas del muro y su carga" : $"{s.Nombre}: capas de la losa y sus cargas";

    /// <summary>El subtitulo de un sistema, como en la memoria modelo («Análisis de cargas de Entrepiso.»).</summary>
    public static string Subtitulo(SistemaDelLibroDeCargas s) => $"Análisis de cargas: {s.Nombre}";
}
