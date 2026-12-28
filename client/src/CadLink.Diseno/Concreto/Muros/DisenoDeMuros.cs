using System.Globalization;
using CadLink.Diseno.Concreto.Columnas;

namespace CadLink.Diseno.Concreto.Muros;

// ============================================================================
//  EL DISEÑO AUTOMÁTICO DE UN MURO DE CONCRETO
//
//  Con la geometría del muro (sus paños) y sus fuerzas, propone en cada tramo:
//    1. LA MALLA de cada paño: la varilla y la separación de las verticales y de las
//       horizontales, y una o dos capas. De las varillas permitidas se toma la que da menos acero
//       por metro con una separación múltiplo de 2.5 cm, no menor que la mínima práctica y no
//       mayor que la máxima de la norma, que cumple la cuantía que pide la revisión: ρt con el
//       cortante de diseño (amplificado en alta) y el mínimo del grado (6.5.6, 8.7.3.2.1); ρl con
//       el mínimo, la ec. 6.5.6.2 y ρl ≥ ρt con Hm/Lm ≤ 2 (8.7.5.3). Dos capas si la norma las pide
//       (6.5.7.1.3, 8.7.3.2.2) o si el espesor pasa de 15 cm.
//    2. LOS ELEMENTOS DE BORDE en los extremos libres de los paños y en las esquinas: si la malla
//       sola no da la flexocompresión, o si se requieren elementos de borde (8.7.7). Como en el
//       programa original, se ordenan las opciones (varilla y largo) por área y se busca por
//       bisección la de menor área con relación demanda/capacidad ≤ 1 en todas las estaciones
//       del tramo; el largo nunca es menor que el que pide 8.7.7.4.a.
//    3. SU REFUERZO TRANSVERSAL: columnas de barras a no más de hx (8.7.7.4.f, el menor de 35 cm y
//       2b/3), todas soportadas por esquinas de estribo o grapas; estribos encadenados hasta que su
//       relación de aspecto no pase de dos (8.7.7.4.f); varilla del no. 3 (no. 4 con barras del
//       no. 11 o mayores, 14.7.3.3) y la separación que piden Ash (tabla 8.7.7.4.g) y los topes de
//       separación (8.7.7.4.e, tabla 8.7.7.5.b, 7.5.3.1.2 o las tablas de orilla), redondeada a
//       2.5 cm; si queda por debajo de la mínima práctica se prueba el estribo del no. 4.
//  Se repite revisando todo el muro hasta que el armado deja de cambiar: c, la longitud del borde
//  y el cortante resistente dependen del armado.
//
//  LA SALIDA va en dos formas: la sección armada (que CadLink dibuja con sus barras y estribos) y,
//  por paño, lo que pide el comando «Armar muros» del complemento de Revit: la varilla y la
//  separación de las verticales y de las horizontales, y una o dos parrillas.
//
//  Adaptado de motor/muros/diseno.py (proponer_armado, poner_malla_h, malla_horizontal y
//  proponer_estribos) de STRUCTURAL DESIGN (© 2026 Luis Maldonado de la Torre, licencia MIT; ver
//  AGRADECIMIENTOS.md). Las ecuaciones son las de la NTC-Concreto 2023.
// ============================================================================

/// <summary>Las opciones del diseño automático de muros.</summary>
public sealed class OpcionesDeDisenoDeMuro
{
    /// <summary>Las varillas de la malla, de menor a mayor.</summary>
    public IReadOnlyList<VarillaCorrugada> VarillasDeMalla { get; init; } = new[] { 3.0, 4, 5 }.Select(CatalogoVarillas.Numero).ToList();

    /// <summary>Las varillas de los elementos de borde, de menor a mayor.</summary>
    public IReadOnlyList<VarillaCorrugada> VarillasDeBorde { get; init; } = new[] { 4.0, 5, 6, 8, 10, 12 }.Select(CatalogoVarillas.Numero).ToList();

    /// <summary>A qué múltiplo se redondean hacia abajo las separaciones, cm.</summary>
    public double PasoDeSeparacion { get; init; } = 2.5;

    /// <summary>La menor separación que se propone en la malla, cm (no es de la norma: es para armar).</summary>
    public double SeparacionMinimaDeMalla { get; init; } = 10.0;

    /// <summary>La menor separación de estribos que se propone, cm.</summary>
    public double SeparacionMinimaDeEstribos { get; init; } = 5.0;

