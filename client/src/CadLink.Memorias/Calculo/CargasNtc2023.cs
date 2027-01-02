using System.Globalization;
using System.Text;
using CadLink.Diseno.Graficos;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Calculo;

// ============================================================================
//  EL LIBRO DE CARGAS DE LAS NTC 2023 (RONDA 27): LEERLO POR SUS NOMBRES Y DIBUJAR LAS CAPAS
//
//  «Rediséñame por completo el análisis de carga tanto para CadLink como para Excel, siento que no es tan
//  sencillo de entender, crea uno desde 0 para ambos y que se vea en la memoria bien claro.» El libro nuevo,
//  «2. ANALISIS DE CARGAS - NTC 2023.xlsx», lo escribe tools/hojas_ntc/analisis_cargas.py. Sus hojas: DATOS,
//  LOSAS (un bloque por sistema de piso), MUROS, EQUIPOS, RESUMEN y MATERIALES.
//
//  Aqui no se busca nada por renglon: todo sale de los NOMBRES DEFINIDOS del libro, que no cambian aunque el
//  libro cambie de forma. Los de los otros programas (los lee el diseño de la losa) estan en RESUMEN:
//    CM_k, CMT_k, PP_k, CVMAX_k, CVINST_k, CVMED_k, WU_k y NOMBRE_k    k = ENTREPISO, BANOS, ESCALERA, AZOTEA, AZOTEA_TINACO,
//                                                                      VIGUETA, LOSACERO
//    (CM_k es la carga muerta SIN el peso propio de la losa, en kg/m²: el contrato de SistemasDeCargas, que lee el diseño
//    de las losas desde ETABS; CMT_k es la total, con el peso propio PP_k)
//    PESO_m, ALTURA_m, CARGA_m y NOMBRE_m                               m = MURO1, MURO2
//    P_e, W_e y NOMBRE_e                                                e = EQUIPO1 a EQUIPO4
//  y los de cada bloque, para leer sus capas: TITULO_k, BLQ_NOMBRE_k, DESTINO_k, CAPAS_k, SUMA_k, EQUIPO_k y ADIC_k.
//  CARGAS_NTC2023 marca el libro.
//
//  Con eso:
//    - la vista de la hoja (AppDeHoja) pone el dibujo de las capas de cada sistema en su tarjeta (CapasApp);
//    - la memoria (ArmadorMemoria.Cargas.cs) pone, por sistema, el dibujo y su tabla, y al final el resumen.
//  El dibujo (Dibujo) es un corte: las capas con su espesor a escala (las muy delgadas con un alto minimo), su
//  rotulo a la derecha (material, espesor, peso volumetrico y carga), las cargas por area sin espesor como
//  renglones punteados, y arriba la carga viva. El muro va de lado: sus capas de una cara a la otra, con su altura.
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>Una capa de un sistema: el material, su espesor (m), su peso volumetrico (kg/m³), su carga (kg/m²) y si es el peso propio.</summary>
public sealed record CapaDeCarga(string Material, double? Espesor, double? PesoVolumetrico, double Carga, bool PesoPropio);

/// <summary>Un renglon de carga aparte de las capas (el tinaco de la losa, la adicional de 5.1.2): texto, carga (kg/m²) y nota.</summary>
public sealed record RenglonDeCarga(string Texto, double Carga, string Nota);

public enum TipoDeSistema
{
    Losa,
    Muro,
}

