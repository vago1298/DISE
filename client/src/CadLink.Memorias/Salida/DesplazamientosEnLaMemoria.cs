using System.Globalization;
using CadLink.Diseno.Graficos;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Salida;

// ============================================================================
//  COMO SE MUEVE EL EDIFICIO: LOS DESPLAZAMIENTOS DE SERVICIO Y DE COLAPSO EN 3D, EN LA MEMORIA (2.3.6 Y 2.3.7)
//
//  «si está bien te pasas a desplazamientos por estado límite de servicio y colapso y ahí igual vas a agregar
//  imágenes de cómo se mueve el edificio, ahí las puedes capturar de ETABS o no sé cómo le hagas»
//
//  CadLink no tiene ETABS a la mano al armar la memoria, asi que no es una captura: es un dibujo de CadLink con
//  los datos que ya tiene la memoria, como los modos de 2.3.3 (ModosEnLaMemoria, del que se usa el mismo dibujo):
//    - LOS DESPLAZAMIENTOS son los de la hoja DESPLAZAMIENTOS HORIZONTALES (Calculo/DesplazamientosDeHoja): el
//      «∆real» de cada nivel que la macro trae de ETABS (Story Drifts, SERVICIO X/Y y SX_DIN/SY_DIN), y en colapso
//      por Q, como la hoja calcula Өdiseño = Өreal·Q. Cada nivel se traslada entero (diafragma rigido) en la
//      direccion de la tabla; entre niveles, lo que toca por su elevacion (interpolado); la base no se mueve.
//    - LA GEOMETRIA es la del modelo que el libro MODOS DE VIBRACION de la misma memoria guardo en _DATOS (la de la
//      animacion y de los modos de 2.3.3). Si la memoria no trae ese libro, o no tiene el modelo, una caja de 2 × 2
//      claros con la planta L × A de IRREGULARIDADES (condiciones 2 y 3: L en X) y las alturas de entrepiso de la
//      tabla. Sin nada de eso no sale la figura: un aviso dice por que.
//  Si las unidades del modelo no son metros (la altura del modelo es 1000, 100 o 3.28 veces la de la tabla), se
//  toman en cuenta; si la altura no coincide con la de la tabla, se dice en la nota.
//
//  UNA FIGURA POR TABLA (servicio X y Y en 2.3.6, colapso X y Y en 2.3.7), numerada, despues de la tabla de la hoja
//  en su subseccion (de la entrada de la hoja en esa seccion: la de servicio es B1:J35 y la de colapso B36:K69;
//  una seccion con toda la hoja lleva las cuatro). Cada una con:
//    - a la izquierda, la vista 3D de ETABS (planta 225°, elevacion 35°): la estructura sin deformar en gris y la
//      deformada amplificada (el nivel que mas se mueve a 10 % de la altura, o a 6 % del lado mayor de la planta),
//      de azul (no se mueve) a rojo (el desplazamiento maximo), con su escala en mm. La misma amplificacion en X y
//      en Y de un estado, para compararlas;
//    - a la derecha, el perfil de la distorsion de cada entrepiso contra la altura, con la linea del limite de la
//      hoja (a trazos, en rojo) y la mayor marcada;
//    - el pie con lo que gobierna: «Desplazamientos de servicio en X: distorsión máxima 0.000286 en el entrepiso
//      PB - 1er Niv (límite 0.002); desplazamiento máximo 3.56 mm en 4to Niv».
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>Los desplazamientos de servicio y de colapso de la hoja, deformando el modelo (ver el encabezado del archivo).</summary>
internal sealed class DesplazamientosEnLaMemoria : IDibujoDeLaMemoria
{
    private static readonly ModosEnLaMemoria Modos = new();

    // El modelo de cada libro de modos ya leido: ruta → (fecha y tamaño, modelo, huella). Leer un modelo de miles de nudos tarda.
    private static readonly Dictionary<string, (string Firma, ModosEnTresD.Modelo? Modelo, string Huella)> Leidos = new(StringComparer.OrdinalIgnoreCase);

    public string Nombre => "cómo se mueve el edificio (desplazamientos de servicio y de colapso)";

    // Sin leer la hoja: «DESPLAZAMIENTOS …» de un libro con CORTANTE BASAL (el de sismo, como el mapa).
    public bool PuedeLlevar(LibroConFormato libro, string hoja) =>
        hoja.Trim().StartsWith("DESPLAZAMIENTOS", StringComparison.OrdinalIgnoreCase)
        && libro.Hojas.Any(h => h.Nombre.Trim().StartsWith("CORTANTE BASAL", StringComparison.OrdinalIgnoreCase));

    public IReadOnlyList<FiguraDeCadLink> Figuras(HojaParaDibujar hoja, List<string> avisos)
    {
        var tablas = DesplazamientosDeHoja.Leer(hoja.Calculo, hoja.Hoja.Nombre, hoja.Rangos);

        if (tablas.Count == 0)
        {
            return Array.Empty<FiguraDeCadLink>();
        }

        var conDatos = tablas.Where(t => t.Entrepisos.Count > 0 && t.Entrepisos.Any(e => e.Desplazamiento != 0)).ToList();

        foreach (var t in tablas.Except(conDatos))
        {
            avisos.Add($"la tabla de {Estado(t)} en {t.Direccion} no trae desplazamientos (renglones sin altura o en cero): no se dibuja cómo se mueve el edificio "
                       + "(pulsa «ETABS_Actualizar_Todo» en la hoja).");
        }

        if (conDatos.Count == 0)
        {
            return Array.Empty<FiguraDeCadLink>();
        }

        var alturas = conDatos[0].Entrepisos.Select(e => e.Altura).ToList();

        // Ronda 22: lo que leyo de ETABS o SAP2000 el boton de la vista (la «foto» de su 3D, con los desplazamientos de cada nudo). Las
        // tablas cuyo caso no se leyo van como antes (los de la hoja, como diafragma rigido, sobre el modelo de los modos o la caja).
        if (hoja.Calculo.DesplazamientosLeidos(hoja.Hoja.Nombre) is { Nudos: >= 2 } leidos
            && conDatos.Where(t => leidos.Caso(t.Estado, t.Direccion) is not null).ToList() is { Count: > 0 } conLeidos)
        {
            var reales = DesplazamientosEnTresD.FigurasLeidas(conLeidos, leidos, avisos, Extruido(hoja), hoja.Calculo.SeccionesLeidas());
            var resto = conDatos.Except(conLeidos).ToList();

            if (resto.Count == 0)
            {
                return reales;
            }

            var porTabla = conLeidos.Zip(reales, (t, f) => (t, f)).ToDictionary(x => x.t, x => x.f);
            var otras = ComoAntes(hoja, resto, alturas, avisos);
            var i = 0;
            return conDatos.Select(t => porTabla.TryGetValue(t, out var f) ? f : i < otras.Count ? otras[i++] : null).OfType<FiguraDeCadLink>().ToList();
        }

        return ComoAntes(hoja, conDatos, alturas, avisos);
    }