    /// <summary>La mayor separación entre columnas de barras del borde, cm (además de hx).</summary>
    public double SeparacionDeBarrasDeBorde { get; init; } = 15.0;

    /// <summary>El largo mínimo de un elemento de borde, cm; 0 para el mayor de 30 cm y t + 10 redondeado a 5 cm.</summary>
    public double LongitudMinimaDeBorde { get; init; }

    /// <summary>Cuánto se alarga el borde en cada opción, cm.</summary>
    public double PasoDeLongitud { get; init; } = 15.0;

    /// <summary>Cuántas veces se revisa y se rearma el muro como máximo.</summary>
    public int Iteraciones { get; init; } = 8;
}

/// <summary>
/// La malla de un paño como la usa el comando «Armar muros» del complemento de Revit y la tabla de
/// CadLink: varilla y separación de verticales y horizontales, y una o dos parrillas.
/// </summary>
/// <param name="Tramo">El tramo.</param>
/// <param name="Pano">El nombre del paño.</param>
/// <param name="Espesor">t, cm.</param>
/// <param name="VarillaVertical">«#4».</param>
/// <param name="SeparacionVerticalCm">Separación de las verticales, cm.</param>
/// <param name="VarillaHorizontal">«#4».</param>
/// <param name="SeparacionHorizontalCm">Separación de las horizontales, cm.</param>
/// <param name="Capas">1 o 2.</param>
public sealed record ArmadoDePano(
    string Tramo, string Pano, double Espesor, string VarillaVertical, double SeparacionVerticalCm, string VarillaHorizontal,
    double SeparacionHorizontalCm, int Capas)
{
    /// <summary>Dos parrillas, una por cara (OpcionesArmadoMuro.DosParrillas de Revit).</summary>
    public bool DosParrillas => Capas >= 2;

    /// <summary>La separación de las verticales en metros, como la pide Revit.</summary>
    public double SeparacionVerticalM => UnidadesMks.CmAMetros(SeparacionVerticalCm);

    /// <summary>La separación de las horizontales en metros.</summary>
    public double SeparacionHorizontalM => UnidadesMks.CmAMetros(SeparacionHorizontalCm);

    /// <summary>Como se escribe en el plano.</summary>
    public string Descripcion => string.Create(CultureInfo.InvariantCulture,
        $"V {VarillaVertical}@{SeparacionVerticalCm:0.#}, H {VarillaHorizontal}@{SeparacionHorizontalCm:0.#}, {(DosParrillas ? "dos parrillas" : "una parrilla")}");
}

/// <summary>Un elemento de borde propuesto, para el dibujo y la memoria.</summary>
/// <param name="Tramo">El tramo.</param>
/// <param name="Nombre">El nombre.</param>
/// <param name="Zona">El rectángulo, cm.</param>
/// <param name="Barras">Número de barras longitudinales.</param>
/// <param name="VarillaLongitudinal">«#6».</param>
/// <param name="Estribo">«#3».</param>
/// <param name="SeparacionCm">Separación de estribos, cm.</param>
/// <param name="EstribosCerrados">Estribos cerrados encadenados.</param>
/// <param name="Grapas">Grapas por separación.</param>
/// <param name="Descripcion">«8#6, E#3@5 + 2G».</param>
public sealed record ArmadoDeBordeDeMuro(
    string Tramo, string Nombre, RectanguloEnPlanta Zona, int Barras, string VarillaLongitudinal, string Estribo, double SeparacionCm, int EstribosCerrados,
    int Grapas, string Descripcion);

/// <summary>Lo que propone el diseño automático.</summary>
public sealed class PropuestaDeMuro
{
    /// <summary>El muro con el armado propuesto.</summary>
    public required MuroDeConcreto Muro { get; init; }

    /// <summary>Su revisión.</summary>
    public required ResultadoDeMuroDeConcreto Resultado { get; init; }

    /// <summary>La malla de cada paño de cada tramo.</summary>
    public List<ArmadoDePano> Mallas { get; } = new();

    /// <summary>Los elementos de borde de cada tramo.</summary>
    public List<ArmadoDeBordeDeMuro> Bordes { get; } = new();

    /// <summary>Lo que hay que avisar del diseño.</summary>
    public List<string> Avisos { get; } = new();

    /// <summary>¿El armado propuesto cumple todas las revisiones?</summary>
    public bool Cumple => Resultado.Cumple;
}

