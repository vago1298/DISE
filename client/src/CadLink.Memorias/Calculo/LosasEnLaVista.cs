using System.Globalization;
using System.Text.RegularExpressions;
using CadLink.Diseno;
using CadLink.Diseno.Concreto.Losas;

namespace CadLink.Memorias.Calculo;

// ============================================================================
//  LOS TABLEROS LEIDOS DE ETABS O SAP2000, DISEÑADOS DE UNA VEZ (RONDA 27)
//
//  «agrega una opción que diga «Leer de ETABS» y que si por ejemplo agarro 25 tableros, esos 25 tableros me los diseña».
//  En la vista de la hoja LOSA EN DOS DIRECCIONES (libro «LOSA EN DOS DIRECCIONES - NTC 2023») y de la hoja RESUMEN del libro
//  de losa nervada va un apartado más, arriba (Salida/LosasHtml): los botones «Leer de ETABS» y «Leer de SAP2000»
//  (Macros/CadLinkLosas.bas), lo leído (Calculo/LosasDelModelo) y, con lo que el usuario cambió (Calculo/AjustesDeLosas),
//  el diseño de cada tablero. Aquí se arma todo eso, sin la página:
//
//    1. LAS LOSAS QUE CUENTAN: para la losa maciza, las de una propiedad de losa («Slab»; en SAP2000 todo shell
//       horizontal); para la nervada, las nervadas y reticulares (Ribbed y Waffle). El usuario puede cambiar el papel de
//       cada propiedad («prop:NOMBRE» → «maciza», «nervada» o «no») para marcar a mano las losas de su sistema.
//    2. LOS TABLEROS: cada losa como su rectángulo (GeometriaDeTableros), partida por las trabes y muros que la cruzan
//       (se puede apagar), con su piso y su espesor.
//    3. LAS CARGAS (sin factorizar, kg/m²): de cada patrón de carga, según lo que es (CategoriaPorOmision: muerta y
//       sobremuerta → CM; viva → CV máx, o CV media / CV instantánea si su nombre lo dice; «PP», «PESO PROPIO» → peso
//       propio, que no se suma porque CadLink lo calcula con h·γ; lo demás, sismo y viento, no va), y en ETABS de su Shell
//       Uniform Load Set: por los patrones del conjunto o, si el usuario lo escoge, por un sistema del análisis de
//       cargas de la memoria (SistemasDeCargas: CM_<SISTEMA>, CVMAX_<SISTEMA>...). El peso propio nunca se cuenta dos
//       veces: el multiplicador de peso propio de ETABS no es una carga uniforme, y lo que se llame peso propio se quita.
//    4. LOS BORDES: continuos o discontinuos por la geometría de las demás losas del piso; cada borde se puede cambiar.
//    5. EL DISEÑO: la losa maciza con DisenoDeTableros (tabla 3.4.2.1 con la distribución de 3.4.3.1 entre vecinos, el
//       armado de menos acero, esquinas, cortante y espesor mínimo); la nervada con DisenoDeLosaNervada (el libro de la
//       nervada), proponiendo las varillas por nervadura y en la zona maciza. Se diseñan todos los tableros (los vecinos
//       cuentan) y se muestran los escogidos («todos», los de un piso o una lista). Los iguales se juntan (se puede
//       apagar).
//
//  Las flechas no se tocan: la hoja FLECHAS del libro las calcula; un tablero con h menor que el de la tabla dice
//  «revisar flecha» y no cuenta como NO CUMPLE aquí.
// ============================================================================

/// <summary>Las cargas de un tablero, kg/m² sin factorizar, y de dónde salieron.</summary>
public sealed record CargasDeTablero(double CM, double CVMax, double CVMed, double CVInst, IReadOnlyList<string> Detalle)
{
    public static readonly CargasDeTablero Ninguna = new(0, 0, 0, 0, Array.Empty<string>());
}

/// <summary>Un tablero en la vista: su planta, lo escogido, sus cargas, sus bordes y su diseño.</summary>
public sealed class TableroDeLaVista
{
    /// <summary>La clave estable para los ajustes: piso/área (y «-k» si se partió).</summary>
    public required string Clave { get; init; }

    /// <summary>«T-1», en el orden de la planta.</summary>
    public required string Nombre { get; init; }

    public required TableroEnPlanta Planta { get; init; }

    public bool Elegido { get; init; }

    public required CargasDeTablero Cargas { get; init; }

    /// <summary>Cada lado: discontinuo, si lo dio la geometría (y no el usuario) y con quién comparte el borde.</summary>
    public required IReadOnlyDictionary<LadoEnPlanta, BordeDeLaVista> Bordes { get; init; }

