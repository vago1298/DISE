namespace CadLink.Diseno.Concreto.Losas;

// ============================================================================
//  LOSA MACIZA EN UNA DIRECCIÓN (NTC-Concreto 2023, 6.6, con 3.3.2.2, 3.3.3, 5.2, 5.5, 13.4 y 13.8)
//
//  Una franja de un metro de ancho, continua sobre sus apoyos, con voladizos opcionales:
//
//    1. ANÁLISIS: elástico con la alternancia de la viva de 3.3.2.2 (AnalisisDeFranjas), o el método
//       simplificado de los coeficientes de la tabla 3.3.3.2 si se pide y se cumplen las condiciones
//       de 3.3.3.1 (prismática, carga uniforme, viva ≤ 3 veces la muerta, al menos dos claros y claros
//       adyacentes que no difieran más del 20 %).
//    2. FLEXIÓN en el paño de los apoyos (6.6.4.3.1) y en el máximo positivo de cada claro, con
//       MR de 5.2, As,mín = 0.0018·b·h (6.6.6.1.1), s ≤ 3h y 45 cm (6.6.7.1.2) y la sección
//       controlada por tensión (6.6.3.3.1). En un extremo monolítico con viga de borde se pide al
//       menos el negativo wu·Ln²/24 de la tabla 3.3.3.2.
//    3. CORTANTE a d del paño (6.6.4.4.2) contra VcR sin estribos (5.5.3.2.1 con λs, 5.5.3.8.1); si
//       Vu ≥ VcR la losa necesitaría Av,mín (6.6.6.3.1) y aquí se marca que no cumple.
//    4. TEMPERATURA: 0.0018·b·h perpendicular al refuerzo principal (13.8.2.1.1, 6.6.7.5.1), con
//       s ≤ 5h y 45 cm (6.6.7.5.2.1).
//    5. DEFLEXIONES: el espesor mínimo de la tabla 6.6.3.1.1 exime del cálculo si la losa no soporta
//       elementos que se dañen (6.6.3.1.1); si no lo cumple o los soporta, la flecha se calcula
//       (6.6.3.2.1) con 13.4: la inmediata con 5L²/(48·Ec·Ie)·[Mc + 0.1(M1 + M2)] (la de las vigas),
//       Ie de la tabla 13.4.3.2 promediada con 13.4.3.5, más la diferida λΔ por la de la carga
//       sostenida, contra 13.4.1.1.
//
//  Adaptado de motor/losas/diseno.py y motor/losas/deflexiones.py de STRUCTURAL DESIGN (© 2026 Luis
//  Maldonado de la Torre, licencia MIT; ver AGRADECIMIENTOS.md). Las ecuaciones son las de la
//  NTC-Concreto 2023: el original usaba φ de la E.060, la Ie de Branson y no alternaba la viva.
// ============================================================================

/// <summary>Cómo se obtienen los momentos de la losa.</summary>
public enum MetodoDeAnalisisDeLosa
{
    /// <summary>Viga continua elástica con alternancia de la viva (3.3.2.2).</summary>
    ElasticoConAlternancia,

    /// <summary>Coeficientes de la tabla 3.3.3.2 y cortantes de la tabla 3.3.3.4 (3.3.3).</summary>
    Coeficientes
}

/// <summary>Una losa maciza en una dirección: sus claros, sus apoyos y sus materiales. Todo en cm y kg/m².</summary>
public sealed record LosaEnUnaDireccion
{
    /// <summary>Como se llama.</summary>
    public string Nombre { get; init; } = "L-1";

    /// <summary>Espesor h, cm.</summary>
    public required double Espesor { get; init; }

    /// <summary>Los claros de izquierda a derecha (los voladizos, si los hay, primero y último).</summary>
    public required IReadOnlyList<ClaroDeFranja> Claros { get; init; }

    /// <summary>El extremo izquierdo.</summary>
    public ExtremoDeLaFranja ExtremoIzquierdo { get; init; } = ExtremoDeLaFranja.Articulado;

    /// <summary>El extremo derecho.</summary>
    public ExtremoDeLaFranja ExtremoDerecho { get; init; } = ExtremoDeLaFranja.Articulado;

    /// <summary>Ancho de cada apoyo (vigas o muros), cm: uno por apoyo, de izquierda a derecha. Vacío: momentos en el eje.</summary>
    public IReadOnlyList<double> AnchosDeApoyo { get; init; } = Array.Empty<double>();