/// <summary>El diseño automático de muros de concreto.</summary>
public static class DisenoDeMuros
{
    /// <summary>
    /// Propone la malla y los elementos de borde de cada tramo del muro. Las mallas y los bordes
    /// que traiga la plantilla se reemplazan.
    /// </summary>
    public static PropuestaDeMuro Disenar(MuroDeConcreto plantilla, OpcionesDeDisenoDeMuro? opciones = null)
    {
        var op = opciones ?? new OpcionesDeDisenoDeMuro();
        var muro = plantilla with { Tramos = plantilla.Tramos.Select(t => t with { Seccion = MallaInicial(t.Seccion, op) }).ToList() };
        var avisos = new List<string>();
        ResultadoDeMuroDeConcreto? r = null;

        for (var vuelta = 0; vuelta < Math.Max(1, op.Iteraciones); vuelta++)
        {
            r = RevisionDeMurosDeConcreto.Revisar(muro);
            var ctx = new ContextoDeMuro(muro);
            var cambio = false;
            var tramos = new List<TramoDeMuro>();

            foreach (var t in muro.Tramos)
            {
                var s = Mallas(t, r, op);
                s = Bordes(ctx, muro, t with { Seccion = s }, r, op, avisos);
                s = Friccion(t.Nombre, s, r, op);
                cambio |= !Igual(s, t.Seccion);
                tramos.Add(t with { Seccion = s });
            }

            muro = muro with { Tramos = tramos };

            if (!cambio)
            {
                break;
            }
        }

        r = RevisionDeMurosDeConcreto.Revisar(muro);
        var p = new PropuestaDeMuro { Muro = muro, Resultado = r };
        p.Avisos.AddRange(avisos.Distinct());

        foreach (var t in muro.Tramos)
        {
            foreach (var pano in t.Seccion.Panos)
            {
                var m = pano.Malla;
                p.Mallas.Add(new ArmadoDePano(t.Nombre, pano.Nombre, pano.Espesor, m.Vertical.Nombre, m.SeparacionVertical, m.Horizontal.Nombre,
                    m.SeparacionHorizontal, m.Capas));
            }

            foreach (var b in t.Seccion.Bordes)
            {
                p.Bordes.Add(new ArmadoDeBordeDeMuro(t.Nombre, b.Nombre, b.Zona, b.NumeroDeBarras, b.VarillaLongitudinal.Nombre, b.Estribo.Nombre, b.Separacion,
                    b.EstribosCerrados, b.GrapasEnX + b.GrapasEnY, b.Descripcion));
            }
        }

        if (!r.Cumple)
        {
            p.Avisos.Add("El armado propuesto no cumple todas las revisiones: ver las fallas (puede hacer falta agrandar el muro o subir f'c).");
        }

        return p;
    }

    /// <summary>La malla mínima de partida: #3 a la separación máxima de 3t y 45 cm, dos capas si t &gt; 15 cm.</summary>
    private static SeccionDeMuro MallaInicial(SeccionDeMuro s, OpcionesDeDisenoDeMuro op)
    {
        var panos = s.Panos.Select(p =>
        {
            var capas = p.Espesor > 15.0 ? 2 : 1;
            var v = op.VarillasDeMalla[0];
            var sep = Redondear(Math.Min(Math.Min(3 * p.Espesor, 45.0), capas * v.AreaCm2 / (p.Espesor * ReglasDeMuros.CuantiaMinima)), op);
            return p with { Malla = new MallaDePano(v, sep, v, sep, capas) { HorizontalesConGancho = true } };
        });
        return new SeccionDeMuro(panos, null, s.Concreto, s.Acero, s.Recubrimiento);
    }