    /// <summary>Las figuras con los desplazamientos de la hoja (diafragma rigido) sobre el modelo de los modos o la caja (ronda 21).</summary>
    private static IReadOnlyList<FiguraDeCadLink> ComoAntes(HojaParaDibujar hoja, List<DesplazamientosDeUnaDireccion> conDatos, List<double> alturas, List<string> avisos)
    {
        if (DelModelo(hoja) is { } m)
        {
            return DesplazamientosEnTresD.Figuras(conDatos, m.Modelo, m.Origen, m.Huella, avisos, Extruido(hoja));
        }

        if (Caja(hoja.Calculo, alturas) is { } caja)
        {
            return DesplazamientosEnTresD.Figuras(conDatos, caja.Modelo, caja.Origen, caja.Huella, avisos, Extruido(hoja));
        }

        avisos.Add("no se dibuja cómo se mueve el edificio: la memoria no trae el libro MODOS DE VIBRACION con el modelo guardado (pulsa «Extraer Modos») "
                   + "ni la hoja IRREGULARIDADES tiene la planta (L y A de las condiciones 2 y 3).");
        return Array.Empty<FiguraDeCadLink>();
    }

    private static string Estado(DesplazamientosDeUnaDireccion t) => t.EsColapso ? "colapso" : "servicio";

    /// <summary>Ronda 23: si en la vista de la hoja se escogio «Extruido» (el dato de CadLink de la copia); por omision, lineas.</summary>
    private static bool Extruido(HojaParaDibujar hoja) => EstiloDeVista3D.EsExtruido(hoja.Calculo, hoja.Hoja.Nombre);

    /// <summary>El modelo del primer libro de modos de la memoria que lo tiene guardado, o null.</summary>
    private static (ModosEnTresD.Modelo Modelo, string Origen, string Huella)? DelModelo(HojaParaDibujar hoja)
    {
        foreach (var ruta in hoja.OtrosLibros)
        {
            if (!File.Exists(ruta))
            {
                continue;
            }

            string firma;

            try
            {
                var fi = new FileInfo(ruta);
                firma = fi.LastWriteTimeUtc.Ticks.ToString(CultureInfo.InvariantCulture) + "|" + fi.Length.ToString(CultureInfo.InvariantCulture);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            (string Firma, ModosEnTresD.Modelo? Modelo, string Huella) leido;

            lock (Leidos)
            {
                Leidos.TryGetValue(ruta, out leido);
            }

            if (leido.Firma != firma)
            {
                leido = (firma, null, string.Empty);

                try
                {
                    var libro = hoja.AbrirLibro?.Invoke(ruta) ?? LibroConFormato.Abrir(ruta);

                    if (libro.Hojas.FirstOrDefault(h => Modos.PuedeLlevar(libro, h.Nombre)) is { } hi && libro.Hoja(hi.Nombre) is { } hm)
                    {
                        var calc = LibroCalculo.Abrir(ruta);

                        if (ModosDeHoja.Leer(calc, libro, hm, vivos: null) is { Aviso: null } app && ModosEnTresD.LeerModelo(app) is { Nudos: >= 2 } modelo)
                        {
                            leido = (firma, modelo, app.Huella);
                        }
                    }
                }
                catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or System.Xml.XmlException
                                               or InvalidOperationException or FormatException or System.Text.Json.JsonException)
                {
                    leido = (firma, null, string.Empty);
                }

                lock (Leidos)
                {
                    Leidos[ruta] = leido;
                }
            }

            if (leido.Modelo is { } mo)
            {
                return (mo, $"la geometría del modelo de «{Path.GetFileName(ruta)}» ({mo.Nudos.ToString(CultureInfo.InvariantCulture)} nudos)", leido.Huella);
            }
        }

        return null;
    }

    /// <summary>
    /// Una caja de 2 × 2 claros con la planta L × A de IRREGULARIDADES (los numeros a la derecha de «L:» y «A:», o de «B menor:») y las
    /// alturas de entrepiso de la tabla; null si el libro no la tiene.
    /// </summary>
    internal static (ModosEnTresD.Modelo Modelo, string Origen, string Huella)? Caja(LibroCalculo calc, IReadOnlyList<double> alturas)
    {
        var hoja = calc.Hojas.FirstOrDefault(h => SismoDeHoja.Normal(h.Nombre) == "irregularidades");

        if (hoja is null || alturas.Count == 0)
        {
            return null;
        }

        var v = calc.Valores(hoja.Nombre, new RangoCeldas(1, 1, 200, 20));
        double? Junto(string rotulo)
        {
            foreach (var ((f, c), o) in v.OrderBy(x => x.Key.Fila))
            {
                if (o is string s && SismoDeHoja.Normal(s) == rotulo && v.TryGetValue((f, c + 1), out var n) && n is double d && d > 0 && double.IsFinite(d))
                {
                    return d;
                }
            }

            return null;
        }

        if (Junto("l") is not { } largo || (Junto("a") ?? Junto("b menor")) is not { } ancho)
        {
            return null;
        }

        return (CajaDe(largo, ancho, alturas),
            $"una caja de 2 × 2 claros con la planta de IRREGULARIDADES (L = {largo.ToString("0.##", CultureInfo.InvariantCulture)} m en X, "
            + $"A = {ancho.ToString("0.##", CultureInfo.InvariantCulture)} m en Y; no hay modelo guardado en MODOS DE VIBRACION)",
            "caja|" + largo.ToString("R", CultureInfo.InvariantCulture) + "|" + ancho.ToString("R", CultureInfo.InvariantCulture));
    }