/// <summary>Un sistema del libro de cargas (un bloque de LOSAS o de MUROS), con lo que calculo el libro.</summary>
public sealed record SistemaDelLibroDeCargas(string Clave, TipoDeSistema Tipo, string Hoja, int FilaTitulo, string Titulo, string Nombre, string Destino,
    IReadOnlyList<CapaDeCarga> Capas, IReadOnlyList<RenglonDeCarga> Extras)
{
    /// <summary>Σ de las capas, kg/m².</summary>
    public double Suma { get; init; }

    /// <summary>La carga muerta total (en un muro, su peso por m²), kg/m².</summary>
    public double CM { get; init; }

    public double PesoPropio { get; init; }

    /// <summary>La carga muerta sin el peso propio (PERMANENTE en ETABS), kg/m².</summary>
    public double SinPesoPropio { get; init; }

    public double Wm { get; init; }

    public double Wa { get; init; }

    public double W { get; init; }

    public double Wu { get; init; }

    /// <summary>Fc·(CM + Wa), la carga de diseño con sismo, kg/m².</summary>
    public double ConSismo { get; init; }

    /// <summary>Los factores de carga de DATOS (FcM, FcV y el de las accidentales).</summary>
    public (double Cm, double Cv, double Acc) Factores { get; init; } = (1.3, 1.5, 1.1);

    /// <summary>Muro: su altura (m) y su carga lineal (kg/m).</summary>
    public double Altura { get; init; }

    public double CargaLineal { get; init; }

    /// <summary>El espesor de las capas que lo tienen, m.</summary>
    public double Espesor => Capas.Sum(c => c.Espesor ?? 0);

    /// <summary>«¿Lo tiene el proyecto?» = SI (USAR_k): sale en la memoria.</summary>
    public bool Usar { get; init; } = true;

    /// <summary>Tiene al menos una capa con material: sale en la vista (y en la memoria, si el proyecto lo tiene).</summary>
    public bool TieneAlgo => Capas.Count > 0;

    /// <summary>Sale en la memoria: el proyecto lo tiene y tiene capas.</summary>
    public bool EnLaMemoria => Usar && TieneAlgo;

    /// <summary>El titulo sin su numero («LOSA DE ENTREPISO»).</summary>
    public string TituloSinNumero => System.Text.RegularExpressions.Regex.Replace(Titulo, @"^\s*\d+\.\s*", string.Empty);

    /// <summary>Lo que cambia el dibujo.</summary>
    public string Huella => string.Join("|", new[] { Clave, Titulo, Nombre, Destino, N(Wm), N(CM), N(Altura), N(CargaLineal) }
        .Concat(Capas.Select(c => $"{c.Material}:{N(c.Espesor ?? -1)}:{N(c.PesoVolumetrico ?? -1)}:{N(c.Carga)}:{c.PesoPropio}"))
        .Concat(Extras.Select(x => $"{x.Texto}:{N(x.Carga)}")));

    private static string N(double v) => v.ToString("R", CultureInfo.InvariantCulture);
}

/// <summary>Un tinaco o equipo de la hoja EQUIPOS.</summary>
public sealed record EquipoDeCarga(string Clave, string Nombre, double Cantidad, double PesoCadaUno, double PesoTotal, double Area, double CargaPorArea)
{
    public bool TieneAlgo => Nombre.Trim().Length > 0 && Cantidad > 0;
}

/// <summary>Lo que se lee del libro de cargas de las NTC 2023.</summary>
public sealed record CargasDelLibro(IReadOnlyList<SistemaDelLibroDeCargas> Losas, IReadOnlyList<SistemaDelLibroDeCargas> Muros, IReadOnlyList<EquipoDeCarga> Equipos,
    string Proyecto, string Grupo, (double Cm, double Cv, double Acc) Factores, double AdicionalLosa, double AdicionalMortero)
{
    public IEnumerable<SistemaDelLibroDeCargas> Sistemas => Enumerable.Concat(Losas, Muros);
}

/// <summary>El dibujo de las capas de un sistema en la vista de la hoja: va en la tarjeta de su bloque.</summary>
public sealed record CapasApp(string Clave, int Fila, Escena2D Escena, string Huella);