    /// <summary>La malla de cada paño con las cuantías, separaciones y capas que pidió la revisión.</summary>
    private static SeccionDeMuro Mallas(TramoDeMuro t, ResultadoDeMuroDeConcreto r, OpcionesDeDisenoDeMuro op)
    {
        var s = t.Seccion;
        var panos = new List<PanoDeMuro>();

        for (var i = 0; i < s.Panos.Count; i++)
        {
            var p = s.Panos[i];
            var req = r.Mallas.FirstOrDefault(m => m.Tramo == t.Nombre && m.Pano == i);

            if (req is null)
            {
                panos.Add(p);
                continue;
            }

            var capas = req.DosCapas || p.Espesor > 15.0 ? 2 : 1;
            var (vh, sh) = Elegir(p.Espesor, capas, req.RhoTMinima, req.SeparacionHorizontalMaxima, op);
            var rhoT = capas * vh.AreaCm2 / (p.Espesor * sh);

            // La ec. 6.5.6.2 y ρl ≥ ρt con Hm/Lm ≤ 2 (8.7.5.3) dependen de la ρt colocada: se recalculan.
            var hmLm = r.Muro.AlturaTotal / s.LongitudDeLaLinea(i);
            var alta = r.Muro.Ductilidad == Ductilidad.Alta;
            var rhoLMin = req.ConEcuacion ? ReglasDeMuros.CuantiaVerticalMinima(hmLm, rhoT, req.RhoTPorCortante) : req.RhoLMinima;

            if (alta)
            {
                rhoLMin = Math.Max(rhoLMin, ReglasDeMuros.CuantiaMinima);

                if (hmLm <= 2.0)
                {
                    rhoLMin = Math.Max(rhoLMin, rhoT);
                }
            }

            // El cortante por fricción en las juntas de la base del tramo (5.7.2.1): la malla vertical
            // crece en la proporción que le falta a Avf, salvo donde gobierna el tope de la tabla 5.7.2.3.
            var actual = p.Malla.CuantiaVertical(p.Espesor);

            foreach (var j in r.Juntas.Where(j => j.Tramo == t.Nombre && j.Direccion == p.Direccion && !j.TopeGobierna && j.Avf > 0))
            {
                rhoLMin = Math.Max(rhoLMin, actual * j.AvfRequerida / j.Avf);
            }

            var (vv, sv) = Elegir(p.Espesor, capas, rhoLMin, req.SeparacionVerticalMaxima, op);
            var grapas = p.Malla.ConGrapas || req.ConGrapas || r.AlmasConGrapas.Contains((t.Nombre, i));
            panos.Add(p with
            {
                Malla = new MallaDePano(vv, sv, vh, sh, capas)
                {
                    HorizontalesConGancho = true,
                    ConGrapas = grapas,
                    SeparacionDeGrapas = Math.Min(p.Malla.SeparacionDeGrapas, 30.0)
                }
            });
        }

        return s.Con(panos: panos);
    }

    /// <summary>
    /// La malla vertical que pide el cortante por fricción en la junta de la base del tramo (5.7.2.1)
    /// con los elementos de borde ya puestos: Avf es la malla de los paños de la dirección, así que
    /// la cuantía que hace falta es Avf requerida/(t·largo libre), con el largo libre que dejan los
    /// bordes. No se toca donde gobierna el tope de la tabla 5.7.2.3.
    /// </summary>
    private static SeccionDeMuro Friccion(string tramo, SeccionDeMuro s, ResultadoDeMuroDeConcreto r, OpcionesDeDisenoDeMuro op)
    {
        var juntas = r.Juntas.Where(j => j.Tramo == tramo && !j.TopeGobierna).ToList();

        if (juntas.Count == 0)
        {
            return s;
        }

        var panos = s.Panos.ToList();
        var cambio = false;

        foreach (var d in new[] { DireccionDelMuro.X, DireccionDelMuro.Y })
        {
            var requerida = juntas.Where(j => j.Direccion == d).Select(j => j.AvfRequerida).DefaultIfEmpty(0).Max();
            var indices = s.PanosParalelos(d);
            var hay = indices.SelectMany(s.BarrasDeMalla).Sum(b => b.Barra.Area);

            if (requerida <= hay + 1e-9 || hay <= 0)
            {
                continue;
            }

            foreach (var i in indices)
            {
                var p = s.Panos[i];
                var m = p.Malla;
                var rho = m.CuantiaVertical(p.Espesor) * requerida / hay;
                var sMax = Math.Min(m.SeparacionVertical, ReglasDeMuros.SeparacionVerticalMaxima(p.Espesor, s.LongitudDeLaLinea(i), true));
                var (v, sep) = Elegir(p.Espesor, m.Capas, rho, sMax, op);
                panos[i] = p with { Malla = m with { Vertical = v, SeparacionVertical = sep } };
                cambio = true;
            }
        }

        return cambio ? s.Con(panos: panos) : s;
    }