    /// <summary>La caja: nudos en una reticula de 3 × 3 por nivel, columnas, trabes y losas (las de arriba de la base).</summary>
    internal static ModosEnTresD.Modelo CajaDe(double largo, double ancho, IReadOnlyList<double> alturas)
    {
        var xyz = new List<double>();
        var barras = new List<int>();
        var areas = new List<(bool Muro, int[] V)>();
        var z = 0.0;
        int Id(int nivel, int i, int j) => (nivel * 9) + (j * 3) + i;

        for (var n = 0; n <= alturas.Count; n++)
        {
            if (n > 0)
            {
                z += alturas[n - 1];
            }

            for (var j = 0; j < 3; j++)
            {
                for (var i = 0; i < 3; i++)
                {
                    xyz.AddRange(new[] { largo * i / 2, ancho * j / 2, z });
                }
            }

            if (n == 0)
            {
                continue;
            }

            for (var j = 0; j < 3; j++)
            {
                for (var i = 0; i < 3; i++)
                {
                    barras.AddRange(new[] { Id(n - 1, i, j), Id(n, i, j) });

                    if (i < 2)
                    {
                        barras.AddRange(new[] { Id(n, i, j), Id(n, i + 1, j) });
                    }

                    if (j < 2)
                    {
                        barras.AddRange(new[] { Id(n, i, j), Id(n, i, j + 1) });
                    }

                    if (i < 2 && j < 2)
                    {
                        areas.Add((false, new[] { Id(n, i, j), Id(n, i + 1, j), Id(n, i + 1, j + 1), Id(n, i, j + 1) }));
                    }
                }
            }
        }

        return new ModosEnTresD.Modelo(xyz.ToArray(), barras.ToArray(), areas, Math.Max(z, 1e-6));
    }
}