/// <summary>El libro de cargas de las NTC 2023 (ver el encabezado del archivo).</summary>
public static class CargasNtc2023
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>El nombre que marca el libro.</summary>
    public const string Marca = "CARGAS_NTC2023";

    /// <summary>El archivo en Plantillas/Hojas.</summary>
    public const string Archivo = "2. ANALISIS DE CARGAS - NTC 2023.xlsx";

    public const string HojaDatos = "DATOS";
    public const string HojaLosas = "LOSAS";
    public const string HojaMuros = "MUROS";
    public const string HojaEquipos = "EQUIPOS";
    public const string HojaResumen = "RESUMEN";
    public const string HojaMateriales = "MATERIALES";

    /// <summary>Las claves de los sistemas de piso (el sufijo de sus nombres: CM_ENTREPISO...).</summary>
    public static readonly IReadOnlyList<string> ClavesDeLosas = new[] { "ENTREPISO", "BANOS", "ESCALERA", "AZOTEA", "AZOTEA_TINACO", "VIGUETA", "LOSACERO" };

    public static readonly IReadOnlyList<string> ClavesDeMuros = new[] { "MURO1", "MURO2" };

    public static readonly IReadOnlyList<string> ClavesDeEquipos = new[] { "EQUIPO1", "EQUIPO2", "EQUIPO3", "EQUIPO4" };

    /// <summary>Los prefijos de los nombres de RESUMEN de cada sistema de piso, con lo que son (kg/m²).</summary>
    public static readonly IReadOnlyList<(string Prefijo, string Que)> NombresDeLosas = new[]
    {
        ("CMT", "carga muerta total, con el peso propio"),
        ("PP", "peso propio de la losa (lo calcula ETABS)"),
        ("CM", "carga muerta sin el peso propio (ETABS y el diseño de las losas)"),
        ("CVMAX", "carga viva máxima, Wm"),
        ("CVINST", "carga viva instantánea, Wa"),
        ("CVMED", "carga viva media, W"),
        ("WU", "carga de diseño, wu = FcM·CM + FcV·Wm"),
    };

    /// <summary>¿Es el libro de cargas de las NTC 2023? (por su nombre CARGAS_NTC2023).</summary>
    public static bool EsLibro(LibroCalculo calc) => calc.RangoDelNombre(Marca) is not null;

    public static bool EsLibro(LibroConFormato libro) => libro.Nombres.ContainsKey(Marca);

    /// <summary>Lo que dice el libro (null si no es el libro de cargas de las NTC 2023).</summary>
    public static CargasDelLibro? Leer(LibroCalculo calc)
    {
        ArgumentNullException.ThrowIfNull(calc);

        if (!EsLibro(calc))
        {
            return null;
        }

        var factores = (Num(calc, "FC_CM", 1.3), Num(calc, "FC_CV", 1.5), Num(calc, "FC_ACC", 1.1));
        var losas = ClavesDeLosas.Select(k => Losa(calc, k, factores)).OfType<SistemaDelLibroDeCargas>().ToList();
        var muros = ClavesDeMuros.Select(k => Muro(calc, k)).OfType<SistemaDelLibroDeCargas>().ToList();
        var equipos = new List<EquipoDeCarga>();

        if (calc.RangoDelNombre("EQ_TABLA") is { } eq)
        {
            for (var f = eq.Rango.Fila1; f <= eq.Rango.Fila2; f++)
            {
                var c = eq.Rango.Columna1;
                equipos.Add(new EquipoDeCarga(TextoDe(calc.Valor(eq.Hoja, f, c)).Replace(" ", string.Empty, StringComparison.Ordinal),
                    TextoDe(calc.Valor(eq.Hoja, f, c + 1)), Numero(calc.Valor(eq.Hoja, f, c + 2)), Numero(calc.Valor(eq.Hoja, f, c + 3)),
                    Numero(calc.Valor(eq.Hoja, f, c + 4)), Numero(calc.Valor(eq.Hoja, f, c + 5)), Numero(calc.Valor(eq.Hoja, f, c + 6))));
            }
        }

        return new CargasDelLibro(losas, muros, equipos, Txt(calc, "PROYECTO"), Txt(calc, "GRUPO"), factores,
            Num(calc, "ADIC_LOSA", 0), Num(calc, "ADIC_MORTERO", 0));
    }

    private static SistemaDelLibroDeCargas? Losa(LibroCalculo calc, string k, (double, double, double) factores)
    {
        if (calc.RangoDelNombre("CAPAS_" + k) is not { } capas || calc.RangoDelNombre("TITULO_" + k) is not { } titulo)
        {
            return null;
        }

        var extras = new List<RenglonDeCarga>();

        // El tinaco o equipo: B la etiqueta, C la clave (NINGUNO), E la carga, G de que equipo es.
        if (calc.RangoDelNombre("EQUIPO_" + k) is { } eq)
        {
            var (h, r) = eq;
            var cual = TextoDe(calc.Valor(h, r.Fila1, r.Columna1 + 1));
            var carga = Numero(calc.Valor(h, r.Fila1, r.Columna1 + 3));

            if (cual.Length > 0 && !cual.Equals("NINGUNO", StringComparison.OrdinalIgnoreCase))
            {
                var nota = TextoDe(calc.Valor(h, r.Fila1, r.Columna2));
                var nombre = nota.Split(':')[0].Trim();
                extras.Add(new RenglonDeCarga(nombre.Length > 0 ? nombre : cual, carga, "Peso total / área de apoyo (hoja EQUIPOS)"));
            }
        }

        // La carga muerta adicional de 5.1.2: B la etiqueta, E la carga (las que valen 0 no salen).
        if (calc.RangoDelNombre("ADIC_" + k) is { } ad)
        {
            for (var f = ad.Rango.Fila1; f <= ad.Rango.Fila2; f++)
            {
                var carga = Numero(calc.Valor(ad.Hoja, f, ad.Rango.Columna2));

                if (carga != 0)
                {
                    var texto = TextoDe(calc.Valor(ad.Hoja, f, ad.Rango.Columna1)).TrimEnd('=', ' ').Replace(" (5.1.2)", string.Empty, StringComparison.Ordinal);
                    extras.Add(new RenglonDeCarga(texto.Replace("Adicional:", "Carga muerta adicional:", StringComparison.Ordinal), carga, "NTC-CyA 2023, 5.1.2"));
                }
            }
        }

        return new SistemaDelLibroDeCargas(k, TipoDeSistema.Losa, capas.Hoja, titulo.Rango.Fila1, TextoDe(calc.Valor(titulo.Hoja, titulo.Rango.Fila1, titulo.Rango.Columna1)),
            Txt(calc, "BLQ_NOMBRE_" + k), Txt(calc, "DESTINO_" + k), Capas(calc, capas.Hoja, capas.Rango, conPesoPropio: true), extras)
        {
            Suma = Num(calc, "SUMA_" + k, 0),
            CM = Num(calc, "CMT_" + k, 0),
            PesoPropio = Num(calc, "PP_" + k, 0),
            SinPesoPropio = Num(calc, "CM_" + k, 0),
            Wm = Num(calc, "CVMAX_" + k, 0),
            Wa = Num(calc, "CVINST_" + k, 0),
            W = Num(calc, "CVMED_" + k, 0),
            Wu = Num(calc, "WU_" + k, 0),
            ConSismo = factores.Item3 * (Num(calc, "CMT_" + k, 0) + Num(calc, "CVINST_" + k, 0)),
            Factores = factores,
            Usar = Usa(calc, k),
        };
    }

    private static SistemaDelLibroDeCargas? Muro(LibroCalculo calc, string k)
    {
        if (calc.RangoDelNombre("CAPAS_" + k) is not { } capas || calc.RangoDelNombre("TITULO_" + k) is not { } titulo)
        {
            return null;
        }

        var peso = Num(calc, "PESO_" + k, 0);
        return new SistemaDelLibroDeCargas(k, TipoDeSistema.Muro, capas.Hoja, titulo.Rango.Fila1, TextoDe(calc.Valor(titulo.Hoja, titulo.Rango.Fila1, titulo.Rango.Columna1)),
            Txt(calc, "BLQ_NOMBRE_" + k), string.Empty, Capas(calc, capas.Hoja, capas.Rango, conPesoPropio: false), Array.Empty<RenglonDeCarga>())
        {
            Suma = peso,
            CM = peso,
            SinPesoPropio = peso,
            Altura = Num(calc, "ALTURA_" + k, 0),
            CargaLineal = Num(calc, "CARGA_" + k, 0),
            Usar = Usa(calc, k),
        };
    }

    /// <summary>Las capas con material del rango (Material, Espesor, Peso vol., Carga y, en las losas, Peso propio).</summary>
    private static List<CapaDeCarga> Capas(LibroCalculo calc, string hoja, RangoCeldas r, bool conPesoPropio)
    {
        var res = new List<CapaDeCarga>();

        for (var f = r.Fila1; f <= r.Fila2; f++)
        {
            var c = r.Columna1;
            var material = TextoDe(calc.Valor(hoja, f, c));

            if (material.Length == 0)
            {
                continue;
            }

            res.Add(new CapaDeCarga(material, NumeroONada(calc.Valor(hoja, f, c + 1)), NumeroONada(calc.Valor(hoja, f, c + 2)),
                Numero(calc.Valor(hoja, f, c + 3)), conPesoPropio && TextoDe(calc.Valor(hoja, f, c + 4)).Equals("SI", StringComparison.OrdinalIgnoreCase)));
        }

        return res;
    }

    private static bool Usa(LibroCalculo calc, string k) => !Txt(calc, "USAR_" + k).Equals("NO", StringComparison.OrdinalIgnoreCase);

    private static double Num(LibroCalculo calc, string nombre, double siNo) =>
        calc.RangoDelNombre(nombre) is { } r ? NumeroONada(calc.Valor(r.Hoja, r.Rango.Fila1, r.Rango.Columna1)) ?? siNo : siNo;

    private static string Txt(LibroCalculo calc, string nombre) =>
        calc.RangoDelNombre(nombre) is { } r ? TextoDe(calc.Valor(r.Hoja, r.Rango.Fila1, r.Rango.Columna1)) : string.Empty;

    private static double Numero(object? v) => NumeroONada(v) ?? 0;

    private static double? NumeroONada(object? v) => v switch
    {
        double d when double.IsFinite(d) => d,
        bool b => b ? 1 : 0,
        string s when double.TryParse(s.Trim(), NumberStyles.Float, Inv, out var d) => d,
        _ => null,
    };

    private static string TextoDe(object? v) => v switch
    {
        null or ErrorExcel => string.Empty,
        double d => d.ToString("0.###", Inv),
        _ => (Convert.ToString(v, Inv) ?? string.Empty).Trim(),
    };

    // ------------------------------------------------------------------ los numeros como en la hoja

    /// <summary>«2,600», «52.00», «0.015»: como los formatos de la hoja.</summary>
    public static string Kg(double v) => v.ToString("#,##0.00", Inv);

    public static string Entero(double v) => v.ToString("#,##0", Inv);

    public static string Metros(double v) => v.ToString("0.000", Inv);

    // ------------------------------------------------------------------ la vista de la hoja

    /// <summary>
    /// Los dibujos de las capas de los sistemas de una hoja (LOSAS o MUROS) del libro de cargas, cada uno con el renglon del titulo de su
    /// bloque; vacio en las demas hojas y en los demas libros.
    /// </summary>
    public static IReadOnlyList<CapasApp> DeLaHoja(LibroCalculo calc, string hoja)
    {
        ArgumentNullException.ThrowIfNull(calc);

        if (!(string.Equals(hoja, HojaLosas, StringComparison.OrdinalIgnoreCase) || string.Equals(hoja, HojaMuros, StringComparison.OrdinalIgnoreCase))
            || Leer(calc) is not { } cargas)
        {
            return Array.Empty<CapasApp>();
        }

        return cargas.Sistemas.Where(s => s.TieneAlgo && string.Equals(s.Hoja, hoja, StringComparison.OrdinalIgnoreCase))
            .Select(s => new CapasApp(s.Clave, s.FilaTitulo, Dibujo(s), s.Huella)).ToList();
    }

    /// <summary>Los renglones de cada tarjeta que son totales (en el libro, con el relleno azul claro): la pagina los resalta.</summary>
    private static readonly string[] Totales =
    {
        "CARGA MUERTA TOTAL", "CARGA MUERTA SIN EL PESO PROPIO", "Carga viva máxima, Wm", "Carga de diseño, wu", "Peso del muro por m²", "Carga lineal del muro",
    };

    /// <summary>¿Es uno de los totales de una tarjeta del libro de cargas?</summary>
    public static bool EsTotal(string etiqueta) => Totales.Any(t => etiqueta.StartsWith(t, StringComparison.Ordinal));

    /// <summary>
    /// Pone cada dibujo en la tarjeta de su bloque (la que empieza en el renglon de su titulo), antes de su tabla de capas, y marca los
    /// totales de la tarjeta (RenglonApp.Total) para que la pagina los resalte.
    /// </summary>
    internal static void Poner(List<BloqueApp> bloques, IReadOnlyList<CapasApp> capas)
    {
        foreach (var c in capas)
        {
            var destino = bloques.FirstOrDefault(b => b.Fila == c.Fila) ?? bloques.LastOrDefault(b => b.Fila <= c.Fila);

            if (destino is null)
            {
                continue;
            }

            var i = destino.Partes.FindIndex(p => p is TablaApp);
            destino.Partes.Insert(i < 0 ? 0 : i, c);

            for (var k = 0; k < destino.Partes.Count; k++)
            {
                if (destino.Partes[k] is RenglonApp r && EsTotal(r.Etiqueta))
                {
                    destino.Partes[k] = r with { Total = true };
                }
            }
        }
    }

    // ------------------------------------------------------------------ el dibujo

    private static readonly Color32 Tinta = Color32.DeHex("#1F2937");
    private static readonly Color32 Gris = Color32.DeHex("#6B7280");
    private static readonly Color32 Azul = Color32.DeHex("#1F4E79");
    private static readonly Color32 Rojo = Color32.DeHex("#C00000");

    /// <summary>El color de una capa por su material (el concreto del peso propio en gris).</summary>
    public static Color32 ColorDe(CapaDeCarga c)
    {
        var m = Sin(c.Material);

        if (c.PesoPropio)
        {
            return Color32.DeHex("#A6A6A6");
        }

        return m switch
        {
            _ when m.Contains("IMPERMEAB") => Color32.DeHex("#3F3F46"),
            _ when m.Contains("LOSETA") || m.Contains("AZULEJO") || m.Contains("MOSAICO") || m.Contains("MARMOL") || m.Contains("TERRAZO") || m.Contains("PISO")
                => Color32.DeHex("#E8A87C"),
            _ when m.Contains("YESO") || m.Contains("PLAFON") || m.Contains("TABLAROCA") || m.Contains("DUROCK") => Color32.DeHex("#F5F5F4"),
            _ when m.Contains("TABIQUE") || m.Contains("LADRILLO") || m.Contains("BOVEDA") => Color32.DeHex("#C2410C"),
            _ when m.Contains("BLOQUE") || m.Contains("BLOCK") => Color32.DeHex("#9CA3AF"),
            _ when m.Contains("RELLENO") || m.Contains("TEZONTLE") || m.Contains("TEPETZIL") || m.Contains("TEPEZIL") || m.Contains("ARENA") || m.Contains("TIERRA")
                => Color32.DeHex("#D6B67A"),
            _ when m.Contains("CONCRETO") || m.Contains("FIRME") || m.Contains("ESCALON") || m.Contains("PENDIENTE") => Color32.DeHex("#CBD5E1"),
            _ when m.Contains("MORTERO") || m.Contains("JUNTA") || m.Contains("APLANADO") || m.Contains("ENTORTADO") => Color32.DeHex("#E7E0D0"),
            _ => Color32.DeHex("#DBEAFE"),
        };
    }

    private static string Sin(string s)
    {
        var d = s.Normalize(NormalizationForm.FormD);
        var sb = new System.Text.StringBuilder(d.Length);

        foreach (var ch in d)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(char.ToUpperInvariant(ch));
            }
        }

        return sb.ToString();
    }

    /// <summary>El rotulo de una capa: «Loseta · 2.0 cm × 2,600 kg/m³ = 52.00 kg/m²» (o sin espesor: «Instalaciones · 20.00 kg/m²»).</summary>
    public static string Rotulo(CapaDeCarga c) =>
        c.Espesor is > 0 && c.PesoVolumetrico is > 0
            ? $"{c.Material} · {(c.Espesor.Value * 100).ToString("0.0#", Inv)} cm × {Entero(c.PesoVolumetrico.Value)} kg/m³ = {Kg(c.Carga)} kg/m²"
            : $"{c.Material} · {Kg(c.Carga)} kg/m²";

    /// <summary>El corte de un sistema (ver el encabezado del archivo).</summary>
    /// <summary>
    /// El corte de un sistema. «compacto» (la memoria): las capas mas bajas y sin los renglones de la carga muerta debajo (los dice la
    /// tabla que va junto), para que el corte, su pie y la tabla quepan en una hoja con letra legible.
    /// </summary>
    public static Escena2D Dibujo(SistemaDelLibroDeCargas s, bool compacto = false)
    {
        ArgumentNullException.ThrowIfNull(s);
        return s.Tipo == TipoDeSistema.Muro ? DibujoDeMuro(s) : DibujoDeLosa(s, compacto);
    }

    private const double Letra = 11;
    private const double Margen = 14;

    private static Escena2D DibujoDeLosa(SistemaDelLibroDeCargas s, bool compacto)
    {
        // Las capas a escala: el espesor total entre 110 y 170 px (compacto, la mitad), y ninguna de menos de 12 px (10); las que no
        // tienen espesor, 9 px punteadas.
        var total = s.Capas.Sum(c => c.Espesor ?? 0);
        var k = total > 0 ? Math.Clamp((compacto ? 80 : 150) / total, compacto ? 160 : 250, compacto ? 500 : 900) : (compacto ? 500 : 900);
        var altos = s.Capas.Select(c => c.Espesor is > 0 ? Math.Max(compacto ? 10 : 12, c.Espesor.Value * k) : 9).ToList();
        var rotulos = s.Capas.Select(Rotulo).ToList();
        const double x0 = Margen;
        const double ancho = 230;
        var xr = x0 + ancho + 46;
        var anchoRotulo = rotulos.Select(r => MedidasDeTexto.Ancho(r, Letra)).DefaultIfEmpty(100).Max();
        var arriba = 46.0;
        var sep = Letra * 1.55;

        // Los rotulos van uno debajo de otro (cada uno a la altura de su capa o, si no cabe, despues del anterior).
        var centros = new List<double>();
        var y = arriba;

        for (var i = 0; i < altos.Count; i++)
        {
            centros.Add(y + (altos[i] / 2));
            y += altos[i];
        }

        var fondo = y;
        var yr = new double[centros.Count];

        for (var i = 0; i < centros.Count; i++)
        {
            yr[i] = i == 0 ? Math.Max(centros[i], arriba + (sep / 2)) : Math.Max(centros[i], yr[i - 1] + sep);
        }

        var bajo = Math.Max(fondo, yr.Length > 0 ? yr[^1] + (sep / 2) : fondo);
        var renglonesAbajo = compacto ? 1 : 2 + s.Extras.Count;
        var alto = bajo + 14 + (renglonesAbajo * sep) + Margen;
        var e = new Escena2D(Math.Ceiling(xr + anchoRotulo + Margen), Math.Ceiling(alto));

        // La carga viva, arriba: flechas sobre la losa.
        var textoCv = s.Destino.Length > 0 ? $"Carga viva: Wm = {Kg(s.Wm)} kg/m² · Wa = {Kg(s.Wa)} kg/m² ({s.Destino})" : $"Carga viva: Wm = {Kg(s.Wm)} kg/m²";
        e.Primitivas.Add(new Texto(new Punto2D(x0, 4), textoCv, Rojo, Letra, Negrita: true) { Capa = "rotulos" });

        for (var i = 0; i < 7; i++)
        {
            var xf = x0 + 12 + (i * (ancho - 24) / 6);
            e.Primitivas.Add(new Linea(new Punto2D(xf, arriba - 24), new Punto2D(xf, arriba - 5), Rojo, 1.4) { Capa = "carga-viva" });
            e.Primitivas.Add(new Poligono(new[] { new Punto2D(xf - 3.5, arriba - 9), new Punto2D(xf + 3.5, arriba - 9), new Punto2D(xf, arriba - 2) }, Rojo, Color32.Transparente, 0)
                { Capa = "carga-viva" });
        }

        y = arriba;

        for (var i = 0; i < s.Capas.Count; i++)
        {
            var c = s.Capas[i];
            var h = altos[i];
            var puntos = new[] { new Punto2D(x0, y), new Punto2D(x0 + ancho, y), new Punto2D(x0 + ancho, y + h), new Punto2D(x0, y + h) };

            if (c.Espesor is > 0)
            {
                e.Primitivas.Add(new Poligono(puntos, ColorDe(c), Tinta, 1) { Capa = "capas" });
            }
            else
            {
                e.Primitivas.Add(new Poligono(puntos, Color32.Rgb(255, 255, 255), Color32.Transparente, 0) { Capa = "capas" });
                e.Primitivas.Add(new Linea(new Punto2D(x0, y + (h / 2)), new Punto2D(x0 + ancho, y + (h / 2)), Gris, 1, Punteada: true) { Capa = "capas" });
            }

            // La guia al rotulo.
            e.Primitivas.Add(new Polilinea(new[] { new Punto2D(x0 + ancho + 4, centros[i]), new Punto2D(xr - 22, centros[i]), new Punto2D(xr - 6, yr[i]) }, Gris, 0.8, false)
                { Capa = "guias" });
            e.Primitivas.Add(new Texto(new Punto2D(xr, yr[i]), rotulos[i], c.PesoPropio ? Azul : Tinta, Letra, AlineacionHorizontal.Izquierda, AlineacionVertical.Centro,
                c.PesoPropio) { Capa = "rotulos" });
            y += h;
        }

        // El espesor total a la izquierda no cabe: se dice abajo, con la carga muerta.
        var yt = bajo + 14;

        foreach (var x in compacto ? Array.Empty<RenglonDeCarga>() : s.Extras)
        {
            e.Primitivas.Add(new Texto(new Punto2D(x0, yt), $"+ {x.Texto}: {Kg(x.Carga)} kg/m²", Tinta, Letra) { Capa = "rotulos" });
            yt += sep;
        }

        if (compacto)
        {
            e.Primitivas.Add(new Texto(new Punto2D(x0, yt), $"Espesor de las capas: {(total * 100).ToString("0.#", Inv)} cm · en gris, el peso propio (lo calcula ETABS)",
                Gris, Letra - 1) { Capa = "rotulos" });
            return e;
        }

        e.Primitivas.Add(new Texto(new Punto2D(x0, yt), (s.PesoPropio > 0 ? $"Carga muerta total, CM = {Kg(s.CM)} kg/m² · sin el peso propio (ETABS y losas) = {Kg(s.SinPesoPropio)} kg/m²" : $"Carga muerta, CM = {Kg(s.CM)} kg/m²"),
            Azul, Letra + 1, Negrita: true) { Capa = "rotulos" });
        yt += sep;
        e.Primitivas.Add(new Texto(new Punto2D(x0, yt), $"Espesor de las capas: {(total * 100).ToString("0.#", Inv)} cm · en gris, el peso propio (lo calcula ETABS)",
            Gris, Letra - 1) { Capa = "rotulos" });
        return e;
    }

    private static Escena2D DibujoDeMuro(SistemaDelLibroDeCargas s)
    {
        // Las capas de una cara a la otra, a escala (el muro entre 90 y 140 px); las que no tienen espesor (un muro en kg/m²), 60 px.
        var total = s.Capas.Sum(c => c.Espesor ?? 0);
        var k = total > 0 ? Math.Clamp(110 / total, 300, 900) : 900;
        var anchos = s.Capas.Select(c => c.Espesor is > 0 ? Math.Max(10, c.Espesor.Value * k) : 60).ToList();
        var rotulos = s.Capas.Select(Rotulo).ToList();
        const double altoMuro = 190;
        var x0 = Margen + 66;
        var arriba = Margen + 6;
        var anchoMuro = anchos.Sum();
        var xr = x0 + anchoMuro + 46;
        var anchoRotulo = rotulos.Select(r => MedidasDeTexto.Ancho(r, Letra)).DefaultIfEmpty(100).Max();
        var sep = Letra * 1.6;
        var e = new Escena2D(Math.Ceiling(xr + anchoRotulo + Margen), Math.Ceiling(arriba + altoMuro + 20 + (2 * sep) + Margen));

        // La altura, con su cota a la izquierda.
        var xc = x0 - 18;
        e.Primitivas.Add(new Linea(new Punto2D(xc, arriba), new Punto2D(xc, arriba + altoMuro), Gris, 1) { Capa = "cotas" });
        e.Primitivas.Add(new Linea(new Punto2D(xc - 5, arriba), new Punto2D(xc + 5, arriba), Gris, 1) { Capa = "cotas" });
        e.Primitivas.Add(new Linea(new Punto2D(xc - 5, arriba + altoMuro), new Punto2D(xc + 5, arriba + altoMuro), Gris, 1) { Capa = "cotas" });
        e.Primitivas.Add(new Texto(new Punto2D(xc - 4, arriba + (altoMuro / 2)), $"h = {s.Altura.ToString("0.00", Inv)} m", Tinta, Letra - 1,
            AlineacionHorizontal.Derecha, AlineacionVertical.Centro) { Capa = "cotas" });

        var x = x0;

        for (var i = 0; i < s.Capas.Count; i++)
        {
            var c = s.Capas[i];
            var w = anchos[i];
            var puntos = new[] { new Punto2D(x, arriba), new Punto2D(x + w, arriba), new Punto2D(x + w, arriba + altoMuro), new Punto2D(x, arriba + altoMuro) };
            e.Primitivas.Add(new Poligono(puntos, ColorDe(c), Tinta, 1) { Capa = "capas" });

            // Las juntas del tabique o del bloque: renglones cada 20 px.
            if (c.Espesor is not > 0 || Sin(c.Material).Contains("TABIQUE") || Sin(c.Material).Contains("BLOQUE"))
            {
                for (var yj = arriba + 20; yj < arriba + altoMuro; yj += 20)
                {
                    e.Primitivas.Add(new Linea(new Punto2D(x, yj), new Punto2D(x + w, yj), Color32.Rgb(255, 255, 255, 190), 1) { Capa = "capas" });
                }
            }

            x += w;
        }

        // Las guias y los rotulos, despues de las capas (encima de ellas).
        x = x0;

        for (var i = 0; i < s.Capas.Count; i++)
        {
            var w = anchos[i];
            // El rotulo a la derecha, a su altura (uno debajo de otro), con una guia desde el centro de la capa.
            var yr = arriba + 18 + (i * sep * 1.5);
            e.Primitivas.Add(new Circulo(new Punto2D(x + (w / 2), yr), 2.2, Tinta, Color32.Transparente, 0) { Capa = "guias" });
            e.Primitivas.Add(new Linea(new Punto2D(x + (w / 2), yr), new Punto2D(xr - 6, yr), Gris, 0.8) { Capa = "guias" });
            e.Primitivas.Add(new Texto(new Punto2D(xr, yr), rotulos[i], Tinta, Letra, AlineacionHorizontal.Izquierda, AlineacionVertical.Centro) { Capa = "rotulos" });
            x += w;
        }

        var yt = arriba + altoMuro + 16;
        e.Primitivas.Add(new Texto(new Punto2D(Margen, yt), $"Peso del muro, w = {Kg(s.CM)} kg/m² · espesor t = {Metros(s.Espesor)} m", Azul, Letra + 1, Negrita: true)
            { Capa = "rotulos" });
        e.Primitivas.Add(new Texto(new Punto2D(Margen, yt + sep), $"Carga lineal, w·h = {Kg(s.CM)} × {s.Altura.ToString("0.00", Inv)} = {Kg(s.CargaLineal)} kg/m", Azul, Letra + 1,
            Negrita: true) { Capa = "rotulos" });
        return e;
    }
}