    /// <summary>La varilla y la separación con menos acero por metro que dan la cuantía sin pasar de la separación máxima.</summary>
    private static (VarillaCorrugada VarillaLongitudinal, double Separacion) Elegir(double t, int capas, double rho, double sMax, OpcionesDeDisenoDeMuro op)
    {
        (VarillaCorrugada, double)? mejor = null;
        var menos = double.PositiveInfinity;

        foreach (var v in op.VarillasDeMalla)
        {
            var porCuantia = rho > 0 ? capas * v.AreaCm2 / (t * rho) : double.PositiveInfinity;
            var s = Redondear(Math.Min(sMax, porCuantia), op);

            if (s < op.SeparacionMinimaDeMalla - 1e-9)
            {
                continue;
            }

            var acero = capas * v.AreaCm2 / s;

            if (acero < menos - 1e-9)
            {
                (mejor, menos) = ((v, s), acero);
            }
        }

        if (mejor is { } m)
        {
            return m;
        }

        // Ni la mayor varilla alcanza con la separación mínima: se deja así y la revisión lo reporta.
        return (op.VarillasDeMalla[^1], op.SeparacionMinimaDeMalla);
    }

    /// <summary>Los elementos de borde del tramo: por flexocompresión y donde se requieren (8.7.7).</summary>
    private static SeccionDeMuro Bordes(
        ContextoDeMuro ctx, MuroDeConcreto muro, TramoDeMuro t, ResultadoDeMuroDeConcreto r, OpcionesDeDisenoDeMuro op, List<string> avisos)
    {
        var sinBordes = t.Seccion.Con(bordes: Array.Empty<ElementoDeBorde>());
        var lugares = Lugares(sinBordes);

        if (lugares.Count == 0)
        {
            return sinBordes;
        }

        var bordes = r.Bordes.Where(b => b.Tramo == t.Nombre).ToList();
        var requeridos = bordes.Where(b => b.Requerido).ToList();
        var tMin = sinBordes.EspesorMinimo;
        var lMin = op.LongitudMinimaDeBorde > 0 ? op.LongitudMinimaDeBorde : Math.Max(30.0, Math.Ceiling((tMin + 10.0) / 5.0) * 5.0);
        // El largo cubre el de 8.7.7.4.a de todos los extremos: el de los requeridos y el de las
        // orillas con más de 28/fy, que se confinan en esa misma distancia (8.7.7.5.b). Se deja un
        // paso de 5 cm de holgura porque c crece con el acero que se agrega.
        var lReq = bordes.Select(b => b.LongitudRequerida).DefaultIfEmpty(0).Max();
        var l0 = Math.Max(lMin, Math.Ceiling((lReq + 5.0) / 5.0) * 5.0);
        var especial = requeridos.Count > 0;

        var faltaExtremo = r.Revisiones.Any(x => !x.Cumple && x.Concepto.StartsWith("Cuantía en el extremo", StringComparison.Ordinal)
                                                  && x.Concepto.EndsWith($"tramo «{t.Nombre}»", StringComparison.Ordinal));

        if (!especial && !faltaExtremo && t.Seccion.Bordes.Count == 0 && RelacionMaxima(ctx, t, sinBordes) <= 1.0)
        {
            return sinBordes;
        }

        // 8.7.3.2.4.a: en alta, muros continuos con Hmsc/Lm ≥ 2 llevan en 0.15Lm de cada extremo, en
        // el espesor, una cuantía de 1.6√f'c/fy; se pide a las barras del elemento (sin contar la malla).
        var zc = muro.AlturaDeLaSeccionCritica;
        var hTres = bordes.Select(b => b.AlturaRequerida).DefaultIfEmpty(0).Max();
        var conExtremos = muro.Ductilidad == Ductilidad.Alta && muro.ContinuoDesdeLaBase && muro.UnaSeccionCritica;

        double MinimoDelExtremo(ElementoDeBorde b)
        {
            var d = b.LargoEnX ? DireccionDelMuro.X : DireccionDelMuro.Y;
            var lm = sinBordes.Longitud(d);

            if (!conExtremos || muro.Hmsc / lm < 2.0 || !t.Toca(zc - Math.Max(hTres, lm), zc + Math.Max(hTres, lm)))
            {
                return 0.0;
            }

            return ReglasDeMuros.CuantiaMinimaEnExtremos(sinBordes.Concreto, sinBordes.Acero) * 0.15 * lm * b.Zona.LadoMenor;
        }

        // Las opciones por área: cada varilla con largos crecientes.
        var opciones = new List<(double Area, SeccionDeMuro Seccion, double Largo)>();

        foreach (var v in op.VarillasDeBorde)
        {
            for (var k = 0; k < 5; k++)
            {
                var plantilla = Plantilla(sinBordes, v, l0 + (k * op.PasoDeLongitud), especial, op);

                if (plantilla is null)
                {
                    continue;
                }

                var conBordes = Construir(sinBordes, lugares, plantilla);

                if (conBordes is not null && conBordes.Bordes.All(b => b.AreaDeAcero >= MinimoDelExtremo(b) - 1e-9))
                {
                    opciones.Add((conBordes.Bordes.Sum(b => b.AreaDeAcero), conBordes, plantilla.Longitud));
                }
            }
        }

        if (opciones.Count == 0)
        {
            avisos.Add($"Tramo «{t.Nombre}»: no cupieron elementos de borde en los extremos.");
            return sinBordes;
        }

        // Por área y, a igual área, el más corto: confinarlo cuesta menos y su c es menor.
        opciones.Sort((a, b) => a.Area != b.Area ? a.Area.CompareTo(b.Area) : a.Largo.CompareTo(b.Largo));
        int lo = 0, hi = opciones.Count - 1, elegido = -1;

        while (lo <= hi)
        {
            var m = (lo + hi) / 2;

            if (RelacionMaxima(ctx, t, opciones[m].Seccion) <= 1.0)
            {
                elegido = m;
                hi = m - 1;
            }
            else
            {
                lo = m + 1;
            }
        }

        if (elegido < 0)
        {
            avisos.Add($"Tramo «{t.Nombre}»: ni con el mayor elemento de borde la flexocompresión cumple; conviene agrandar el muro o subir f'c.");
            elegido = opciones.Count - 1;
        }

        // Los estribos de cada elemento: especiales en todo el tramo si en algún extremo se
        // requiere elemento de borde (del lado de la seguridad), con la separación de la zona de la
        // sección crítica si el tramo la toca.
        var elegida = opciones[elegido].Seccion;
        var zonaCritica = t.Toca(zc - hTres, zc + hTres);
        var ajustados = elegida.Bordes.Select(b => AjustarEstribos(elegida, b, muro.Ductilidad, especial, zonaCritica, exento: false, op)).ToList();
        return elegida.Con(bordes: ajustados);
    }