    /// <summary>El concreto.</summary>
    public required MaterialConcreto Concreto { get; init; }

    /// <summary>El acero.</summary>
    public MaterialAcero Acero { get; init; } = new();

    /// <summary>Recubrimiento libre, cm.</summary>
    public double Recubrimiento { get; init; } = 2.0;

    /// <summary>La exposición, para el recubrimiento mínimo (tabla 4.13.3.1); null: solo 4.13.2.2.</summary>
    public ExposicionDeLosa? Exposicion { get; init; }

    /// <summary>Factor de carga de la muerta (NTC-Criterios, grupo B: 1.3).</summary>
    public double FactorDeCargaMuerta { get; init; } = 1.3;

    /// <summary>Factor de carga de la viva (NTC-Criterios, grupo B: 1.5).</summary>
    public double FactorDeCargaViva { get; init; } = 1.5;

    /// <summary>La fracción de la viva factorizada en los patrones de alternancia (3.3.2.2.5: 0.75).</summary>
    public double FraccionDeVivaEnPatrones { get; init; } = 0.75;

    /// <summary>El método de análisis.</summary>
    public MetodoDeAnalisisDeLosa Metodo { get; init; } = MetodoDeAnalisisDeLosa.ElasticoConAlternancia;

    /// <summary>Peso volumétrico del concreto, kg/m³ (para el peso propio).</summary>
    public double PesoDelConcreto { get; init; } = 2400;

    /// <summary>La losa soporta muros divisorios u otros elementos que se dañan con las flechas.</summary>
    public bool SoportaElementosQueSeDanan { get; init; }

    /// <summary>Duración de la carga sostenida, meses (tabla 13.4.4.1).</summary>
    public double MesesDeCargaSostenida { get; init; } = 60;

    /// <summary>El peso propio, kg/m².</summary>
    public double PesoPropio => PesoDelConcreto * Espesor / 100.0;
}

/// <summary>El armado de una losa en una dirección.</summary>
public sealed record ArmadoDeLosaEnUnaDireccion
{
    /// <summary>La malla inferior de cada claro (nada en los voladizos: se pone la mínima).</summary>
    public required IReadOnlyList<MallaDeLosa> Inferior { get; init; }

    /// <summary>La malla superior en cada apoyo, de izquierda a derecha (null si no lleva).</summary>
    public required IReadOnlyList<MallaDeLosa?> Superior { get; init; }

    /// <summary>El acero por contracción y temperatura, perpendicular al principal.</summary>
    public required MallaDeLosa Temperatura { get; init; }
}

/// <summary>Una sección revisada de la losa.</summary>
/// <param name="Donde">«claro 1, positivo», «apoyo 2, paño izquierdo».</param>
/// <param name="Mu">Momento de diseño, kg-cm/m (valor absoluto).</param>
/// <param name="MR">Momento resistente de la malla, kg-cm/m.</param>
/// <param name="Malla">La malla que lo resiste.</param>
public sealed record SeccionDeLosa(string Donde, double Mu, double MR, MallaDeLosa? Malla);

/// <summary>La flecha de un claro.</summary>
/// <param name="Claro">El número de claro (desde 1).</param>
/// <param name="Inmediata">Inmediata con la muerta y toda la viva, cm.</param>
/// <param name="Sostenida">Inmediata con la carga sostenida, cm.</param>
/// <param name="Diferida">λΔ por la sostenida, cm.</param>
/// <param name="Total">Inmediata total más diferida, cm.</param>
/// <param name="Limite">El de 13.4.1.1, cm.</param>
/// <param name="InerciaEfectiva">La Ie promedio con la carga total, cm⁴.</param>
public sealed record DeflexionDeClaro(int Claro, double Inmediata, double Sostenida, double Diferida, double Total, double Limite, double InerciaEfectiva);

/// <summary>Lo que se revisó de una losa en una dirección.</summary>
public sealed class ResultadoDeLosaEnUnaDireccion : ResultadoDeRevision
{
    /// <summary>La envolvente del análisis elástico (null con coeficientes).</summary>
    public EnvolventeDeFranja? Envolvente { get; init; }

    /// <summary>Las secciones de flexión revisadas.</summary>
    public List<SeccionDeLosa> Secciones { get; } = new();