    public List<string> Avisos { get; } = new();

    public TableroDisenado? Maciza { get; set; }

    public TableroNervado? DatosNervada { get; set; }

    public ResultadoDeLosaNervada? Nervada { get; set; }

    /// <summary>El grupo de tableros iguales («TIPO 2»), o vacío sin agrupar.</summary>
    public string Grupo { get; set; } = string.Empty;

    /// <summary>Es el primero de su grupo (el que va en la memoria).</summary>
    public bool Tipico { get; set; } = true;

    public bool Cumple => Maciza?.Cumple ?? Nervada?.Cumple ?? false;

    public bool RequiereFlecha => Maciza?.RequiereFlecha ?? Nervada?.RequiereFlecha ?? false;

    public double DemandaCapacidad => Maciza?.DemandaCapacidad ?? Nervada?.Gobierna?.DC ?? 0;

    public string Gobierna => Maciza?.Gobierna?.Concepto ?? Nervada?.Gobierna?.Concepto ?? string.Empty;

    /// <summary>«CUMPLE» o «NO CUMPLE».</summary>
    public string Estado => Cumple ? "CUMPLE" : "NO CUMPLE";

    public double Espesor => Maciza?.Tablero.Espesor ?? DatosNervada?.Peralte ?? Planta.Espesor;

    /// <summary>El armado en una línea.</summary>
    public string Armado => Maciza is { } m ? DisenoDeTableros.ArmadoCorto(m.Resultado.Armado) : DatosNervada is { } n ? ArmadoNervado(n) : string.Empty;

    internal static string ArmadoNervado(TableroNervado n) => string.Create(CultureInfo.InvariantCulture,
        $"X: col. {n.NColumnaNegX}#{n.VarillaSuperiorX:0.#} sup / {n.NColumnaPosX}#{n.VarillaInferiorX:0.#} inf, centr. {n.NCentralNegX}#{n.VarillaSuperiorX:0.#} / {n.NCentralPosX}#{n.VarillaInferiorX:0.#}, maciza {n.NMacizaX}#{n.VarillaSuperiorX:0.#} · "
        + $"Y: col. {n.NColumnaNegY}#{n.VarillaSuperiorY:0.#} / {n.NColumnaPosY}#{n.VarillaInferiorY:0.#}, centr. {n.NCentralNegY}#{n.VarillaSuperiorY:0.#} / {n.NCentralPosY}#{n.VarillaInferiorY:0.#}, maciza {n.NMacizaY}#{n.VarillaSuperiorY:0.#}");
}

/// <summary>Un borde del tablero en la vista: discontinuo, si lo dio la geometría (y no el usuario) y con quién comparte el borde.</summary>
public sealed record BordeDeLaVista(bool Discontinuo, bool DelModelo, string? Vecino);

/// <summary>Un patrón o un conjunto de cargas en la vista, con lo que es y lo que escogió el usuario.</summary>
/// <param name="Clave">«patron:Dead» o «set:ENTREPISO».</param>
/// <param name="Nombre">Su nombre en el modelo.</param>
/// <param name="Descripcion">«muerta, peso propio ×1» o «CM 120 + CV 190 kg/m²».</param>
/// <param name="PorOmision">Lo que CadLink propone.</param>
/// <param name="Escogido">Lo que vale ahora.</param>
public sealed record MapeoDeCarga(string Clave, string Nombre, string Descripcion, string PorOmision, string Escogido);

/// <summary>Lo de la vista de las losas leídas de ETABS o SAP2000 (ver el encabezado del archivo).</summary>
public sealed class LosasApp
{
    public required string Hoja { get; init; }

    public required bool Nervada { get; init; }

    public LosasDelModelo? Leidas { get; init; }

    public required AjustesDeLosas Ajustes { get; init; }

    /// <summary>Lo guardado en el dato (para la página).</summary>
    public string AjustesJson { get; init; } = string.Empty;

    public IReadOnlyList<TableroDeLaVista> Tableros { get; init; } = Array.Empty<TableroDeLaVista>();

    public IReadOnlyList<MapeoDeCarga> Mapeo { get; init; } = Array.Empty<MapeoDeCarga>();

    /// <summary>Las propiedades de área de las losas con su papel (maciza, nervada o no).</summary>
    public IReadOnlyList<(string Nombre, string Tipo, string Papel, double EspesorCm)> Propiedades { get; init; } = Array.Empty<(string, string, string, double)>();

    public IReadOnlyList<SistemaDeCargas> Sistemas { get; init; } = Array.Empty<SistemaDeCargas>();