    /// <summary>
    /// Dónde van los elementos de borde: los extremos libres de cada paño y, en las esquinas (dos
    /// paños que terminan en el mismo punto), uno en el primero con el cuadrado común.
    /// </summary>
    private static List<(int Pano, bool EnElMayor)> Lugares(SeccionDeMuro s)
    {
        var salida = new List<(int, bool)>();
        var esquinas = new List<RectanguloEnPlanta>();

        for (var i = 0; i < s.Panos.Count; i++)
        {
            var p = s.Panos[i];
            var d = p.Direccion;
            var r = s.Rectangulos[i];

            foreach (var mayor in new[] { false, true })
            {
                var (s0, s1) = SeccionDeMuro.Extension(r, d);
                var punta = mayor ? s1 : s0;
                var afuera = mayor ? 0.5 : -0.5;
                var (x, y) = d == DireccionDelMuro.X ? (punta + afuera, p.Ordenada) : (p.Ordenada, punta + afuera);
                var continua = s.Rectangulos.Where((_, j) => j != i).Any(q => q.Contiene(x, y, 0));

                if (continua)
                {
                    continue;
                }

                // ¿Es una esquina? Otro paño no paralelo cubre la punta del concreto de este.
                var (xp, yp) = d == DireccionDelMuro.X ? (punta - afuera, p.Ordenada) : (p.Ordenada, punta - afuera);
                var otro = Enumerable.Range(0, s.Panos.Count).FirstOrDefault(j => j != i && s.Panos[j].Direccion != d && s.Rectangulos[j].Contiene(xp, yp, 0), -1);

                if (otro >= 0)
                {
                    // Una sola vez por esquina, en el paño de menor índice. En un encuentro en T (el otro
                    // sigue de largo) va en este paño, con el cuadrado común: es el extremo del alma que
                    // da al patín, donde 8.7.3.2.4 pide acero concentrado y la flexión lo necesita.
                    var ro = s.Rectangulos[otro];
                    var (o0, o1) = SeccionDeMuro.Extension(ro, s.Panos[otro].Direccion);
                    var (f0, f1) = SeccionDeMuro.Franja(r, d);
                    var esEsquina = Math.Abs(o0 - f0) < 1.0 || Math.Abs(o1 - f1) < 1.0;
                    var cuadrado = new RectanguloEnPlanta(Math.Max(r.X0, ro.X0), Math.Max(r.Y0, ro.Y0), Math.Min(r.X1, ro.X1), Math.Min(r.Y1, ro.Y1));

                    if (esEsquina && esquinas.Any(e => SeccionDeMuro.Interseccion(e, cuadrado) > 1e-6))
                    {
                        continue;
                    }

                    esquinas.Add(cuadrado);
                }

                salida.Add((i, mayor));
            }
        }

        return salida;
    }