    /// <summary>Las flechas calculadas.</summary>
    public List<DeflexionDeClaro> Deflexiones { get; } = new();

    /// <summary>Peralte efectivo del refuerzo inferior, cm.</summary>
    public double D { get; init; }

    /// <summary>El armado revisado.</summary>
    public ArmadoDeLosaEnUnaDireccion? Armado { get; init; }

    /// <summary>El espesor mínimo de la tabla 6.6.3.1.1 de cada claro, cm.</summary>
    public List<double> EspesoresMinimos { get; } = new();
}

/// <summary>El diseño y la revisión de losas en una dirección.</summary>
public static class DisenoDeLosaEnUnaDireccion
{
    /// <summary>Los momentos de diseño de la losa: positivo de cada claro y negativo en el paño de cada apoyo, y el cortante a d.</summary>
    private sealed record Demandas(double[] Positivos, double[] Negativos, double[] Cortantes, string[] Combinacion, EnvolventeDeFranja? Envolvente);

    /// <summary>Propone el armado (las mallas de menos acero) y revisa la losa.</summary>
    public static ResultadoDeLosaEnUnaDireccion Disenar(LosaEnUnaDireccion losa, IReadOnlyList<VarillaCorrugada>? varillas = null)
    {
        var h = losa.Espesor;
        var dem = Calcular(losa, out _);
        var c = losa.Concreto;
        var a = losa.Acero;
        var sMax = ReglasDeLosas.SeparacionMaximaUnaDireccion(h);

        MallaDeLosa Malla(double mu)
        {
            double? Req(VarillaCorrugada v)
            {
                var d = h - losa.Recubrimiento - (v.DiametroCm / 2);
                var asf = Flexion.AceroRequerido(mu, SeccionDeViga.Rectangular(100, h), d, c, a);
                return asf is null ? null : Math.Max(asf.Value, ReglasDeLosas.AceroMinimo(100, h));
            }

            return ReglasDeLosas.ElegirMalla(Req, sMax, varillas) ?? new MallaDeLosa(CatalogoVarillas.Numero(5), ReglasDeLosas.SeparacionMinima);
        }

        var inferior = dem.Positivos.Select(Malla).ToList();
        var superior = dem.Negativos.Select(m => m > 0 ? Malla(m) : (MallaDeLosa?)null).ToList();
        var temp = ReglasDeLosas.ElegirMalla(_ => ReglasDeLosas.AceroMinimo(100, h), ReglasDeLosas.SeparacionMaximaPorTemperatura(h), varillas)
                   ?? new MallaDeLosa(CatalogoVarillas.Numero(3), ReglasDeLosas.SeparacionMinima);
        return Revisar(losa, new ArmadoDeLosaEnUnaDireccion { Inferior = inferior, Superior = superior, Temperatura = temp });
    }