/// <summary>Los desplazamientos de las tablas de la hoja sobre el modelo, como escenas 2D (para la memoria).</summary>
public static class DesplazamientosEnTresD
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>El lienzo, px: el de los modos (el ancho util de la hoja carta).</summary>
    public const double AnchoPx = ModosEnTresD.AnchoPx;

    public const double AltoPx = 460;

    // Lo que ocupa cada cosa en el lienzo, px.
    private const double Margen = 10;
    private const double ArribaDibujo = 70;
    private const double AnchoVista = 420;
    private const double XEscala = 432;
    private const double XEje = 548;
    private const double DerechaPerfil = AnchoPx - 30;
    private const double ArribaPerfil = ArribaDibujo + 34;
    private const double AbajoPerfil = AltoPx - 46;
    private const double GrosorBarra = 2.2;
    private const double GrosorSinDeformar = 0.8;
    private const int TramosPorBarra = 4;

    private static readonly Color32 Negro = Color32.Rgb(31, 35, 40);
    private static readonly Color32 Tenue = Color32.Rgb(107, 114, 128);
    private static readonly Color32 Rejilla = Color32.Rgb(222, 226, 232);
    private static readonly Color32 SinDeformar = Color32.Rgb(184, 190, 199);
    private static readonly Color32 Perfil = Color32.Rgb(31, 79, 209);
    private static readonly Color32 Limite = Color32.Rgb(200, 30, 30);
    private static readonly Color32 Verde = Color32.Rgb(22, 128, 61);

    /// <summary>
    /// Las figuras de las tablas (en su orden), con su pie y su nota; las que no se pueden dibujar van en «avisos». La amplificacion es la
    /// misma en las tablas de un mismo estado.
    /// </summary>
    internal static IReadOnlyList<FiguraDeCadLink> Figuras(IReadOnlyList<DesplazamientosDeUnaDireccion> tablas, ModosEnTresD.Modelo m, string origen,
        string huellaModelo, List<string> avisos, bool extruido = false)
    {
        ArgumentNullException.ThrowIfNull(tablas);
        ArgumentNullException.ThrowIfNull(m);
        ArgumentNullException.ThrowIfNull(avisos);

        // Las unidades del modelo: la altura del modelo contra la de la tabla.
        var (zMin, zMax) = (double.PositiveInfinity, double.NegativeInfinity);

        for (var i = 0; i < m.Nudos; i++)
        {
            zMin = Math.Min(zMin, m.Xyz[(3 * i) + 2]);
            zMax = Math.Max(zMax, m.Xyz[(3 * i) + 2]);
        }

        var alturaTabla = tablas[0].Entrepisos.Sum(e => e.Altura);
        var alturaModelo = zMax - zMin;
        var (unidad, nombreUnidad) = Unidad(alturaModelo, alturaTabla);
        var nota = $"Dibujo de CadLink, no captura de ETABS: los desplazamientos de cada nivel son los de la hoja «{tablas[0].Hoja.Trim()}» (los de ETABS, Story Drifts), "
                   + $"aplicados a {origen}; cada nivel se traslada entero (diafragma rígido) y entre niveles se interpola por su elevación.";

        if (alturaTabla > 0 && Math.Abs((alturaModelo / unidad) - alturaTabla) > 0.05 * alturaTabla)
        {
            nota += $" La altura del modelo ({(alturaModelo / unidad).ToString("0.##", Inv)} m) no es la de la tabla ({alturaTabla.ToString("0.##", Inv)} m): "
                    + "arriba del último nivel de la tabla se toma su desplazamiento.";
        }
        else if (nombreUnidad is not null)
        {
            nota += $" El modelo está en {nombreUnidad}.";
        }

        // La amplificacion, como en los modos: el nudo que mas se mueve a 10 % de la altura (o 6 % del lado mayor de la planta).
        var amp = Amplitud(m);
        var maximos = tablas.GroupBy(t => t.Estado).ToDictionary(g => g.Key, g => g.Max(t => t.Entrepisos.Max(e => Math.Abs(t.DesplazamientoDeDiseno(e)))));

        // Las deformadas (en unidades de |u| / |u|max del estado) y una sola vista para todas.
        var formas = tablas.Select(t => Forma(m, t, zMin, unidad, maximos[t.Estado])).ToList();
        var vista = ModosEnTresD.VistaDelModelo.De(m, formas, amp, Margen, ArribaDibujo, AnchoVista - Margen, AltoPx - ArribaDibujo - Margen - 18);
        var res = new List<FiguraDeCadLink>();

        for (var k = 0; k < tablas.Count; k++)
        {
            var t = tablas[k];
            var umax = maximos[t.Estado];
            // mm del dibujo por mm de la hoja: amp (en unidades del modelo) es umax.
            var escala = umax > 0 ? amp / unidad * 1000 / umax : 0;
            var escena = Escena(m, t, formas[k], amp, umax, escala, vista);

            // Ronda 23: con «Extruido» en la hoja, las barras y las areas como solidos (SolidosDelModelo).
            if (extruido)
            {
                SolidosDelModelo.ExtruirDesplazamientos(escena, m, formas[k], amp, vista, null);
            }

            var huella = "desplazamientos|" + huellaModelo + (extruido ? "|extruido|" + (m.Secciones?.Huella ?? "por-tipo") : string.Empty) + "|" + t.Estado + "|" + t.Direccion + "|" + t.Factor.ToString("R", Inv) + "|"
                         + string.Join(";", t.Entrepisos.Select(e => e.Altura.ToString("R", Inv) + "," + e.Desplazamiento.ToString("R", Inv) + ","
                                                                  + e.Distorsion.ToString("R", Inv) + "," + e.Limite.ToString("R", Inv)));
            res.Add(new FiguraDeCadLink(Pie(t), new[] { escena }, huella) { Notas = new[] { nota } });
        }

        return res;
    }

    /// <summary>A cuanto se dibuja el nudo que mas se mueve (unidades del modelo): 10 % de la altura o, si es mas, 6 % del lado mayor de la planta.</summary>
    internal static double Amplitud(ModosEnTresD.Modelo m)
    {
        double Lado(int d)
        {
            var (lo, hi) = (double.PositiveInfinity, double.NegativeInfinity);

            for (var i = 0; i < m.Nudos; i++)
            {
                lo = Math.Min(lo, m.Xyz[(3 * i) + d]);
                hi = Math.Max(hi, m.Xyz[(3 * i) + d]);
            }

            return m.Nudos == 0 ? 0 : hi - lo;
        }

        return Math.Max(ModosEnTresD.Amplificacion * Math.Max(Lado(2), 1e-9), ModosEnTresD.AmplificacionEnPlanta * Math.Max(Lado(0), Lado(1)));
    }

    // ---------------------------------------------------------------- lo leido de ETABS o SAP2000 (ronda 22)

    /// <summary>El modelo de lo leido (en metros), para dibujarlo como los modos.</summary>
    internal static ModosEnTresD.Modelo ModeloDe(DesplazamientosDeEtabs d)
    {
        var xyz = d.Xyz.Select(v => (double)v).ToArray();
        var areas = new List<(bool Muro, int[] V)>();

        for (var i = 0; i + 1 < d.Areas.Length; i += 2 + d.Areas[i + 1])
        {
            areas.Add((d.Areas[i] != 0, d.Areas.Skip(i + 2).Take(d.Areas[i + 1]).ToArray()));
        }

        var (z0, z1) = (double.PositiveInfinity, double.NegativeInfinity);

        for (var i = 2; i < xyz.Length; i += 3)
        {
            (z0, z1) = (Math.Min(z0, xyz[i]), Math.Max(z1, xyz[i]));
        }

        return new ModosEnTresD.Modelo(xyz, d.Barras, areas, xyz.Length >= 3 ? Math.Max(z1 - z0, 1e-6) : 1);
    }

    /// <summary>Por cuanto se multiplican los desplazamientos leidos de un papel: en colapso, la Q de la tabla (como la hoja: Өdiseño = Өreal·Q); en servicio, 1.</summary>
    internal static double FactorDe(RolDeDesplazamientos r, IEnumerable<DesplazamientosDeUnaDireccion> tablas) =>
        r.Estado == "colapso" && tablas.FirstOrDefault(t => t.Estado == r.Estado && t.Direccion == r.Direccion) is { } t ? t.Factor : 1;

    /// <summary>
    /// De cada caso leido: su deformada (u·q / |u|max del estado, tres por nudo) y el |u|max horizontal del estado (mm, por q): la misma
    /// amplificacion en X y en Y de un estado, como en la hoja y en la vista.
    /// </summary>
    internal static Dictionary<string, (double[] Forma, double Umax, double Q)> Formas(DesplazamientosDeEtabs d, IReadOnlyList<DesplazamientosDeUnaDireccion> tablas)
    {
        var q = d.Casos.ToDictionary(c => c.Rol, c => FactorDe(c.DelRol!, tablas));
        var umax = d.Casos.GroupBy(c => c.DelRol!.Estado).ToDictionary(g => g.Key, g => g.Max(c => c.Mayor.Mm * q[c.Rol]));
        var res = new Dictionary<string, (double[], double, double)>();

        foreach (var c in d.Casos)
        {
            var u = umax[c.DelRol!.Estado];
            var f = new double[d.Nudos * 3];

            for (var i = 0; i < d.Nudos; i++)
            {
                for (var k = 0; k < 3; k++)
                {
                    f[(3 * i) + k] = u > 0 ? c.U[(4 * i) + k] * q[c.Rol] / u : 0;
                }
            }

            res[c.Rol] = (f, u, q[c.Rol]);
        }

        return res;
    }

    /// <summary>
    /// Las figuras con lo leido de ETABS o SAP2000 (la «foto» de la vista 3D de la hoja: la misma vista, los colores y la amplificacion,
    /// encuadrada), una por tabla que tiene su caso, en su orden.
    /// </summary>
    internal static IReadOnlyList<FiguraDeCadLink> FigurasLeidas(IReadOnlyList<DesplazamientosDeUnaDireccion> tablas, DesplazamientosDeEtabs d, List<string> avisos,
        bool extruido = false, SeccionesDelModelo? secciones = null)
    {
        var m = ModeloDe(d);
        var amp = Amplitud(m);
        var formas = Formas(d, tablas);
        var usadas = tablas.Select(t => formas[d.Caso(t.Estado, t.Direccion)!.Rol].Forma).ToList();
        var vista = ModosEnTresD.VistaDelModelo.De(m, usadas, amp, Margen, ArribaDibujo, AnchoVista - Margen, AltoPx - ArribaDibujo - Margen - 18);
        var res = new List<FiguraDeCadLink>();
        var cuando = d.Leido.Length >= 10 ? d.Leido[..10] : d.Leido;

        if (d.Viejo() is { } viejo)
        {
            avisos.Add(viejo);
        }

        for (var k = 0; k < tablas.Count; k++)
        {
            var t = tablas[k];
            var c = d.Caso(t.Estado, t.Direccion)!;
            var (forma, umax, q) = formas[c.Rol];
            var escala = umax > 0 ? amp * 1000 / umax : 0;
            var escena = Escena(m, t, forma, amp, umax, escala, vista);

            // Ronda 23: con «Extruido» en la hoja, las barras y las areas como solidos con sus secciones leidas (SolidosDelModelo).
            if (extruido)
            {
                SolidosDelModelo.ExtruirDesplazamientos(escena, m, forma, amp, vista, secciones);
            }

            var fuente = $"desplazamientos del caso {c.Nombre} leídos de {d.Programa}";
            var nota = $"Foto de la vista 3D de CadLink (la de la hoja «{t.Hoja.Trim()}», la misma vista, colores y amplificación): {fuente} "
                       + (d.Version.Length > 0 ? $"{d.Version} " : string.Empty) + (d.ArchivoCorto.Length > 0 ? $"(modelo «{d.ArchivoCorto}»" + (cuando.Length > 0 ? $", leídos el {cuando}" : string.Empty) + ")" : string.Empty)
                       + $", nudo por nudo ({d.Nudos.ToString(Inv)} nudos; {(c.EsCombinacion ? "combinación" : "caso")}{(c.EsEnvolvente ? ", envolvente: el máximo de cada nudo" : string.Empty)})"
                       + (t.EsColapso ? $"; como en la hoja, por Q = {Q(q)} (desplazamientos de diseño)." : ".");
            var mayor = c.MayorEnSuDireccion;
            var tabla = t.Entrepisos.Count == 0 ? 0 : t.Entrepisos.Max(e => Math.Abs(e.Desplazamiento));

            if (tabla > 0 && mayor > 0 && Math.Abs(mayor - tabla) > 0.15 * Math.Max(mayor, tabla))
            {
                nota += $" Ojo: el mayor desplazamiento en {t.Direccion} leído de {d.Programa} ({Mm(mayor)} mm) no es el ∆real mayor de la tabla ({Mm(tabla)} mm): "
                        + "la tabla o lo leído es de otro análisis.";
            }

            var huella = "desplazamientos-leidos|" + d.Huella + (extruido ? "|extruido|" + (secciones?.Huella ?? "por-tipo") : string.Empty) + "|" + t.Estado + "|" + t.Direccion + "|" + t.Factor.ToString("R", Inv) + "|"
                         + string.Join(";", t.Entrepisos.Select(e => e.Altura.ToString("R", Inv) + "," + e.Desplazamiento.ToString("R", Inv) + ","
                                                                  + e.Distorsion.ToString("R", Inv) + "," + e.Limite.ToString("R", Inv)));
            res.Add(new FiguraDeCadLink(Pie(t) + "; " + fuente, new[] { escena }, huella) { Notas = new[] { nota } });
        }

        return res;
    }

    /// <summary>Las unidades del modelo por metro (1, 100, 1000, 3.2808, 39.37) y su nombre, si no son metros.</summary>
    private static (double Unidad, string? Nombre) Unidad(double alturaModelo, double alturaTabla)
    {
        if (alturaTabla <= 0 || alturaModelo <= 0)
        {
            return (1, null);
        }

        foreach (var (u, nombre) in new[] { (1.0, (string?)null), (1000.0, "mm"), (100.0, "cm"), (3.28084, "pies"), (39.3701, "pulgadas") })
        {
            if (Math.Abs((alturaModelo / u) - alturaTabla) <= 0.15 * alturaTabla)
            {
                return (u, nombre);
            }
        }

        return (1, null);
    }

    /// <summary>
    /// La deformada: cada nudo se mueve en la direccion de la tabla lo que toca a su elevacion sobre la base (interpolado entre los niveles,
    /// 0 en la base y el del ultimo nivel arriba de el), dividido entre el maximo del estado.
    /// </summary>
    internal static double[] Forma(ModosEnTresD.Modelo m, DesplazamientosDeUnaDireccion t, double zBase, double unidad, double umax)
    {
        var (z, u) = Niveles(t);
        var res = new double[m.Xyz.Length];
        var eje = t.Direccion == "X" ? 0 : 1;

        for (var i = 0; i < m.Nudos; i++)
        {
            var h = (m.Xyz[(3 * i) + 2] - zBase) / unidad;
            res[(3 * i) + eje] = umax > 0 ? Interpolar(z, u, h) / umax : 0;
        }

        return res;
    }

    /// <summary>Las elevaciones de los niveles sobre la base (m) y su desplazamiento de diseño (mm), con la base en 0.</summary>
    private static (double[] Z, double[] U) Niveles(DesplazamientosDeUnaDireccion t)
    {
        var z = new double[t.Entrepisos.Count + 1];
        var u = new double[t.Entrepisos.Count + 1];

        for (var i = 0; i < t.Entrepisos.Count; i++)
        {
            z[i + 1] = z[i] + t.Entrepisos[i].Altura;
            u[i + 1] = t.DesplazamientoDeDiseno(t.Entrepisos[i]);
        }

        return (z, u);
    }

    /// <summary>El desplazamiento a la elevacion h (interpolado entre niveles; abajo del primero el suyo, arriba del ultimo el suyo).</summary>
    public static double Interpolar(double[] z, double[] u, double h)
    {
        if (h <= z[0])
        {
            return u[0];
        }

        for (var i = 1; i < z.Length; i++)
        {
            if (h <= z[i])
            {
                var f = z[i] > z[i - 1] ? (h - z[i - 1]) / (z[i] - z[i - 1]) : 1;
                return u[i - 1] + ((u[i] - u[i - 1]) * f);
            }
        }

        return u[^1];
    }

    // ---------------------------------------------------------------- los textos

    private static string Recortar(double d)
    {
        var s = d.ToString(Math.Abs(d) < 0.01 ? "0.000000" : "0.0000", Inv);
        return s.Contains('.', StringComparison.Ordinal) ? s.TrimEnd('0').TrimEnd('.') : s;
    }

    private static string Mm(double v) => v.ToString(Math.Abs(v) >= 100 ? "0.0" : "0.00", Inv);

    private static string Q(double f) => f.ToString("0.##", Inv);

    /// <summary>
    /// «Desplazamientos de servicio en X: distorsión máxima 0.000286 en el entrepiso PB - 1er Niv (límite 0.002); desplazamiento máximo 3.56 mm
    /// en 4to Niv». En colapso, la distorsion de diseño (Q·Өreal) y el desplazamiento de diseño (Δreal·Q).
    /// </summary>
    internal static string Pie(DesplazamientosDeUnaDireccion t)
    {
        var g = t.Gobierna!;
        var arriba = t.Entrepisos.MaxBy(e => Math.Abs(t.DesplazamientoDeDiseno(e)))!;
        var limite = g.Limite > 0 ? $" (límite {Recortar(g.Limite)})" : string.Empty;
        var excede = t.Entrepisos.Where(e => e.Limite > 0 && e.Distorsion > e.Limite * (1 + 1e-9)).ToList();
        var revision = excede.Count == 0 ? string.Empty
            : $"; NO CUMPLE en {excede.Count.ToString(Inv)} entrepiso{(excede.Count == 1 ? string.Empty : "s")}";
        return t.EsColapso
            ? $"Desplazamientos para seguridad contra colapso en {t.Direccion}: distorsión de diseño máxima {Recortar(g.Distorsion)} (Q = {Q(t.Factor)}) "
              + $"en el entrepiso {g.Nombre}{limite}{revision}; desplazamiento máximo de diseño {Mm(t.DesplazamientoDeDiseno(arriba))} mm en {arriba.Nivel}"
            : $"Desplazamientos de servicio en {t.Direccion}: distorsión máxima {Recortar(g.Distorsion)} en el entrepiso {g.Nombre}{limite}{revision}; "
              + $"desplazamiento máximo {Mm(arriba.Desplazamiento)} mm en {arriba.Nivel}";
    }

    // ---------------------------------------------------------------- la escena

    private static Escena2D Escena(ModosEnTresD.Modelo m, DesplazamientosDeUnaDireccion t, double[] u, double amp, double umax, double escala,
        ModosEnTresD.VistaDelModelo v)
    {
        var e = new Escena2D(AnchoPx, AltoPx);
        var n = m.Nudos;
        var sin = new Punto2D[n];
        var con = new Punto2D[n];
        var prof = new double[n];
        var mag = new double[n];

        for (var i = 0; i < n; i++)
        {
            var (x, y, z) = (m.Xyz[3 * i], m.Xyz[(3 * i) + 1], m.Xyz[(3 * i) + 2]);
            var (dx, dy) = (u[3 * i], u[(3 * i) + 1]);
            sin[i] = v.P(x, y, z);
            con[i] = v.P(x + (amp * dx), y + (amp * dy), z);
            prof[i] = v.Profundidad(x + (amp * dx), y + (amp * dy), z);
            mag[i] = Math.Sqrt((dx * dx) + (dy * dy));
        }

        // El titulo, lo que gobierna y lo que se dibuja.
        var g = t.Gobierna!;
        var titulo = (t.EsColapso ? "Seguridad contra colapso (3.3.7.2)" : "Límite de servicio (3.3.7.1)") + $"  ·  dirección {t.Direccion}";
        e.Primitivas.Add(new Texto(new Punto2D(Margen, 8), titulo, Negro, 13.3, AlineacionHorizontal.Izquierda, AlineacionVertical.Arriba, true) { Capa = "titulo" });
        var cumple = t.Cumple;
        var linea2 = (t.EsColapso ? $"Distorsión de diseño máx. {Recortar(g.Distorsion)} = Q·Өreal (Q = {Q(t.Factor)})" : $"Distorsión máx. {Recortar(g.Distorsion)}")
                     + $" en {g.Nombre}" + (g.Limite > 0 ? $"; límite {Recortar(g.Limite)}." : ".");
        e.Primitivas.Add(new Texto(new Punto2D(Margen, 28), linea2, Negro, 11.3, AlineacionHorizontal.Izquierda, AlineacionVertical.Arriba) { Capa = "subtitulo" });

        if (g.Limite > 0)
        {
            // La revision, arriba a la derecha (en verde o en rojo), como en la app.
            e.Primitivas.Add(new Texto(new Punto2D(AnchoPx - 18, 9), cumple ? "CUMPLE" : "NO CUMPLE", cumple ? Verde : Limite, 13.3,
                AlineacionHorizontal.Derecha, AlineacionVertical.Arriba, true) { Capa = "revision" });
        }

        e.Primitivas.Add(new Texto(new Punto2D(Margen, 46),
            $"Vista 3D como en ETABS (planta {ModosEnTresD.Azimut.ToString("0", Inv)}°, elevación {ModosEnTresD.Elevacion.ToString("0", Inv)}°), "
            + $"deformada × {escala.ToString(escala >= 10 ? "0" : "0.#", Inv)}; en gris, sin deformar"
            + (t.EsColapso ? "; desplazamientos de diseño = Δreal × Q." : "."),
            Tenue, 10.7, AlineacionHorizontal.Izquierda, AlineacionVertical.Arriba) { Capa = "subtitulo" });

        // La estructura sin deformar, en gris claro, debajo de todo.
        for (var b = 0; b + 1 < m.Barras.Length; b += 2)
        {
            e.Primitivas.Add(new Linea(sin[m.Barras[b]], sin[m.Barras[b + 1]], SinDeformar, GrosorSinDeformar) { Capa = "sin-deformar" });
        }

        foreach (var (_, vs) in m.Areas)
        {
            e.Primitivas.Add(new Polilinea(vs.Select(i => sin[i]).ToList(), SinDeformar, GrosorSinDeformar, true) { Capa = "sin-deformar" });
        }

        // Las areas de la deformada, de la mas lejana a la mas cercana.
        foreach (var (muro, vs, p) in m.Areas.Select(a => (a.Muro, a.V, P: a.V.Average(i => prof[i]))).OrderByDescending(a => a.P))
        {
            var c = ModosEnTresD.ColorDe(vs.Average(i => mag[i]));
            e.Primitivas.Add(new Poligono(vs.Select(i => con[i]).ToList(), c.ConOpacidad(muro ? ModosEnTresD.OpacidadMuro : ModosEnTresD.OpacidadLosa),
                c.Escalado(0.72).ConOpacidad(0.9), 0.7)
            {
                Capa = muro ? "muro" : "losa",
                Profundidad = p,
            });
        }

        // Las barras, encima, de la mas lejana a la mas cercana; cada una en tramos con el color de su desplazamiento.
        var barras = new List<(int A, int B, double P)>(m.Barras.Length / 2);

        for (var b = 0; b + 1 < m.Barras.Length; b += 2)
        {
            barras.Add((m.Barras[b], m.Barras[b + 1], (prof[m.Barras[b]] + prof[m.Barras[b + 1]]) / 2));
        }

        foreach (var (a, b, _) in barras.OrderByDescending(x => x.P))
        {
            for (var s = 0; s < TramosPorBarra; s++)
            {
                var (t0, t1) = ((double)s / TramosPorBarra, (double)(s + 1) / TramosPorBarra);
                var c = ModosEnTresD.ColorDe(mag[a] + ((mag[b] - mag[a]) * (t0 + t1) / 2));
                e.Primitivas.Add(new Linea(Entre(con[a], con[b], t0), Entre(con[a], con[b], t1), c, GrosorBarra) { Capa = "barra" });
            }
        }

        Escala(e, umax, t);
        ModosEnTresD.Triada(e, v, Margen + 30, AltoPx - Margen - 30);
        PerfilDeDistorsiones(e, t);
        return e;
    }

    private static Punto2D Entre(Punto2D a, Punto2D b, double t) => new(a.X + ((b.X - a.X) * t), a.Y + ((b.Y - a.Y) * t));

    /// <summary>La escala de colores en mm (de 0 al maximo del estado), entre la vista y el perfil.</summary>
    private static void Escala(Escena2D e, double umax, DesplazamientosDeUnaDireccion t)
    {
        var x = XEscala;
        var y0 = ArribaPerfil + 6;
        const double alto = 150, ancho = 12;
        const int pedazos = 30;
        e.Primitivas.Add(new Texto(new Punto2D(x - 2, ArribaPerfil - 20), "Desplaz.", Negro, 11.3, AlineacionHorizontal.Izquierda,
            AlineacionVertical.Arriba, true) { Capa = "leyenda" });
        e.Primitivas.Add(new Texto(new Punto2D(x - 2, ArribaPerfil - 6), t.EsColapso ? "(mm, × Q)" : "(mm)", Tenue, 10, AlineacionHorizontal.Izquierda, AlineacionVertical.Arriba)
        {
            Capa = "leyenda",
        });

        for (var i = 0; i < pedazos; i++)
        {
            var ya = y0 + 8 + (alto * i / pedazos);
            var yb = y0 + 8 + (alto * (i + 1) / pedazos) + (i + 1 < pedazos ? 0.6 : 0);
            var c = ModosEnTresD.ColorDe(1 - ((i + 0.5) / pedazos));
            e.Primitivas.Add(new Poligono(new[] { new Punto2D(x, ya), new Punto2D(x + ancho, ya), new Punto2D(x + ancho, yb), new Punto2D(x, yb) }, c,
                Color32.Transparente, 0) { Capa = "leyenda" });
        }

        e.Primitivas.Add(new Polilinea(new[] { new Punto2D(x, y0 + 8), new Punto2D(x + ancho, y0 + 8), new Punto2D(x + ancho, y0 + 8 + alto), new Punto2D(x, y0 + 8 + alto) },
            Tenue, 0.75, true) { Capa = "leyenda" });

        foreach (var f in new[] { 1.0, 0.5, 0.0 })
        {
            var y = y0 + 8 + (alto * (1 - f));
            e.Primitivas.Add(new Linea(new Punto2D(x + ancho, y), new Punto2D(x + ancho + 3, y), Tenue, 0.75) { Capa = "leyenda" });
            e.Primitivas.Add(new Texto(new Punto2D(x + ancho + 5, y), Mm(umax * f), Negro, 10, AlineacionHorizontal.Izquierda, AlineacionVertical.Centro)
            {
                Capa = "leyenda",
            });
        }

        var yl = y0 + alto + 34;
        e.Primitivas.Add(new Linea(new Punto2D(x - 2, yl), new Punto2D(x + 16, yl), ModosEnTresD.ColorDe(0.85), GrosorBarra) { Capa = "leyenda" });
        e.Primitivas.Add(new Texto(new Punto2D(x + 20, yl), "Deformada", Negro, 10, AlineacionHorizontal.Izquierda, AlineacionVertical.Centro) { Capa = "leyenda" });
        yl += 16;
        e.Primitivas.Add(new Linea(new Punto2D(x - 2, yl), new Punto2D(x + 16, yl), SinDeformar, 1.4) { Capa = "leyenda" });
        e.Primitivas.Add(new Texto(new Punto2D(x + 20, yl), "Sin deformar", Negro, 10, AlineacionHorizontal.Izquierda, AlineacionVertical.Centro) { Capa = "leyenda" });
    }

    /// <summary>
    /// El perfil a la derecha: la distorsion de cada entrepiso (escalones, de la base a la azotea) contra la altura, la linea del limite a
    /// trazos y la mayor marcada, con el nombre de cada nivel a la izquierda del eje.
    /// </summary>
    private static void PerfilDeDistorsiones(Escena2D e, DesplazamientosDeUnaDireccion t)
    {
        var (z, _) = Niveles(t);
        var altura = Math.Max(z[^1], 1e-9);
        var dmax = Math.Max(t.Entrepisos.Max(x => x.Distorsion), t.Entrepisos.Max(x => x.Limite));
        dmax = dmax > 0 ? dmax * 1.18 : 1;
        double X(double d) => XEje + ((DerechaPerfil - XEje) * Math.Clamp(d / dmax, 0, 1.05));
        double Y(double h) => AbajoPerfil - ((AbajoPerfil - ArribaPerfil) * h / altura);

        e.Primitivas.Add(new Texto(new Punto2D(DerechaPerfil, ArribaPerfil - 20), t.EsColapso ? "Distorsión de diseño" : "Distorsión de entrepiso", Negro, 11.3,
            AlineacionHorizontal.Derecha, AlineacionVertical.Arriba, true) { Capa = "perfil" });

        // La rejilla de los niveles y sus nombres.
        var nombres = new[] { "Base" }.Concat(t.Entrepisos.Select(x => x.Nivel)).ToList();
        var paso = Math.Max(1, (int)Math.Ceiling(nombres.Count * 13.0 / (AbajoPerfil - ArribaPerfil)));

        for (var i = 0; i < z.Length; i++)
        {
            var y = Y(z[i]);
            e.Primitivas.Add(new Linea(new Punto2D(XEje, y), new Punto2D(DerechaPerfil, y), Rejilla, 0.7) { Capa = "perfil" });

            if (i % paso == 0 || i == z.Length - 1)
            {
                e.Primitivas.Add(new Texto(new Punto2D(XEje - 5, y), nombres[i], Tenue, 9.8, AlineacionHorizontal.Derecha, AlineacionVertical.Centro) { Capa = "perfil" });
            }
        }

        // Los ejes.
        e.Primitivas.Add(new Linea(new Punto2D(XEje, ArribaPerfil - 4), new Punto2D(XEje, AbajoPerfil), Tenue, 0.9) { Capa = "perfil" });
        e.Primitivas.Add(new Linea(new Punto2D(XEje, AbajoPerfil), new Punto2D(DerechaPerfil, AbajoPerfil), Tenue, 0.9) { Capa = "perfil" });
        if (!t.Entrepisos.Any(x => x.Limite > 0) || X(t.Entrepisos.Where(x => x.Limite > 0).Last().Limite) - XEje > 46)
        {
            e.Primitivas.Add(new Texto(new Punto2D(XEje, AbajoPerfil + 4), "0", Tenue, 9.8, AlineacionHorizontal.Centro, AlineacionVertical.Arriba) { Capa = "perfil" });
        }

        // El limite (a trazos, un escalon por entrepiso por si cambia).
        var lim = t.Entrepisos.Where(x => x.Limite > 0).ToList();

        if (lim.Count > 0)
        {
            for (var i = 0; i < t.Entrepisos.Count; i++)
            {
                if (t.Entrepisos[i].Limite <= 0)
                {
                    continue;
                }

                var xl = X(t.Entrepisos[i].Limite);
                e.Primitivas.Add(new Linea(new Punto2D(xl, Y(z[i])), new Punto2D(xl, Y(z[i + 1])), Limite, 1.4, true) { Capa = "limite" });

                if (i + 1 < t.Entrepisos.Count && t.Entrepisos[i + 1].Limite > 0 && Math.Abs(t.Entrepisos[i + 1].Limite - t.Entrepisos[i].Limite) > 1e-12)
                {
                    e.Primitivas.Add(new Linea(new Punto2D(xl, Y(z[i + 1])), new Punto2D(X(t.Entrepisos[i + 1].Limite), Y(z[i + 1])), Limite, 1.4, true) { Capa = "limite" });
                }
            }

            var l0 = lim[^1].Limite;
            e.Primitivas.Add(new Texto(new Punto2D(X(l0), AbajoPerfil + 4), "límite " + Recortar(l0), Limite, 9.8, AlineacionHorizontal.Centro,
                AlineacionVertical.Arriba) { Capa = "limite" });
        }

        // Las distorsiones: escalones de la base a la azotea; los que pasan del limite, en rojo.
        var puntos = new List<Punto2D> { new(XEje, Y(0)) };

        for (var i = 0; i < t.Entrepisos.Count; i++)
        {
            var xd = X(t.Entrepisos[i].Distorsion);
            puntos.Add(new Punto2D(xd, Y(z[i])));
            puntos.Add(new Punto2D(xd, Y(z[i + 1])));
        }

        puntos.Add(new Punto2D(XEje, Y(z[^1])));
        e.Primitivas.Add(new Poligono(puntos, Perfil.ConOpacidad(0.12), Color32.Transparente, 0) { Capa = "perfil" });

        for (var i = 0; i < t.Entrepisos.Count; i++)
        {
            var x = t.Entrepisos[i];
            var pasa = x.Limite > 0 && x.Distorsion > x.Limite * (1 + 1e-9);
            var xd = X(x.Distorsion);
            e.Primitivas.Add(new Linea(new Punto2D(xd, Y(z[i])), new Punto2D(xd, Y(z[i + 1])), pasa ? Limite : Perfil, 2.2) { Capa = "distorsion" });

            if (i + 1 < t.Entrepisos.Count)
            {
                e.Primitivas.Add(new Linea(new Punto2D(xd, Y(z[i + 1])), new Punto2D(X(t.Entrepisos[i + 1].Distorsion), Y(z[i + 1])), Perfil, 1.2) { Capa = "distorsion" });
            }
        }

        // La mayor, marcada con su valor.
        var gi = t.Entrepisos.ToList().IndexOf(t.Gobierna!);
        var g = t.Entrepisos[gi];
        var pg = new Punto2D(X(g.Distorsion), (Y(z[gi]) + Y(z[gi + 1])) / 2);
        e.Primitivas.Add(new Circulo(pg, 3.4, Color32.Rgb(255, 255, 255), Perfil, 1.6) { Capa = "maxima" });
        var izquierda = pg.X > (XEje + DerechaPerfil) / 2;
        e.Primitivas.Add(new Texto(new Punto2D(pg.X + (izquierda ? -8 : 8), pg.Y), Recortar(g.Distorsion), Perfil, 10, izquierda ? AlineacionHorizontal.Derecha
            : AlineacionHorizontal.Izquierda, AlineacionVertical.Centro, true) { Capa = "maxima" });
    }
}