    /// <summary>
    /// La plantilla de un elemento de borde: columnas a no más de hx, todas soportadas, y en un
    /// elemento especial estribos encadenados con relación de aspecto ≤ 2 que se traslapen el
    /// menor de 15 cm y 2b/3 (8.7.7.4.f). Si con ese largo no hay acomodo, se alarga de centímetro
    /// en centímetro hasta un paso de longitud; si no se encuentra, null.
    /// </summary>
    private static PlantillaDeBorde? Plantilla(SeccionDeMuro s, VarillaCorrugada v, double largo, bool especial, OpcionesDeDisenoDeMuro op)
    {
        var t = s.EspesorMinimo;
        var estribo = CatalogoVarillas.Numero(ReglasDeColumnas.OctavosMinimosDelEstribo(v));
        var inset = s.Recubrimiento + estribo.DiametroCm + (v.DiametroCm / 2);
        var hxMax = especial ? ReglasDeMuros.HxMaximoEnBorde(t) : ReglasDeMuros.HxMaximoEnOrilla;
        var sCol = Math.Min(op.SeparacionDeBarrasDeBorde, hxMax);
        var enEspesor = Math.Max(2, (int)Math.Ceiling(((t - (2 * inset)) / hxMax) - 1e-9) + 1);
        var extra = v.DiametroCm + estribo.DiametroCm;
        var ancho = t - (2 * inset) + extra;
        var traslape = Math.Min(15.0, 2 * t / 3);

        for (var mas = 0; mas < Math.Max(1, (int)op.PasoDeLongitud); mas++)
        {
            var l = largo + mas;
            var tramo = l - (2 * inset);

            if (tramo <= 0)
            {
                continue;
            }

            var minimo = Math.Max(2, (int)Math.Ceiling((tramo / sCol) - 1e-9) + 1);

            for (var n = minimo; n <= minimo + 6; n++)
            {
                var hueco = tramo / (n - 1);

                for (var k = 1; k < n; k++)
                {
                    var rangos = ArregloDeBorde.Tramos(n, k);
                    var aspecto = rangos.Max(r => (((r.Fin - r.Inicio) * hueco) + extra) / ancho);
                    var cruce = k == 1 ? double.PositiveInfinity : hueco + extra;

                    if (!especial || (aspecto <= 2.0 + 1e-9 && cruce >= traslape - 1e-9))
                    {
                        return new PlantillaDeBorde(l, v, n, enEspesor)
                        {
                            Estribo = estribo,
                            Separacion = 10.0,
                            EstribosCerrados = k,
                            GrapasEnElEspesor = Math.Max(0, n - 2),
                            GrapasAlLargo = Math.Max(0, enEspesor - 2)
                        };
                    }
                }
            }

            if (!especial)
            {
                break;
            }
        }

        return null;
    }