    /// <summary>Revisa la losa con su armado.</summary>
    public static ResultadoDeLosaEnUnaDireccion Revisar(LosaEnUnaDireccion losa, ArmadoDeLosaEnUnaDireccion armado)
    {
        var c = losa.Concreto;
        var a = losa.Acero;
        var h = losa.Espesor;
        var dem = Calcular(losa, out var avisos);
        var dbInf = armado.Inferior.Count > 0 ? armado.Inferior.Max(m => m.Varilla.DiametroCm) : 1.27;
        var dInf = h - losa.Recubrimiento - (dbInf / 2);
        var r = new ResultadoDeLosaEnUnaDireccion { Envolvente = dem.Envolvente, D = dInf, Armado = armado };
        r.Avisos.AddRange(avisos);

        // Recubrimiento (4.13.2.2.b y 4.13.3.2).
        var rmin = losa.Exposicion is ExposicionDeLosa ex ? ReglasDeLosas.RecubrimientoMinimo(dbInf, ex, c) : Math.Max(dbInf, 1.5);
        r.Agregar(Revision.Minimo("Recubrimiento libre", ReglasDeLosas.Inciso(losa.Exposicion is null ? "4.13.2.2.b" : "4.13.2.2.b y 4.13.3.2"), losa.Recubrimiento, rmin, "cm"));

        var sMax = ReglasDeLosas.SeparacionMaximaUnaDireccion(h);
        var claros = losa.Claros;

        for (var i = 0; i < claros.Count; i++)
        {
            var m = i < armado.Inferior.Count ? armado.Inferior[i] : armado.Inferior[^1];
            var d = h - losa.Recubrimiento - (m.Varilla.DiametroCm / 2);
            var mr = ReglasDeLosas.RevisarFlexion(r, $"claro {i + 1}, positivo (lecho inferior)", dem.Positivos[i], m, h, d, c, a, sMax, "6.6.7.1.2");
            r.Secciones.Add(new SeccionDeLosa($"claro {i + 1}, positivo", dem.Positivos[i], mr, m));
        }

        for (var j = 0; j < dem.Negativos.Length; j++)
        {
            var mu = dem.Negativos[j];
            var m = j < armado.Superior.Count ? armado.Superior[j] : null;

            if (mu <= 0 && m is null)
            {
                continue;
            }

            if (m is null)
            {
                r.Agregar(Revision.Resistencia($"Flexión, apoyo {j + 1}, negativo: falta acero superior", ReglasDeLosas.Inciso("5.2"), mu, 0, "kg-cm/m"));
                r.Secciones.Add(new SeccionDeLosa($"apoyo {j + 1}, negativo", mu, 0, null));
                continue;
            }

            var d = h - losa.Recubrimiento - (m.Varilla.DiametroCm / 2);
            var mr = ReglasDeLosas.RevisarFlexion(r, $"apoyo {j + 1}, negativo (lecho superior)", mu, m, h, d, c, a, sMax, "6.6.7.1.2");
            r.Secciones.Add(new SeccionDeLosa($"apoyo {j + 1}, negativo", mu, mr, m));
        }

        // Cortante a d del paño, sin estribos (5.5.3.2.1 y 6.6.6.3.1).
        var asMin = armado.Inferior.Min(m => m.AceroPorMetro);
        var vc = CortanteUnaDireccion.SinRefuerzo(c, 100, dInf, asMin / (100 * dInf));
        var vu = dem.Cortantes.DefaultIfEmpty(0).Max();
        r.Agregar(Revision.Resistencia("Cortante a d del paño, sin estribos", ReglasDeLosas.Inciso("6.6.4.4.2, 5.5.3.2.1 y 6.6.6.3.1"), vu, vc.VcR, "kg/m",
            $"{vc.Ecuacion} con el ρ del acero inferior menor; si Vu ≥ VcR la losa necesitaría Av,mín"));

        // Temperatura.
        r.Agregar(Revision.Minimo("Acero por contracción y temperatura", ReglasDeLosas.Inciso("13.8.2.1.1 y 6.6.6.4.1"), armado.Temperatura.AceroPorMetro,
            ReglasDeLosas.AceroMinimo(100, h), "cm²/m", $"{armado.Temperatura.Texto}, perpendicular al principal (6.6.7.5.1)"));
        r.Agregar(Revision.Maximo("Separación del acero por temperatura", ReglasDeLosas.Inciso("6.6.7.5.2.1"), armado.Temperatura.Separacion,
            ReglasDeLosas.SeparacionMaximaPorTemperatura(h), "cm", "el menor de 5h y 45 cm"));

        Deflexiones(r, losa, armado, dInf);
        return r;
    }