    public IReadOnlyList<string> Pisos { get; init; } = Array.Empty<string>();

    public List<string> Avisos { get; } = new();

    public IEnumerable<TableroDeLaVista> Elegidos => Tableros.Where(t => t.Elegido);

    /// <summary>Para la firma de la página: cambia con lo leído y con los ajustes.</summary>
    public string Huella => (Leidas?.Huella ?? "sin") + "|" + AjustesJson.GetHashCode(StringComparison.Ordinal).ToString(CultureInfo.InvariantCulture)
                            + "|" + string.Join(",", Sistemas.Select(s => s.Nombre + ":" + s.CM + ":" + s.CVMax));
}

public static class LosasEnLaVista
{
    /// <summary>La hoja de la losa en dos direcciones donde va el apartado.</summary>
    public const string HojaDosDirecciones = "LOSA EN DOS DIRECCIONES";

    /// <summary>La hoja del libro de la nervada donde va el apartado.</summary>
    public const string HojaNervada = "RESUMEN";

    /// <summary>Los papeles de una propiedad de área.</summary>
    public const string PapelMaciza = "maciza";

    public const string PapelNervada = "nervada";

    public const string PapelNinguno = "no";

    /// <summary>Lo que puede ser un patrón: CM, CV máx, CV media, CV instantánea, peso propio (no se suma) o nada.</summary>
    public static readonly IReadOnlyList<(string Clave, string Texto)> CategoriasDeCarga = new[]
    {
        ("CM", "CM (muerta)"), ("CVMAX", "CV máx (Wm)"), ("CVMED", "CV media (W)"), ("CVINST", "CV inst. (Wa)"), ("PP", "peso propio (no se suma)"), ("NO", "no va"),
    };

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static readonly Regex EsPesoPropio = new(@"^\s*(PP|P\.?\s*P\.?|PESO\s*PROPIO|SELF\s*-?\s*WEIGHT|SW|PESO\s*LOSA)\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex EsMedia = new(@"MED|MEDIA|CVM\b|\bW\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex EsInstantanea = new(@"INST|ACC|CVA\b|\bWA\b|SISM", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>La hoja de la vista si el libro es el de la losa en dos direcciones o el de la nervada (por sus hojas), o null.</summary>
    public static string? HojaDelLibro(IReadOnlyList<string> hojas)
    {
        bool Tiene(string h) => hojas.Any(x => string.Equals(x.Trim(), h, StringComparison.OrdinalIgnoreCase));

        if (Tiene(HojaDosDirecciones) && Tiene("FLECHAS"))
        {
            return HojaDosDirecciones;
        }

        return new[] { HojaNervada, "DATOS", "GEOMETRIA", "FLEXION", "CORTANTE" }.All(Tiene) ? HojaNervada : null;
    }

    /// <summary>Lo que CadLink propone para un patrón (ver el encabezado, 3).</summary>
    public static string CategoriaPorOmision(PatronLeido p)
    {
        if (EsPesoPropio.IsMatch(p.Nombre))
        {
            return "PP";
        }

        return p.Tipo switch
        {
            1 or 2 => "CM",
            3 or 4 or 11 => EsInstantanea.IsMatch(p.Nombre) ? "CVINST" : EsMedia.IsMatch(p.Nombre) ? "CVMED" : "CVMAX",
            _ => "NO",
        };
    }

    private static string NombreDeTipo(int t) => t switch
    {
        1 => "muerta", 2 => "sobremuerta", 3 => "viva", 4 => "viva reducible", 5 => "sismo", 6 => "viento", 7 => "nieve", 8 => "otra", 11 => "viva de azotea",
        _ => "tipo " + t.ToString(Inv),
    };

    /// <summary>El papel de una propiedad por su tipo (o el que escogió el usuario).</summary>
    private static string Papel(PropiedadLeida? p, AjustesDeLosas a, string nombre)
    {
        if (a.Mapeo.TryGetValue("prop:" + nombre, out var x) && x is PapelMaciza or PapelNervada or PapelNinguno)
        {
            return x;
        }

        return p?.Tipo switch
        {
            "losa" or null => PapelMaciza,
            "nervada" or "reticular" => PapelNervada,
            _ => PapelNinguno,
        };
    }

    /// <summary>Lo de la vista para una hoja del libro, o null si la hoja no es la de la losa en dos direcciones ni la RESUMEN de la nervada.</summary>
    public static LosasApp? Leer(LibroCalculo calc, string hoja, IReadOnlyList<SistemaDeCargas>? sistemas = null)
    {
        ArgumentNullException.ThrowIfNull(calc);
        var laHoja = HojaDelLibro(calc.Hojas.Select(h => h.Nombre).ToList());

        if (laHoja is null || !string.Equals(laHoja, hoja.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var json = calc.Dato(laHoja, AjustesDeLosas.Dato) ?? string.Empty;
        return Calcular(calc.LosasLeidas(), AjustesDeLosas.Leer(json), laHoja == HojaNervada, sistemas ?? SistemasDeCargas.DeLaCarpeta(calc.Ruta), laHoja, json);
    }

    /// <summary>Todo el cálculo, sin el libro (para las pruebas y la memoria).</summary>
    public static LosasApp Calcular(LosasDelModelo? leidas, AjustesDeLosas a, bool nervada, IReadOnlyList<SistemaDeCargas> sistemas, string hoja, string? json = null)
    {
        ArgumentNullException.ThrowIfNull(a);
        sistemas ??= Array.Empty<SistemaDeCargas>();

        if (leidas is null)
        {
            return new LosasApp { Hoja = hoja, Nervada = nervada, Ajustes = a, AjustesJson = json ?? string.Empty, Sistemas = sistemas };
        }

        var papel = nervada ? PapelNervada : PapelMaciza;

        // 1. Las propiedades con su papel.
        var props = leidas.Areas.Select(x => x.Propiedad).Distinct(StringComparer.Ordinal).Select(n =>
        {
            var p = leidas.Propiedad(n);
            return (Nombre: n, Tipo: p?.Tipo ?? "sin leer", Papel: Papel(p, a, n), EspesorCm: (p?.Espesor ?? 0) * 100);
        }).ToList();

        // 3. Las cargas: los patrones y los conjuntos con lo que son.
        var mapeo = new List<MapeoDeCarga>();
        var categoria = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var p in leidas.Patrones)
        {
            var clave = "patron:" + p.Nombre;
            var omision = CategoriaPorOmision(p);
            var escogido = a.Mapeo.TryGetValue(clave, out var e) && CategoriasDeCarga.Any(c => c.Clave == e) ? e : omision;
            categoria[p.Nombre] = escogido;
            mapeo.Add(new MapeoDeCarga(clave, p.Nombre, NombreDeTipo(p.Tipo) + (p.PesoPropio > 0 ? $", peso propio ×{p.PesoPropio.ToString("0.##", Inv)} (lo calcula CadLink: no se suma)" : string.Empty), omision, escogido));
        }

        string Cat(string patron) => categoria.TryGetValue(patron, out var c) ? c : "NO";
        var sistemaDe = new Dictionary<string, SistemaDeCargas?>(StringComparer.Ordinal);

        foreach (var g in leidas.Conjuntos.GroupBy(c => c.Conjunto, StringComparer.Ordinal))
        {
            var clave = "set:" + g.Key;
            var propuesto = sistemas.FirstOrDefault(s => string.Equals(Normal(s.Nombre), Normal(g.Key), StringComparison.Ordinal));
            var omision = propuesto is null ? string.Empty : "sistema:" + propuesto.Nombre;
            var escogido = a.Mapeo.TryGetValue(clave, out var e) ? e : omision;
            var sis = escogido.StartsWith("sistema:", StringComparison.Ordinal)
                ? sistemas.FirstOrDefault(s => string.Equals(s.Nombre, escogido["sistema:".Length..], StringComparison.OrdinalIgnoreCase))
                : null;

            if (sis is null)
            {
                escogido = string.Empty;
            }

            sistemaDe[g.Key] = sis;
            var desc = string.Join(" + ", g.Select(c => $"{c.Patron} {c.Valor.ToString("0.#", Inv)}")) + " kg/m²";
            mapeo.Add(new MapeoDeCarga(clave, g.Key, desc, omision, escogido));
        }

        CargasDeTablero CargasDe(AreaLeida area)
        {
            double cm = 0, cv = 0, cvm = 0, cva = 0;
            var detalle = new List<string>();

            void Sumar(string patron, double v, string de)
            {
                switch (Cat(patron))
                {
                    case "CM": cm += v; break;
                    case "CVMAX": cv += v; break;
                    case "CVMED": cvm += v; break;
                    case "CVINST": cva += v; break;
                    case "PP": detalle.Add($"{patron} {v.ToString("0.#", Inv)} kg/m²{de}: es peso propio, no se suma (CadLink lo calcula con h·γ)"); return;
                    default: return;
                }

                detalle.Add($"{Cat(patron)} {v.ToString("0.#", Inv)} kg/m² de «{patron}»{de}");
            }

            foreach (var c in leidas.Cargas.Where(c => c.Area == area.Nombre))
            {
                Sumar(c.Patron, c.Valor, string.Empty);
            }

            if (leidas.Asignados.TryGetValue(area.Nombre, out var set))
            {
                if (sistemaDe.TryGetValue(set, out var sis) && sis is not null)
                {
                    cm += sis.CM ?? 0;
                    cv += sis.CVMax ?? 0;
                    cvm += sis.CVMed ?? 0;
                    cva += sis.CVInst ?? 0;
                    detalle.Add($"conjunto «{set}» por el sistema {sis.Nombre} del análisis de cargas ({sis.Libro}): CM {F(sis.CM)}, CV máx {F(sis.CVMax)}, CV media {F(sis.CVMed)}, CV inst. {F(sis.CVInst)} kg/m²");
                }
                else
                {
                    foreach (var c in leidas.Conjuntos.Where(c => string.Equals(c.Conjunto, set, StringComparison.Ordinal)))
                    {
                        Sumar(c.Patron, c.Valor, $" (conjunto «{set}»)");
                    }
                }
            }

            return new CargasDeTablero(cm, cv, cvm, cva, detalle);
        }

        // 2. Los tableros de todas las losas (de los dos sistemas: los vecinos cuentan para los bordes).
        var apoyos = leidas.Apoyos;
        var todos = new List<(TableroEnPlanta T, AreaLeida Area, string Papel)>();

        foreach (var area in leidas.Areas)
        {
            var pr = props.First(p => p.Nombre == area.Propiedad);

            if (pr.Papel == PapelNinguno)
            {
                continue;
            }

            var poli = area.Xs.Select((x, i) => new PuntoEnPlanta(x, area.Ys[i])).ToList();
            var (x0, y0, x1, y1, rect) = GeometriaDeTableros.Rectangulo(poli);
            var z = area.Zs.Length > 0 ? area.Zs.Average() : 0;
            var prop = leidas.Propiedad(area.Propiedad);
            var t = new TableroEnPlanta
            {
                Id = area.Piso + "/" + area.Nombre,
                Piso = area.Piso,
                Elevacion = z,
                Areas = new[] { area.Nombre },
                Propiedad = area.Propiedad,
                X0 = x0, Y0 = y0, X1 = x1, Y1 = y1,
                Poligono = poli,
                Rectangular = rect,
                Espesor = (prop is { Peralte: > 0 } pp ? pp.Peralte : prop?.Espesor ?? 0) * 100,
            };
            var trozos = a.Partir
                ? GeometriaDeTableros.Partir(t, apoyos.Where(p => Math.Abs(p.Z - z) <= 0.05).Select(p => new ApoyoEnPlanta(new PuntoEnPlanta(p.X1, p.Y1), new PuntoEnPlanta(p.X2, p.Y2), p.Piso)))
                : new[] { t };

            foreach (var tr in trozos)
            {
                todos.Add((tr, area, pr.Papel));
            }
        }

        var continuidad = GeometriaDeTableros.Continuidad(todos.Select(x => x.T).ToList());
        var pisos = leidas.Pisos.OrderBy(p => p.Elevacion).Select(p => p.Nombre).Where(p => todos.Any(t => t.T.Piso == p)).ToList();
        pisos.AddRange(todos.Select(t => t.T.Piso).Distinct().Where(p => !pisos.Contains(p)));

        // En el orden de la planta: por piso (de abajo hacia arriba) y, en cada uno, de arriba a abajo y de izquierda a derecha.
        var propios = todos.Where(x => x.Papel == papel)
            .OrderBy(x => pisos.IndexOf(x.T.Piso)).ThenByDescending(x => Math.Round(x.T.Centro.Y, 1)).ThenBy(x => x.T.Centro.X).ToList();
        var sel = a.Seleccion;
        var lista = (sel.Ids ?? new List<string>()).ToHashSet(StringComparer.Ordinal);
        var vista = new List<TableroDeLaVista>();
        var n = 0;

        foreach (var (t, area, _) in propios)
        {
            n++;
            var aj = a.Tableros.TryGetValue(t.Id, out var x) ? x : null;
            var bordes = new Dictionary<LadoEnPlanta, BordeDeLaVista>();

            foreach (var lado in Enum.GetValues<LadoEnPlanta>())
            {
                var geo = continuidad[t.Id][lado];
                var cambio = aj?.Bordes is { } bb && bb.TryGetValue(lado.ToString(), out var v) ? v : null;
                bordes[lado] = cambio is "c" or "d" ? new BordeDeLaVista(cambio == "d", false, geo.Vecino) : new BordeDeLaVista(!geo.Continuo, true, geo.Vecino);
            }

            var cargas = CargasDe(area);

            if (aj is { } o && (o.CargaMuerta is not null || o.CargaViva is not null || o.CargaVivaMedia is not null))
            {
                cargas = cargas with
                {
                    CM = o.CargaMuerta ?? cargas.CM, CVMax = o.CargaViva ?? cargas.CVMax, CVMed = o.CargaVivaMedia ?? cargas.CVMed,
                    Detalle = cargas.Detalle.Append("cargas cambiadas en la vista").ToList(),
                };
            }

            var elegido = sel.Modo switch
            {
                "piso" => string.Equals(t.Piso, sel.Piso, StringComparison.Ordinal),
                "lista" => lista.Contains(t.Id),
                _ => true,
            };
            var tv = new TableroDeLaVista
            {
                Clave = t.Id,
                Nombre = "T-" + n.ToString(Inv),
                Planta = t with { Id = t.Id },
                Elegido = elegido,
                Cargas = cargas,
                Bordes = bordes,
            };

            if (!t.Rectangular)
            {
                tv.Avisos.Add("El área no es un rectángulo con los lados en X y Y: se diseñó con el rectángulo que la contiene (3.4.2.1 a). Revísela.");
            }

            if (t.Espesor <= 0)
            {
                tv.Avisos.Add("No se leyó el espesor de la propiedad: se usó el de los parámetros.");
            }

            if (cargas.CM + cargas.CVMax <= 0)
            {
                tv.Avisos.Add("El tablero no tiene cargas (ni CM ni CV): revise el mapeo de los patrones o escríbalas.");
            }

            vista.Add(tv);
        }

        if (nervada)
        {
            DisenarNervadas(vista, a, leidas);
        }
        else
        {
            DisenarMacizas(vista, a, leidas);
        }

        // Los iguales.
        if (a.Agrupar)
        {
            var grupos = new List<(string Clave, List<TableroDeLaVista> L)>();

            foreach (var t in vista.Where(v => v.Elegido))
            {
                var clave = ClaveDeGrupo(t);
                var g = grupos.FirstOrDefault(x => x.Clave == clave);

                if (g.L is null)
                {
                    grupos.Add((clave, new List<TableroDeLaVista> { t }));
                }
                else
                {
                    g.L.Add(t);
                }
            }

            for (var i = 0; i < grupos.Count; i++)
            {
                for (var k = 0; k < grupos[i].L.Count; k++)
                {
                    grupos[i].L[k].Grupo = "TIPO " + (i + 1).ToString(Inv);
                    grupos[i].L[k].Tipico = k == 0;
                }
            }
        }

        var app = new LosasApp
        {
            Hoja = hoja,
            Nervada = nervada,
            Leidas = leidas,
            Ajustes = a,
            AjustesJson = json ?? a.Json(),
            Tableros = vista,
            Mapeo = mapeo,
            Propiedades = props,
            Sistemas = sistemas,
            Pisos = pisos,
        };
        app.Avisos.AddRange(leidas.Avisos);

        if (vista.Count == 0)
        {
            app.Avisos.Add(nervada
                ? "El modelo no tiene losas nervadas ni reticulares (Ribbed o Waffle). Si tu losa nervada está como losa maciza, escoge «nervada» en su propiedad."
                : "El modelo no tiene losas macizas. Si tus losas tienen otra propiedad, escoge «maciza» en su propiedad.");
        }

        if (leidas.Conjuntos.Count > 0 && sistemas.Count == 0)
        {
            app.Avisos.Add("Los Shell Uniform Load Sets van por sus patrones: la memoria no tiene un análisis de cargas con los nombres CM_<SISTEMA> y CVMAX_<SISTEMA>.");
        }

        return app;

        static string F(double? v) => v is double d ? d.ToString("0.#", Inv) : "—";
    }

    private static string Normal(string s) => Regex.Replace(s.ToUpperInvariant(), @"[^A-Z0-9]", string.Empty);

    private static string ClaveDeGrupo(TableroDeLaVista t) => t.Maciza is { } m
        ? m.Datos.Clave + "#" + DisenoDeTableros.Armado(m.Resultado.Armado)
        : t.DatosNervada is { } n ? (n with { Nombre = string.Empty }).ToString() : t.Clave;

    // ------------------------------------------------------------------ la losa maciza

    private static ParametrosDeTableros ParametrosMacizos(ParametrosDeLaVista p, PropiedadLeida? prop)
    {
        var grupoA = string.Equals(p.Grupo, "A", StringComparison.OrdinalIgnoreCase);
        return new ParametrosDeTableros
        {
            Fc = p.Fc ?? (prop is { Fc: > 0 } pf ? pf.Fc : 250),
            Fy = p.Fy ?? 4200,
            Recubrimiento = p.Recubrimiento ?? 2,
            Varillas = p.Varillas ?? new List<double>(),
            AnchoDeApoyos = p.AnchoDeApoyos ?? 15,
            Monolitico = p.Monolitico ?? true,
            AlfaFm = p.AlfaFm ?? 2.5,
            PesoDelConcreto = p.PesoDelConcreto ?? 2400,
            FactorCM = grupoA ? 1.5 : 1.3,
            FactorCV = grupoA ? 1.7 : 1.5,
            Espesor = p.Espesor,
        };
    }

    private static void DisenarMacizas(List<TableroDeLaVista> vista, AjustesDeLosas a, LosasDelModelo leidas)
    {
        var porClave = vista.ToDictionary(v => v.Clave, StringComparer.Ordinal);
        var lote = vista.Select(v =>
        {
            var aj = (a.Tableros.TryGetValue(v.Clave, out var x) ? x : new ParametrosDeLaVista()).Sobre(a.Lote);
            var vecinos = v.Bordes.Where(b => !b.Value.Discontinuo && b.Value.Vecino is { } o && porClave.ContainsKey(o)).ToDictionary(b => b.Key, b => b.Value.Vecino!);
            return new TableroDelLote
            {
                Planta = v.Planta,
                CargaMuerta = v.Cargas.CM,
                CargaViva = v.Cargas.CVMax,
                CargaVivaMedia = v.Cargas.CVMed,
                Discontinuos = v.Bordes.Where(b => b.Value.Discontinuo).Select(b => b.Key).ToHashSet(),
                Vecinos = vecinos,
                Parametros = ParametrosMacizos(aj, leidas.Propiedad(v.Planta.Propiedad)),
            };
        }).ToList();

        var res = DisenoDeTableros.Disenar(lote);

        for (var i = 0; i < vista.Count; i++)
        {
            vista[i].Maciza = res[i];
        }
    }

    // ------------------------------------------------------------------ la losa nervada

    /// <summary>Cuántos tableros seguidos hay en la fila de «t» a lo largo de X (o de Y), y la mayor diferencia relativa entre claros vecinos.</summary>
    private static (int Claros, double Diferencia) Fila(TableroDeLaVista t, Dictionary<string, TableroDeLaVista> porClave, bool enX)
    {
        var (antes, despues) = enX ? (LadoEnPlanta.Oeste, LadoEnPlanta.Este) : (LadoEnPlanta.Sur, LadoEnPlanta.Norte);
        var fila = new List<TableroDeLaVista> { t };

        foreach (var lado in new[] { antes, despues })
        {
            var x = t;

            for (var k = 0; k < 100 && !x.Bordes[lado].Discontinuo && x.Bordes[lado].Vecino is { } o && porClave.TryGetValue(o, out var y) && !fila.Contains(y); k++)
            {
                if (lado == antes)
                {
                    fila.Insert(0, y);
                }
                else
                {
                    fila.Add(y);
                }

                x = y;
            }
        }

        var claros = fila.Select(f => enX ? f.Planta.LadoX : f.Planta.LadoY).ToList();
        var dif = 0.0;

        for (var i = 0; i + 1 < claros.Count; i++)
        {
            dif = Math.Max(dif, Math.Abs(claros[i] - claros[i + 1]) / Math.Max(claros[i], claros[i + 1]));
        }

        return (fila.Count, dif);
    }

    private static void DisenarNervadas(List<TableroDeLaVista> vista, AjustesDeLosas a, LosasDelModelo leidas)
    {
        var porClave = vista.ToDictionary(v => v.Clave, StringComparer.Ordinal);

        foreach (var v in vista)
        {
            var aj = (a.Tableros.TryGetValue(v.Clave, out var x) ? x : new ParametrosDeLaVista()).Sobre(a.Lote);
            var prop = leidas.Propiedad(v.Planta.Propiedad);
            var discontinuos = v.Bordes.Where(b => b.Value.Discontinuo).Select(b => b.Key).ToHashSet();
            var tipo = DisenoDeLosaNervada.TipoDe(discontinuos);
            var girar = tipo?.Girar ?? false;
            var (nx, difx) = Fila(v, porClave, true);
            var (ny, dify) = Fila(v, porClave, false);
            var grupoA = string.Equals(aj.Grupo, "A", StringComparison.OrdinalIgnoreCase);
            var h = aj.Espesor ?? (prop is { Peralte: > 0 } ph ? ph.Peralte * 100 : 30);
            var firme = prop is { Firme: > 0 } pt ? pt.Firme * 100 : 6;
            var bw = prop is { NervaduraAbajo: > 0 } p1 ? Math.Min(p1.NervaduraAbajo, p1.NervaduraArriba > 0 ? p1.NervaduraArriba : p1.NervaduraAbajo) * 100 : 12.5;
            var s = prop is { Separacion1: > 0 } ps ? ps.Separacion1 * 100 : 62.5;

            if (prop is null || prop.Peralte <= 0)
            {
                v.Avisos.Add("La propiedad no trae las medidas de la nervadura (GetSlabRibbed / GetSlabWaffle): se usaron las del libro (h = 30, t = 6, bw = 12.5, s = 62.5 cm).");
            }

            var d = new TableroNervado
            {
                Nombre = v.Nombre,
                Fc = aj.Fc ?? (prop is { Fc: > 0 } pf ? pf.Fc : 250),
                Fy = aj.Fy ?? 4200,
                Recubrimiento = aj.Recubrimiento ?? 2,
                PesoDelConcreto = aj.PesoDelConcreto ?? 2400,
                FactorCM = grupoA ? 1.5 : 1.3,
                FactorCV = grupoA ? 1.7 : 1.5,
                Tipo = tipo?.Tipo ?? TipoDeTableroNervado.DeEsquina,
                VigasDeBorde = aj.VigasDeBorde ?? false,
                L1 = girar ? v.Planta.LadoY : v.Planta.LadoX,
                L2 = girar ? v.Planta.LadoX : v.Planta.LadoY,
                C1 = aj.C1 ?? 40,
                C2 = aj.C2 ?? 40,
                ClarosContinuos = Math.Min(nx, ny),
                DiferenciaDeClaros = Math.Max(difx, dify),
                Peralte = h,
                Firme = firme,
                AnchoNervadura = bw,
                AnchoNervaduraEje = aj.AnchoNervaduraEje ?? 25,
                AnchoNervaduraAdyacente = aj.AnchoNervaduraAdyacente ?? 20,
                Separacion = s,
                RellenoEstructural = aj.RellenoEstructural ?? false,
                PesoCaseton = aj.PesoCaseton ?? 0,
                ZonaMaciza = aj.ZonaMaciza ?? Math.Ceiling(2.5 * h / 5) * 5,
                CargaMuerta = v.Cargas.CM,
                CargaViva = v.Cargas.CVMax,
                VarillaInferiorX = aj.VarillaInferiorX ?? 5,
                VarillaInferiorY = aj.VarillaInferiorY ?? 5,
                VarillaSuperiorX = aj.VarillaSuperiorX ?? 5,
                VarillaSuperiorY = aj.VarillaSuperiorY ?? 5,
                MallaDelFirme = aj.MallaDelFirme ?? 1.23,
            };

            if (tipo is null)
            {
                v.Avisos.Add($"El tablero tiene {discontinuos.Count} bordes discontinuos ({string.Join(", ", discontinuos.Select(GeometriaDeTableros.Nombre))}): el método directo del libro es para tableros interiores, de borde o de esquina. Se revisó como de esquina; haga un análisis más preciso.");
            }

            if (girar)
            {
                v.Avisos.Add("El borde discontinuo es el sur o el norte: el claro extremo (l1, en X en el libro) va en Y del modelo.");
            }

            var (dis, res) = DisenoDeLosaNervada.Proponer(d, aj.VarillasPorNervadura);

            if (tipo is null)
            {
                res.Revisiones.Add(new RevisionNervada("GEOMETRIA", "Tablero interior, de borde o de esquina (método directo)", "3.3.1.3 a) y 6.7.2.6", 99));
            }

            v.DatosNervada = dis;
            v.Nervada = res;
            v.Avisos.AddRange(res.Avisos);
        }
    }


    // ------------------------------------------------------------------ en la app

    /// <summary>El apartado va primero en la hoja (arriba de los datos del libro).</summary>
    public static void Poner(List<BloqueApp> bloques, LosasApp? app)
    {
        if (app is null)
        {
            return;
        }

        var b = new BloqueApp { Titulo = app.Nervada ? "TABLEROS DE ETABS / SAP2000: LOSA NERVADA POR LOTES" : "TABLEROS DE ETABS / SAP2000: DISEÑO POR LOTES", Fila = 0 };
        b.Partes.Add(app);
        bloques.Insert(0, b);
    }
}