    /// <summary>Pone la plantilla en los lugares y ajusta estribos y separación de cada elemento.</summary>
    private static SeccionDeMuro? Construir(SeccionDeMuro s, List<(int Pano, bool EnElMayor)> lugares, PlantillaDeBorde plantilla)
    {
        try
        {
            var zonas = SeccionesDeMuro.Zonas(s, lugares.Select(l => new BordeEnPano(l.Pano, l.EnElMayor, plantilla)));
            return s.Con(bordes: zonas);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    /// <summary>
    /// Ajusta los estribos de cada elemento de borde a lo que pidió la revisión: relación de aspecto,
    /// Ash y separación.
    /// </summary>
    internal static ElementoDeBorde AjustarEstribos(SeccionDeMuro s, ElementoDeBorde b, Ductilidad duc, bool especial, bool zonaCritica, bool exento, OpcionesDeDisenoDeMuro op)
    {
        var mejor = b;

        foreach (var octavos in new[] { b.Estribo.Octavos, 4.0 }.Distinct().Where(o => o >= b.Estribo.Octavos))
        {
            var e = CatalogoVarillas.Numero(octavos);
            var n = Math.Max(2, b.LargoEnX ? b.BarrasEnX : b.BarrasEnY);
            var candidato = b with { Estribo = e, Separacion = 10 };

            if (especial && !exento)
            {
                for (var k = Math.Max(1, b.EstribosCerrados); k < n; k++)
                {
                    candidato = candidato with { EstribosCerrados = k };
                    var prueba = ArregloDeBorde.De(candidato, s.Recubrimiento);

                    if (prueba.RelacionDeAspecto <= 2.0 + 1e-9 && prueba.Traslape >= Math.Min(15.0, 2 * b.Zona.LadoMenor / 3) - 1e-9)
                    {
                        break;
                    }
                }
            }

            var a = ArregloDeBorde.De(candidato, s.Recubrimiento);
            var db = b.VarillaLongitudinal.DiametroCm;
            var tabla = ReglasDeMuros.SeparacionDeLaTabla8775(s.Acero, db, zonaCritica);
            double sMax;

            if (especial)
            {
                sMax = duc == Ductilidad.Alta
                    ? Math.Min(Math.Min(b.Zona.LadoMenor / 3, ReglasDeColumnas.SoPorHx(a.Hx)), tabla)
                    : Math.Min(tabla, b.Zona.LadoMenor / 3);
                var fyt = ReglasDeColumnas.FytDeConfinamiento(s.Acero);
                var (k, _) = ReglasDeMuros.AshEntreSbc(a.Ag, a.Ach, s.Concreto.Fc, fyt);
                var porAsh = Math.Min(a.RamasParalelasAlCorto * e.AreaCm2 / (k * a.BcLargo), a.RamasParalelasAlLargo * e.AreaCm2 / (k * a.BcCorto));
                sMax = Math.Min(sMax, porAsh);
            }
            else
            {
                sMax = duc == Ductilidad.Alta ? tabla : ReglasDeMuros.SeparacionEnOrillaBajaYMedia(s.Acero, db);

                if (duc == Ductilidad.Baja && s.Ast > 0.01 * s.Ag)
                {
                    sMax = Math.Min(sMax, ReglasDeMuros.SeparacionConRestriccionLateral(s.Acero, db, s.EspesorMinimo));
                }
            }

            var sep = Math.Floor((sMax / op.PasoDeSeparacion) + 1e-9) * op.PasoDeSeparacion;
            mejor = candidato with { Separacion = Math.Max(sep, op.SeparacionMinimaDeEstribos) };

            if (sep >= op.SeparacionMinimaDeEstribos - 1e-9)
            {
                return mejor;
            }
        }

        return mejor;
    }

    /// <summary>La mayor relación de flexocompresión de las estaciones del tramo con otra sección.</summary>
    private static double RelacionMaxima(ContextoDeMuro ctx, TramoDeMuro t, SeccionDeMuro s)
    {
        var otro = t with { Seccion = s };
        var mayor = 0.0;

        foreach (var f in ctx.EstacionesDe(t))
        {
            var (m2, m3) = ctx.MomentosDeDiseno(f, otro);
            var d = Math.Abs(m3) >= Math.Abs(m2) ? DireccionDelMuro.X : DireccionDelMuro.Y;
            var sup = ctx.Superficie(ctx.Armada(otro, d, f.Altura));
            mayor = Math.Max(mayor, sup.RelacionRadial(f.P, m2, m3));

            if (mayor > 1.0)
            {
                break;
            }
        }

        return mayor;
    }

    private static double Redondear(double s, OpcionesDeDisenoDeMuro op) => Math.Floor((s / op.PasoDeSeparacion) + 1e-9) * op.PasoDeSeparacion;

    /// <summary>¿Las dos secciones tienen la misma malla y los mismos bordes?</summary>
    private static bool Igual(SeccionDeMuro a, SeccionDeMuro b) =>
        a.Panos.Count == b.Panos.Count && a.Panos.Zip(b.Panos).All(z => z.First.Malla == z.Second.Malla)
        && a.Bordes.Count == b.Bordes.Count && a.Bordes.Zip(b.Bordes).All(z => z.First == z.Second);
}