    /// <summary>Las demandas de diseño: con la envolvente elástica o con los coeficientes de 3.3.3.</summary>
    private static Demandas Calcular(LosaEnUnaDireccion losa, out List<string> avisos)
    {
        avisos = new List<string>();
        var claros = losa.Claros;
        var n = claros.Count;
        var h = losa.Espesor;
        var d = h - losa.Recubrimiento - 0.635;
        var anchos = Enumerable.Range(0, n + 1).Select(j => j < losa.AnchosDeApoyo.Count ? losa.AnchosDeApoyo[j] : 0.0).ToArray();
        var pp = losa.PesoPropio;
        var fd = losa.FactorDeCargaMuerta;
        var fl = losa.FactorDeCargaViva;
        var pos = new double[n];
        var neg = new double[n + 1];
        var cort = new double[n];
        var comb = new string[n];

        if (losa.Metodo == MetodoDeAnalisisDeLosa.Coeficientes)
        {
            var interiores = claros.Where(c => !c.EsVoladizo).ToList();
            var condiciones = interiores.Count >= 2
                && claros.All(c => c.CargaViva <= 3 * (c.CargaMuerta + pp))
                && interiores.Zip(interiores.Skip(1)).All(t => Math.Max(t.First.Longitud, t.Second.Longitud) <= 1.2 * Math.Min(t.First.Longitud, t.Second.Longitud) + 1e-9)
                && !claros.Any(c => c.EsVoladizo);

            if (condiciones)
            {
                for (var i = 0; i < n; i++)
                {
                    var c = claros[i];
                    var wu = ((fd * (c.CargaMuerta + pp)) + (fl * c.CargaViva)) / 100.0;
                    var ln = c.Longitud - (anchos[i] / 2) - (anchos[i + 1] / 2);
                    var extremo = i == 0 || i == n - 1;
                    var restringido = (i == 0 ? losa.ExtremoIzquierdo : losa.ExtremoDerecho) != ExtremoDeLaFranja.Articulado;
                    pos[i] = wu * ln * ln / (extremo ? (restringido ? 14 : 11) : 16);
                    var primerInterior = (i == 0 || i == n - 1) ? 1.15 : 1.0;
                    cort[i] = (primerInterior * wu * ln / 2) - (wu * d);
                    comb[i] = "coeficientes de la tabla 3.3.3.2";
                }

                for (var j = 0; j <= n; j++)
                {
                    if (j == 0 || j == n)
                    {
                        var extremo = j == 0 ? losa.ExtremoIzquierdo : losa.ExtremoDerecho;
                        var c = claros[j == 0 ? 0 : n - 1];
                        var wu = ((fd * (c.CargaMuerta + pp)) + (fl * c.CargaViva)) / 100.0;
                        var ln = c.Longitud - (anchos[j == 0 ? 0 : n] / 2) - (anchos[j == 0 ? 1 : n - 1] / 2);

                        // Monolítico con viga de borde: wu·Ln²/24. Empotrado (continuidad real, p. ej.
                        // un muro de concreto): «todos los demás casos», wu·Ln²/10.
                        neg[j] = extremo switch
                        {
                            ExtremoDeLaFranja.Articulado => 0,
                            ExtremoDeLaFranja.Monolitico => wu * ln * ln / 24,
                            _ => wu * ln * ln / 10
                        };
                        continue;
                    }

                    var c1 = claros[j - 1];
                    var c2 = claros[j];
                    var w = Math.Max(((fd * (c1.CargaMuerta + pp)) + (fl * c1.CargaViva)) / 100.0, ((fd * (c2.CargaMuerta + pp)) + (fl * c2.CargaViva)) / 100.0);
                    var lnProm = ((c1.Longitud - (anchos[j - 1] / 2) - (anchos[j] / 2)) + (c2.Longitud - (anchos[j] / 2) - (anchos[j + 1] / 2))) / 2;
                    neg[j] = w * lnProm * lnProm / 10;
                }

                avisos.Add("Momentos por los coeficientes de la tabla 3.3.3.2 (3.3.3.1 se cumple); no se pueden redistribuir (3.3.3.3).");
                return new Demandas(pos, neg, cort, comb, null);
            }

            avisos.Add("No se cumplen las condiciones de 3.3.3.1 para los coeficientes: se usó el análisis elástico con alternancia de la viva.");
        }

        var env = AnalisisDeFranjas.Envolvente(claros, losa.ExtremoIzquierdo, losa.ExtremoDerecho, pp, fd, fl, losa.FraccionDeVivaEnPatrones);

        for (var i = 0; i < n; i++)
        {
            var c = claros[i];
            pos[i] = c.EsVoladizo ? 0 : Math.Max(0, env.Maximos[i].Max());
            var xa = Math.Min(anchos[i] / 2, c.Longitud / 2);
            var xb = Math.Max(c.Longitud - (anchos[i + 1] / 2), c.Longitud / 2);

            // Cortante a d del paño (6.6.4.4.2).
            var va = c.EsVoladizo && i == 0 ? 0 : env.En(i, Math.Min(xa + d, c.Longitud / 2)).Cortante;
            var vb = c.EsVoladizo && i == n - 1 ? 0 : env.En(i, Math.Max(xb - d, c.Longitud / 2)).Cortante;

            if (c.EsVoladizo)
            {
                va = i == 0 ? env.En(i, Math.Max(xb - d, 0)).Cortante : env.En(i, Math.Min(xa + d, c.Longitud)).Cortante;
                vb = 0;
            }

            cort[i] = Math.Max(va, vb);
            comb[i] = env.Criterio;

            // Negativos en los paños (6.6.4.3.1): el menor de la envolvente a cada lado del apoyo.
            var mIzq = -env.En(i, xa).Minimo;
            var mDer = -env.En(i, xb).Minimo;
            neg[i] = Math.Max(neg[i], mIzq);
            neg[i + 1] = Math.Max(neg[i + 1], mDer);
        }

        // Extremos monolíticos con viga de borde: al menos wu·Ln²/24 en el paño (tabla 3.3.3.2).
        for (var j = 0; j <= n; j += n)
        {
            var extremo = j == 0 ? losa.ExtremoIzquierdo : losa.ExtremoDerecho;
            var c = claros[j == 0 ? 0 : n - 1];

            if (extremo != ExtremoDeLaFranja.Monolitico || c.EsVoladizo)
            {
                continue;
            }

            var wu = ((fd * (c.CargaMuerta + pp)) + (fl * c.CargaViva)) / 100.0;
            var ln = c.Longitud - (anchos[j == 0 ? 0 : n] / 2) - (anchos[j == 0 ? 1 : n - 1] / 2);
            neg[j] = Math.Max(neg[j], wu * ln * ln / 24);
        }

        for (var j = 0; j <= n; j++)
        {
            neg[j] = Math.Max(0, neg[j]);
        }

        return new Demandas(pos, neg, cort, comb, env);
    }

    /// <summary>El espesor mínimo (tabla 6.6.3.1.1) y, si no exime, las flechas (13.4).</summary>
    private static void Deflexiones(ResultadoDeLosaEnUnaDireccion r, LosaEnUnaDireccion losa, ArmadoDeLosaEnUnaDireccion armado, double dInf)
    {
        var c = losa.Concreto;
        var a = losa.Acero;
        var h = losa.Espesor;
        var claros = losa.Claros;
        var n = claros.Count;
        var ec = c.Ec;
        var nMod = a.Es / ec;
        var ig = 100 * h * h * h / 12;
        var mag = ReglasDeLosas.ModuloDeRotura(c) * ig / (h / 2);
        var exime = true;

        for (var i = 0; i < n; i++)
        {
            var cl = claros[i];
            var contIzq = i > 0 || losa.ExtremoIzquierdo == ExtremoDeLaFranja.Empotrado;
            var contDer = i < n - 1 || losa.ExtremoDerecho == ExtremoDeLaFranja.Empotrado;
            var apoyo = cl.EsVoladizo ? ApoyoDeClaro.Voladizo
                : contIzq && contDer ? ApoyoDeClaro.AmbosExtremosContinuos
                : contIzq || contDer ? ApoyoDeClaro.UnExtremoContinuo : ApoyoDeClaro.Simple;
            // No es una revisión que falle: si h es menor, rige la flecha calculada (6.6.3.1.1 y 6.6.3.2.1).
            var hmin = ReglasDeLosas.EspesorMinimoUnaDireccion(cl.Longitud, apoyo, a);
            var cumple = h >= hmin - 1e-9;
            r.EspesoresMinimos.Add(hmin);
            r.Avisos.Add($"Claro {i + 1}: h = {h:0.#} cm {(cumple ? "≥" : "<")} h mín = {hmin:0.00} cm de la tabla 6.6.3.1.1 (L = {cl.Longitud:0} cm, {apoyo})" +
                         (cumple ? "." : ": se calcula la flecha y rige (6.6.3.2.1)."));
            exime &= cumple;
        }

        // Momentos de servicio: la muerta con toda la viva y con la viva media (sostenida), sin factores.
        var pp = losa.PesoPropio;
        var total = claros.Select(cl => (cl.CargaMuerta + pp + cl.CargaViva) / 100.0).ToArray();
        var sostenida = claros.Select(cl => (cl.CargaMuerta + pp + cl.CargaVivaMedia) / 100.0).ToArray();
        var (ti, td) = AnalisisDeFranjas.MomentosEnExtremos(claros, total, losa.ExtremoIzquierdo, losa.ExtremoDerecho);
        var (si, sd) = AnalisisDeFranjas.MomentosEnExtremos(claros, sostenida, losa.ExtremoIzquierdo, losa.ExtremoDerecho);
        var xi = ReglasDeLosas.Xi(losa.MesesDeCargaSostenida, c);

        if (claros.All(cl => cl.CargaVivaMedia <= 0) && claros.Any(cl => cl.CargaViva > 0))
        {
            r.Avisos.Add("No se dio la carga viva media: la flecha diferida se calculó solo con la carga muerta.");
        }

        for (var i = 0; i < n; i++)
        {
            var cl = claros[i];
            var l = cl.Longitud;
            var mInf = armado.Inferior[Math.Min(i, armado.Inferior.Count - 1)];
            var sIzq = i < armado.Superior.Count ? armado.Superior[i] : null;
            var sDer = i + 1 < armado.Superior.Count ? armado.Superior[i + 1] : null;
            var dSup = h - losa.Recubrimiento - 0.635;

            double Ie(double mIzq, double mCen, double mDer)
            {
                var i3 = ReglasDeLosas.InerciaEfectiva(mCen, mag, ig, ReglasDeLosas.SeccionAgrietada(100, dInf, mInf.AceroPorMetro, nMod).Iag);
                var i1 = sIzq is null ? ig : ReglasDeLosas.InerciaEfectiva(mIzq, mag, ig, ReglasDeLosas.SeccionAgrietada(100, dSup, sIzq.AceroPorMetro, nMod).Iag);
                var i2 = sDer is null ? ig : ReglasDeLosas.InerciaEfectiva(mDer, mag, ig, ReglasDeLosas.SeccionAgrietada(100, dSup, sDer.AceroPorMetro, nMod).Iag);

                if (cl.EsVoladizo)
                {
                    return i == 0 ? i2 : i1;
                }

                var contIzq = i > 0 || losa.ExtremoIzquierdo == ExtremoDeLaFranja.Empotrado;
                var contDer = i < n - 1 || losa.ExtremoDerecho == ExtremoDeLaFranja.Empotrado;
                return contIzq && contDer ? (i1 + i2 + (2 * i3)) / 4 : contIzq ? (i1 + (2 * i3)) / 3 : contDer ? (i2 + (2 * i3)) / 3 : i3;
            }

            double Flecha(double mIzq, double mDer, double q, double ie)
            {
                if (cl.EsVoladizo)
                {
                    var m = Math.Abs(i == 0 ? mDer : mIzq);
                    return m * l * l / (4 * ec * ie);
                }

                var mc = AnalisisDeFranjas.EnElClaro(cl, i, n, mIzq, mDer, q, l / 2).M;
                return 5 * l * l / (48 * ec * ie) * (mc + (0.1 * (mIzq + mDer)));
            }

            var mcT = AnalisisDeFranjas.EnElClaro(cl, i, n, ti[i], td[i], total[i], l / 2).M;
            var mcS = AnalisisDeFranjas.EnElClaro(cl, i, n, si[i], sd[i], sostenida[i], l / 2).M;
            var ieT = Ie(ti[i], mcT, td[i]);
            var ieS = Ie(si[i], mcS, sd[i]);
            var inmediata = Flecha(ti[i], td[i], total[i], ieT);
            var deSostenida = Flecha(si[i], sd[i], sostenida[i], ieS);

            // ρ' al centro: la malla superior que llegue al centro (aquí no se cuenta: ρ' = 0) (13.4.4.1).
            var lambda = xi / (1 + (50 * 0.0));
            var diferida = lambda * deSostenida;
            var totalLargo = inmediata + diferida;
            var limite = ReglasDeLosas.DeflexionLimite(l, losa.SoportaElementosQueSeDanan);
            r.Deflexiones.Add(new DeflexionDeClaro(i + 1, inmediata, deSostenida, diferida, totalLargo, limite, ieT));

            if (!exime || losa.SoportaElementosQueSeDanan)
            {
                r.Agregar(Revision.Maximo($"Flecha a largo plazo, claro {i + 1}", ReglasDeLosas.Inciso("13.4.1.1, 13.4.3 y 13.4.4"), totalLargo, limite, "cm",
                    $"inmediata {inmediata:0.000} + λΔ·sostenida = {lambda:0.00}·{deSostenida:0.000} cm; Ie = {ieT:0} cm⁴ (tabla 13.4.3.2, 13.4.3.5)"));
            }
            else
            {
                r.Avisos.Add($"Claro {i + 1}: el espesor cumple la tabla 6.6.3.1.1; la flecha calculada ({totalLargo:0.00} cm contra {limite:0.00} cm) es informativa.");
            }
        }
    }
}
