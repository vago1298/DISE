namespace CadLink.Diseno.Concreto.Columnas;

// ============================================================================
//  LA REVISIÓN DE UNA COLUMNA (NTC-Concreto 2023, 3.3.5, 5.3, 5.4, 5.5, 6.4, 7.4, 8.4, 14.2.3,
//  14.5 y 14.7)
//
//  Con su armado longitudinal y su refuerzo transversal, contra todas las combinaciones:
//    1. ALCANCE: 6.4.1.1 y 8.4.1 aplican a miembros con Pu ≥ Ag·f'c/10; con menos carga se avisa
//       que la columna trabaja como viga.
//    2. GEOMETRÍA: dimensión mínima y relación de lados (6.4.2.1.1; 8.4.2 en alta, con Ag ≥ Pu/0.5f'c
//       y H/b ≤ 15). Las dimensiones se miden sobre rectas por el centroide (8.4.2.1), lo que sirve
//       igual para rectángulos, círculos, T y L.
//    3. REFUERZO LONGITUDINAL: cuantías (6.4.3.1.1; 8.4.4.1), número de barras (6.4.4.1.1; 8.4.4.2),
//       separación libre (14.2.3), separación máxima entre centros en media y alta (7.4.4.1.1),
//       1.25Ld ≤ H/2 en alta (8.4.4.4) y Ld ≤ 2H/3 en baja y media con sismo (6.4.4.1.4).
//    4. FLEXOCOMPRESIÓN: cada combinación en sus dos extremos y, si los efectos de esbeltez no se
//       desprecian, con los momentos amplificados (3.3.5); la relación radial contra la superficie
//       de diseño (5.4.1.1) o Bresler (5.4.1.2) si así se pide. Se revisan Pu < 0.75Pc y H'/r ≤ 100.
//    5. REFUERZO TRANSVERSAL: diámetros (14.7.3.3, 6.4.4.4.2.6.a y c), lo, so y la separación fuera
//       de lo por grado de ductilidad, 14.7.3.2.b (16db y 48 de), soporte lateral (14.7.3.4), hx, Ash
//       en alta (tabla 8.4.5.4) brazo por brazo, ρs en zunchos (14.7.4.3), paso del zuncho (14.7.4.1),
//       el nudo (6.9.7.1.1, 7.9.2.4, 8.5.3) y la columna bajo elementos discontinuos.
//    6. CORTANTE: CortanteDeColumnas en x y en y.
//    7. TRASLAPES: dónde y cuánto (6.4.4.3 y 14.5 en baja y media; 8.4.4.5 en alta).
//
//  Del programa original se tomaron la revisión de todas las combinaciones con su propia P (no solo
//  la de P máxima), las demandas en los dos extremos y la idea de revisar Ash brazo por brazo en T y
//  L. Se quitaron la cuantía mínima de 1 % como «cuantía inicial» de diseño (aquí es un límite de
//  revisión), los límites de 21.4 y 21.6 de la E.060 y la exención de 21.6.4.1(d) (el núcleo solo
//  resiste: la NTC no la tiene).
//
//  Adaptado de motor/columnas/diseno.py, verificaciones.py y empalmes.py de STRUCTURAL DESIGN
//  (© 2026 Luis Maldonado de la Torre, licencia MIT; ver AGRADECIMIENTOS.md). Las ecuaciones son las
//  de la NTC-Concreto 2023.
// ============================================================================

/// <summary>Una demanda de flexocompresión revisada contra la superficie de interacción.</summary>
/// <param name="Combinacion">La combinación.</param>
/// <param name="Ubicacion">«extremo inferior», «extremo superior» o «a lo largo (amplificados)».</param>
/// <param name="Pu">Carga axial, kg.</param>
/// <param name="Mux">Momento Mx, kg-cm.</param>
/// <param name="Muy">Momento My, kg-cm.</param>
/// <param name="Relacion">Demanda/capacidad con el criterio de la revisión.</param>
/// <param name="Radial">Demanda/capacidad radial (5.4.1.1).</param>
/// <param name="Bresler">Demanda/capacidad con 5.4.1.2 (null si no aplica).</param>
public sealed record DemandaDeFlexocompresion(
    string Combinacion, string Ubicacion, double Pu, double Mux, double Muy, double Relacion, double Radial, double? Bresler);

/// <summary>El traslape del refuerzo longitudinal.</summary>
/// <param name="Varilla">La barra que gobierna (la más gruesa).</param>
/// <param name="Tipo">«a compresión», «clase A» o «clase B».</param>
/// <param name="Longitud">La longitud del traslape, cm.</param>
/// <param name="Desde">Dónde empieza la zona en que se permite (o se recomienda), medido desde la cara inferior, cm.</param>
/// <param name="Hasta">Dónde termina, cm.</param>
/// <param name="Obligatoria">La zona es obligatoria (alta, 8.4.4.5) o solo recomendada.</param>
/// <param name="Nota">De dónde sale.</param>
public sealed record TraslapeDeColumna(VarillaCorrugada Varilla, string Tipo, double Longitud, double Desde, double Hasta, bool Obligatoria, string Nota);

/// <summary>Los límites de detallado del refuerzo transversal de una columna, sin cortante ni Ash.</summary>
/// <param name="ExtremosConfinados">La norma pide extremos confinados (en baja, solo en el tercio inferior y fuera de duales).</param>
/// <param name="CargaAlta">Pu &gt; 0.3Ag·f'c o f'c &gt; 700 kg/cm².</param>
/// <param name="LongitudConfinada">lo, cm (0 sin extremos confinados).</param>
/// <param name="SeparacionConfinada">so máxima, cm.</param>
/// <param name="SeparacionCentral">La máxima fuera de lo, cm.</param>
/// <param name="SeparacionEnNudo">La máxima dentro del nudo, cm.</param>
/// <param name="HxMaximo">hx máximo, cm.</param>
/// <param name="EstribosCerrados">16db y 48 de (14.7.3.2.b), cm.</param>
public sealed record LimitesTransversales(
    bool ExtremosConfinados, bool CargaAlta, double LongitudConfinada, double SeparacionConfinada, double SeparacionCentral,
    double SeparacionEnNudo, double HxMaximo, double EstribosCerrados);

/// <summary>Lo que resulta de revisar una columna.</summary>
public sealed class ResultadoDeColumna : ResultadoDeRevision
{
    /// <summary>La columna revisada.</summary>
    public required ColumnaDeConcreto Columna { get; init; }

    /// <summary>Su superficie de interacción.</summary>
    public required SuperficieDeInteraccion Superficie { get; init; }

    /// <summary>El refuerzo transversal revisado.</summary>
    public required RefuerzoTransversal Transversal { get; init; }

    /// <summary>Las ramas, el soporte lateral y hx que da ese refuerzo.</summary>
    public required ArregloTransversal Arreglo { get; init; }

    /// <summary>Las demandas de flexocompresión revisadas.</summary>
    public List<DemandaDeFlexocompresion> Demandas { get; } = new();

    /// <summary>La amplificación de cada combinación en cada dirección.</summary>
    public List<ResultadoDeEsbeltez> Esbeltez { get; } = new();

    /// <summary>El cortante en x.</summary>
    public CortanteDeColumna? CortanteX { get; internal set; }

    /// <summary>El cortante en y.</summary>
    public CortanteDeColumna? CortanteY { get; internal set; }

    /// <summary>El traslape.</summary>
    public TraslapeDeColumna? Traslape { get; internal set; }

    /// <summary>¿La norma pide extremos confinados (lo con so)? En baja, solo en el tercio inferior y fuera de sistemas duales.</summary>
    public bool ExtremosConfinados { get; internal set; }

    /// <summary>La longitud confinada que pide la norma, cm (0 si no hay extremos confinados).</summary>
    public double LongitudConfinadaRequerida { get; internal set; }

    /// <summary>La separación máxima en lo, cm.</summary>
    public double SeparacionConfinadaMaxima { get; internal set; }

    /// <summary>La separación máxima fuera de lo por detallado (sin el cortante), cm.</summary>
    public double SeparacionCentralMaxima { get; internal set; }

    /// <summary>La separación máxima dentro del nudo, cm.</summary>
    public double SeparacionEnNudoMaxima { get; internal set; }

    /// <summary>La mayor carga axial de compresión con sismo (o de todas, si ninguna tiene sismo), kg.</summary>
    public double PuMaxima { get; internal set; }

    /// <summary>La mayor relación demanda/capacidad de flexocompresión.</summary>
    public double RelacionDeFlexocompresion => Demandas.Count == 0 ? 0 : Demandas.Max(d => d.Relacion);

    /// <summary>La demanda que gobierna la flexocompresión.</summary>
    public DemandaDeFlexocompresion? DemandaGobernante => Demandas.MaxBy(d => d.Relacion);
}

/// <summary>La revisión de columnas.</summary>
public static class RevisionDeColumnas
{
    /// <summary>Revisa la columna con su refuerzo transversal.</summary>
    public static ResultadoDeColumna Revisar(ColumnaDeConcreto columna, RefuerzoTransversal transversal) =>
        Revisar(columna, columna.Armado.Seccion.Superficie(columna.Meridianos), transversal);

    /// <summary>Revisa la columna con una superficie ya calculada (la de su armado).</summary>
    public static ResultadoDeColumna Revisar(ColumnaDeConcreto columna, SuperficieDeInteraccion superficie, RefuerzoTransversal transversal)
    {
        var r = new ResultadoDeColumna
        {
            Columna = columna,
            Superficie = superficie,
            Transversal = transversal,
            Arreglo = ArregloTransversal.De(columna.Armado, transversal)
        };

        r.PuMaxima = PuMaximaConSismo(columna);
        RevisarAlcance(r);
        RevisarGeometria(r);
        RevisarLongitudinal(r);
        Flexocompresion(columna, superficie, r.Demandas, r.Esbeltez, r);
        RevisarConfinamiento(r);
        r.CortanteX = CortanteDeColumnas.Revisar(columna, superficie, r.Arreglo, transversal, DireccionDeCortante.X, r);
        r.CortanteY = CortanteDeColumnas.Revisar(columna, superficie, r.Arreglo, transversal, DireccionDeCortante.Y, r);
        RevisarTraslapes(r);
        return r;
    }

    /// <summary>
    /// Solo la flexocompresión: la mayor relación demanda/capacidad de todas las combinaciones, con
    /// la esbeltez. Es lo que usa el diseño para subir la cuantía.
    /// </summary>
    public static double RelacionMaxima(ColumnaDeConcreto columna, SuperficieDeInteraccion superficie)
    {
        var demandas = new List<DemandaDeFlexocompresion>();
        Flexocompresion(columna, superficie, demandas, new List<ResultadoDeEsbeltez>(), null);
        return demandas.Count == 0 ? 0 : demandas.Max(d => d.Relacion);
    }

    /// <summary>La mayor compresión de las combinaciones con sismo (de todas, si ninguna lo tiene), kg.</summary>
    public static double PuMaximaConSismo(ColumnaDeConcreto columna)
    {
        var sismicas = columna.Combinaciones.Where(k => k.ConSismo).ToList();
        var lista = sismicas.Count > 0 ? sismicas : columna.Combinaciones.ToList();
        return lista.Count == 0 ? 0 : lista.Max(k => k.Pu);
    }

    private static void RevisarAlcance(ResultadoDeColumna r)
    {
        var col = r.Columna;
        var s = col.Armado.Seccion;
        var limite = s.Ag * s.Concreto.Fc / 10.0;

        if (col.Combinaciones.Count == 0)
        {
            r.Avisos.Add("No hay combinaciones de diseño: solo se revisan los requisitos de detallado.");
            return;
        }

        if (col.Combinaciones.All(k => k.Pu < limite))
        {
            r.Avisos.Add($"En todas las combinaciones Pu < Ag·f'c/10 = {limite:0} kg: 6.4.1.1 y 8.4.1 no aplican y el elemento se "
                         + "diseña como viga (6.3, 7.3 u 8.3). Se revisó de todos modos como columna.");
        }

        if (col.AlturaLibre <= 0)
        {
            r.Avisos.Add("Falta la altura libre H: no se revisan esbeltez, lo ni cortante por capacidad.");
        }
    }

    private static void RevisarGeometria(ResultadoDeColumna r)
    {
        var col = r.Columna;
        var s = col.Armado.Seccion;
        var d = col.Ductilidad;
        var (menor, perpendicular, _) = s.Forma.DimensionesPorElCentroide();
        var minima = ReglasDeColumnas.DimensionMinima(d, col.Grupo);
        var nota = d == Ductilidad.Alta ? "medida sobre una recta que pasa por el centroide"
            : col.Grupo == GrupoDeEstructura.B2 ? "25 cm en el Subgrupo B2" : "30 cm en el Grupo A y el Subgrupo B1 (25 en el B2)";

        r.Agregar(Revision.Minimo("Dimensión transversal mínima", ReglasDeColumnas.Inciso(ReglasDeColumnas.IncisoDeDimensionMinima(d)),
            menor, minima, "cm", nota));

        if (d == Ductilidad.Alta)
        {
            r.Agregar(Revision.Minimo("Menor dimensión entre la perpendicular", ReglasDeColumnas.Inciso("8.4.2.2"),
                menor / perpendicular, ReglasDeColumnas.RelacionDeLadosMinimaAlta, "", $"{menor:0.#}/{perpendicular:0.#}"));

            if (r.PuMaxima > 0)
            {
                r.Agregar(Revision.Minimo("Área bruta contra la carga axial", ReglasDeColumnas.Inciso("8.4.2.3"),
                    s.Ag, r.PuMaxima / (0.5 * s.Concreto.Fc), "cm²", "Ag ≥ Pu/(0.5f'c) con la mayor Pu"));
            }

            if (col.AlturaLibre > 0)
            {
                r.Agregar(Revision.Maximo("Altura libre entre la menor dimensión", ReglasDeColumnas.Inciso("8.4.2.4"),
                    col.AlturaLibre / menor, ReglasDeColumnas.AlturaEntreDimensionMaxima, "", $"H/b = {col.AlturaLibre:0.#}/{menor:0.#}"));
            }
        }
        else
        {
            r.Agregar(Revision.Maximo("Dimensión mayor entre la menor", ReglasDeColumnas.Inciso("6.4.2.1.1"),
                perpendicular / menor, ReglasDeColumnas.RelacionDeLadosMaxima, "", $"{perpendicular:0.#}/{menor:0.#}"));
        }
    }

    private static void RevisarLongitudinal(ResultadoDeColumna r)
    {
        var col = r.Columna;
        var armado = col.Armado;
        var s = armado.Seccion;
        var c = s.Concreto;
        var d = col.Ductilidad;
        var inciso = ReglasDeColumnas.IncisoDeCuantias(d);

        r.Agregar(Revision.Maximo("fy del refuerzo longitudinal", ReglasDeColumnas.Inciso("5.3.3.1 y tabla 2.4.2.2.4.a"), s.Acero.Fy,
            ReglasDeColumnas.FyMaximo(d), "kg/cm²", "marcos: 5 600 en ductilidad baja, 7 000 en media y alta"));
        r.Agregar(Revision.Minimo("Cuantía mínima de refuerzo longitudinal", ReglasDeColumnas.Inciso(inciso), s.Cuantia, ReglasDeColumnas.CuantiaMinima, "",
            $"Ast/Ag = {s.Ast:0.00}/{s.Ag:0.0} ({armado.Descripcion})"));
        r.Agregar(Revision.Maximo("Cuantía máxima de refuerzo longitudinal", ReglasDeColumnas.Inciso(inciso), s.Cuantia, ReglasDeColumnas.CuantiaMaxima(d), ""));

        var circular = armado.Forma == FormaDeColumna.Circular;
        r.Agregar(Revision.Minimo("Número de barras longitudinales", ReglasDeColumnas.Inciso(d == Ductilidad.Alta ? "8.4.4.2" : "6.4.4.1.1"),
            armado.NumeroDeBarras, ReglasDeColumnas.BarrasMinimas(circular), "",
            circular ? "seis dentro de zunchos o estribos circulares" : "cuatro dentro de estribos rectangulares"));

        // Separación libre (14.2.3), entre cada barra y su vecina más cercana.
        var barras = s.Barras;
        var peor = double.PositiveInfinity;
        var pedida = 0.0;

        for (var i = 0; i < barras.Count; i++)
        {
            for (var j = i + 1; j < barras.Count; j++)
            {
                var libre = Distancia(barras[i], barras[j]) - ((barras[i].Diametro + barras[j].Diametro) / 2);
                var minimo = DoblecesYSeparaciones.LibreEnColumnas(Math.Max(barras[i].Diametro, barras[j].Diametro), col.TamanoAgregado);

                if (libre - minimo < peor - pedida)
                {
                    peor = libre;
                    pedida = minimo;
                }
            }
        }

        if (barras.Count > 1)
        {
            r.Agregar(Revision.Minimo("Separación libre entre barras longitudinales", ReglasDeColumnas.Inciso("14.2.3"), peor, pedida, "cm",
                "el mayor de 1.5db, 1.5 veces el agregado y 4 cm"));
        }

        // Separación máxima entre centros (7.4.4.1.1; en alta por 8.2.2).
        if (d != Ductilidad.Baja)
        {
            var (sep, limite, dimension) = SeparacionMaximaEntreCentros(armado);
            r.Agregar(Revision.Maximo("Separación entre centros de barras longitudinales", ReglasDeColumnas.Inciso("7.4.4.1.1"),
                sep, limite, "cm", $"el mayor de 20 cm y un tercio de {dimension:0.#} cm"));
        }

        if (col.AlturaLibre <= 0)
        {
            return;
        }

        var gruesa = armado.MasGruesa;
        var ld = Desarrollo.Tension(gruesa, c, s.Acero, CondicionDeAnclaje.Inferior);

        if (d == Ductilidad.Alta)
        {
            r.Agregar(Revision.Maximo("1.25Ld de la barra más gruesa contra H/2", ReglasDeColumnas.Inciso("8.4.4.4"),
                1.25 * ld, col.AlturaLibre / 2, "cm", $"Ld de {gruesa} = {ld:0.0} cm (14.4.2)"));
        }
        else if (col.Combinaciones.Any(k => k.ConSismo))
        {
            r.Agregar(Revision.Maximo("Ld de la barra más gruesa contra 2H/3", ReglasDeColumnas.Inciso("6.4.4.1.4"),
                ld, 2 * col.AlturaLibre / 3, "cm", "si no cumple, hay que revisar el desarrollo de 14.4.1 de otra manera"));
        }

        if (col.PlantaBaja)
        {
            r.Avisos.Add($"Planta baja: las barras se anclan en la cimentación con 1.25Ld = {1.25 * ld:0} cm de {gruesa} (6.4.4.1.3).");
        }
    }

    /// <summary>
    /// Revisa la flexocompresión de cada combinación (extremos y, si hace falta, momentos
    /// amplificados) y agrega una revisión por combinación si <paramref name="destino"/> no es null.
    /// </summary>
    private static void Flexocompresion(
        ColumnaDeConcreto col, SuperficieDeInteraccion sup, List<DemandaDeFlexocompresion> demandas, List<ResultadoDeEsbeltez> esbeltez,
        ResultadoDeRevision? destino)
    {
        var s = col.Armado.Seccion;
        var datosX = col.EsbeltezEnX ?? new DatosDeEsbeltez();
        var datosY = col.EsbeltezEnY ?? new DatosDeEsbeltez();
        var bresler = col.Criterio == CriterioBiaxial.Bresler && s.Forma.EsRectangular;
        ResultadoDeEsbeltez? peorX = null, peorY = null;

        foreach (var k in col.Combinaciones)
        {
            var ex = EsbeltezDeColumnas.Amplificar(s, EjeDeFlexion.X, k.Pu, k.MuxInferior, k.MuxSuperior, k.MuxInferiorLateral,
                k.MuxSuperiorLateral, k.BetaDns, datosX, col.AlturaLibre);
            var ey = EsbeltezDeColumnas.Amplificar(s, EjeDeFlexion.Y, k.Pu, k.MuyInferior, k.MuySuperior, k.MuyInferiorLateral,
                k.MuySuperiorLateral, k.BetaDns, datosY, col.AlturaLibre);
            esbeltez.Add(ex);
            esbeltez.Add(ey);

            var casos = new List<(string Ubicacion, double Mx, double My)>
            {
                ("extremo inferior", ex.MomentoInferior, ey.MomentoInferior),
                ("extremo superior", ex.MomentoSuperior, ey.MomentoSuperior)
            };

            // A lo largo: los momentos del análisis amplificados en los dos ejes a la vez; y, en el eje
            // donde gobierna la excentricidad mínima (3.3.5.2.4.3), el momento mínimo amplificado
            // solo, porque la mínima se aplica en cada eje por separado.
            if (ex.RevisarALoLargo || ey.RevisarALoLargo)
            {
                casos.Add(("a lo largo (amplificados)", ex.McSinMinimo, ey.McSinMinimo));
            }

            if (ex.RevisarALoLargo && Math.Abs(ex.Mc - ex.McSinMinimo) > 1e-9 * Math.Max(1, Math.Abs(ex.Mc)))
            {
                casos.Add(("a lo largo, excentricidad mínima en x", ex.Mc, 0));
            }

            if (ey.RevisarALoLargo && Math.Abs(ey.Mc - ey.McSinMinimo) > 1e-9 * Math.Max(1, Math.Abs(ey.Mc)))
            {
                casos.Add(("a lo largo, excentricidad mínima en y", 0, ey.Mc));
            }

            DemandaDeFlexocompresion? gobierna = null;

            foreach (var (ubicacion, mx, my) in casos)
            {
                var estable = ex.Estable && ey.Estable;
                var radial = estable ? sup.RelacionRadial(k.Pu, mx, my) : double.PositiveInfinity;
                var b = estable ? sup.Bresler(k.Pu, mx, my)?.Relacion : null;
                var relacion = bresler && b is double rb ? rb : radial;
                var demanda = new DemandaDeFlexocompresion(k.Nombre, ubicacion, k.Pu, mx, my, relacion, radial, b);
                demandas.Add(demanda);

                if (gobierna is null || demanda.Relacion > gobierna.Relacion)
                {
                    gobierna = demanda;
                }
            }

            if (ex.RevisarALoLargo && (peorX is null || ex.EsbeltezEfectiva > peorX.EsbeltezEfectiva || !ex.Estable))
            {
                peorX = ex;
            }

            if (ey.RevisarALoLargo && (peorY is null || ey.EsbeltezEfectiva > peorY.EsbeltezEfectiva || !ey.Estable))
            {
                peorY = ey;
            }

            if (destino is null || gobierna is null)
            {
                continue;
            }

            var criterio = bresler && gobierna.Bresler is not null ? "Bresler (5.4.1.2)" : "relación radial contra la superficie de diseño (5.4.1.1)";
            destino.Agregar(Revision.Resistencia($"Flexocompresión: {k.Nombre}", ReglasDeColumnas.Inciso("5.3.1, 5.4.1 y 3.3.5"),
                gobierna.Relacion, 1.0, "",
                $"{gobierna.Ubicacion}: Pu = {gobierna.Pu:0} kg, Mux = {gobierna.Mux:0}, Muy = {gobierna.Muy:0} kg-cm; {criterio}; "
                + $"esbeltez x: {ex.Nota}; y: {ey.Nota}"));

            foreach (var e in new[] { ex, ey }.Where(e => !e.Estable))
            {
                var eje = e.Eje == EjeDeFlexion.X ? "Mx" : "My";

                if (double.IsFinite(e.Fas))
                {
                    destino.Agregar(Revision.Resistencia($"Estabilidad de la columna ({eje}): {k.Nombre}",
                        ReglasDeColumnas.Inciso("3.3.5.2.4.1"), k.Pu, 0.75 * e.Pc, "kg", "Pu debe ser menor que 0.75Pc"));
                }
                else if (e.Pc > 0)
                {
                    // No restringida sin los datos del entrepiso: Fas se estimó con la columna sola y salió infinito.
                    destino.Agregar(Revision.Resistencia($"Estabilidad de la columna ({eje}): {k.Nombre}",
                        ReglasDeColumnas.Inciso("3.3.5.2.5.2"), k.Pu, 0.75 * e.Pc, "kg",
                        "Fas = 1/(1 − Pu/0.75Pc) con la columna sola (k ≥ 1, βds): con Pu ≥ 0.75Pc es infinito y la columna es inestable"));
                }
                else
                {
                    destino.Agregar(Revision.Minimo($"Estabilidad de la columna ({eje}): {k.Nombre}",
                        ReglasDeColumnas.Inciso("3.3.5.2.5.2"), 0, 1, "",
                        "1 = estable; el Fas del entrepiso es infinito (λest ≥ 1 o ΣPu ≥ 0.75ΣPc): el entrepiso es inestable"));
                }
            }
        }

        if (destino is null)
        {
            return;
        }

        foreach (var (e, nombre) in new[] { (peorX, "Mx"), (peorY, "My") })
        {
            if (e is not null && e.Restringida)
            {
                destino.Agregar(Revision.Maximo($"Esbeltez H'/r para el método de amplificación ({nombre})", ReglasDeColumnas.Inciso("3.3.5.2.2.1"),
                    e.EsbeltezEfectiva, 100.0, "", "con H'/r > 100 hace falta el análisis de segundo orden de 3.3.6"));
            }
        }
    }

    /// <summary>
    /// Los límites de detallado del refuerzo transversal (sin los que piden el cortante y Ash): si
    /// hay extremos confinados, lo, so, la separación central y la del nudo, y hx máximo.
    /// </summary>
    public static LimitesTransversales Limites(ColumnaDeConcreto col, ArregloTransversal arreglo, VarillaCorrugada estribo)
    {
        var armado = col.Armado;
        var s = armado.Seccion;
        var d = col.Ductilidad;
        var circular = armado.Forma == FormaDeColumna.Circular;
        var (menor, _, _) = s.Forma.DimensionesPorElCentroide();
        var mayor = circular ? armado.B : Math.Max(armado.B, armado.H);
        var cargaAlta = ReglasDeColumnas.CargaAxialAlta(PuMaximaConSismo(col), s.Ag, s.Concreto.Fc);
        var extremos = d != Ductilidad.Baja || (!col.SistemaDual && col.TercioInferior);
        var dbMenor = armado.MasDelgada.DiametroCm;
        var cerrados = ReglasDeColumnas.SeparacionDeEstribosCerrados(dbMenor, estribo.DiametroCm);
        var soMax = extremos ? Math.Min(ReglasDeColumnas.SeparacionConfinada(d, s.Acero, dbMenor, menor, arreglo.Hx), cerrados) : cerrados;
        var central = d == Ductilidad.Alta ? Math.Min(ReglasDeColumnas.SeparacionFueraDeLoAlta(s.Acero, dbMenor), cerrados) : cerrados;

        if (col.ApoyaElementosDiscontinuos)
        {
            central = Math.Min(central, soMax);
        }

        var lo = extremos && col.AlturaLibre > 0 ? ReglasDeColumnas.LongitudConfinada(d, col.AlturaLibre, mayor, col.PlantaBaja) : 0;
        var nudo = Math.Min(ReglasDeColumnas.SeparacionEnNudo(d, soMax, col.NudoConfinadoPorVigas), cerrados);
        return new LimitesTransversales(extremos, cargaAlta, lo, soMax, central, nudo, ReglasDeColumnas.HxMaximo(d, cargaAlta), cerrados);
    }

    private static void RevisarConfinamiento(ResultadoDeColumna r)
    {
        var col = r.Columna;
        var armado = col.Armado;
        var acero = armado.Seccion.Acero;
        var d = col.Ductilidad;
        var t = r.Transversal;
        var a = r.Arreglo;
        var circular = armado.Forma == FormaDeColumna.Circular;
        var limites = Limites(col, a, t.Estribo);
        var cargaAlta = limites.CargaAlta;
        var extremos = limites.ExtremosConfinados;
        var cerrados = limites.EstribosCerrados;
        var hx = a.Hx;
        var soMax = limites.SeparacionConfinada;
        var central = limites.SeparacionCentral;

        r.ExtremosConfinados = extremos;
        r.SeparacionConfinadaMaxima = soMax;
        r.SeparacionCentralMaxima = central;
        r.LongitudConfinadaRequerida = limites.LongitudConfinada;
        r.SeparacionEnNudoMaxima = limites.SeparacionEnNudo;

        // Diámetros.
        var minimo = ReglasDeColumnas.OctavosMinimosDelEstribo(armado.MasGruesa);
        r.Agregar(Revision.Minimo("Número de la varilla del estribo", ReglasDeColumnas.Inciso("14.7.3.3 y 6.4.4.4.2.6.a"),
            t.Estribo.Octavos, minimo, "octavos", minimo > 3 ? "#4 con barras del #11 o mayores" : "#3 con barras del #10 o menores"));

        if (!circular && (t.GrapasParalelasAX > 0 || t.GrapasParalelasAY > 0))
        {
            r.Agregar(Revision.Maximo("Varilla de las grapas contra la del estribo", ReglasDeColumnas.Inciso("6.4.4.4.2.6.c"),
                t.GrapaUsada.Octavos, t.Estribo.Octavos, "octavos", "las grapas no pueden ser más gruesas que el estribo"));
        }

        if (!extremos)
        {
            r.Avisos.Add(col.SistemaDual
                ? "Ductilidad baja en sistema dual: solo se piden 6.4.4.4.2.1 y 6.4.4.4.2.2 (6.4.4.4.1.4.1), sin extremos confinados."
                : "Ductilidad baja fuera del tercio inferior: basta con 6.4.4.4.2.1, 6.4.4.4.2.2 y 6.4.4.4.5 (6.4.4.4.2.3).");
        }
        else if (col.AlturaLibre > 0)
        {
            r.Agregar(Revision.Minimo("Longitud de la zona confinada", ReglasDeColumnas.Inciso(ReglasDeColumnas.IncisoDeLongitudConfinada(d)),
                t.LongitudConfinada, r.LongitudConfinadaRequerida, "cm",
                (d == Ductilidad.Alta ? "el mayor del peralte mayor, H/6 y 60 cm" : "el mayor de H/6, la mayor dimensión y 60 cm")
                + (col.PlantaBaja ? "; en planta baja, H/2" : string.Empty)));
        }

        if (extremos)
        {
            var notaSo = d == Ductilidad.Alta
                ? $"el menor de b/4, {(acero.Grado >= 70 ? 4 : acero.Grado >= 56 ? 5 : 6)}db y so = 10 + (35 − hx)/3 con hx = {hx:0.0} cm"
                : $"el menor de {(acero.Grado >= 70 ? 5 : acero.Grado >= 56 ? 6 : 8)}db, {(acero.Grado >= 56 ? 15 : 20)} cm y b/4";
            r.Agregar(Revision.Maximo("Separación del refuerzo transversal en lo", ReglasDeColumnas.Inciso(ReglasDeColumnas.IncisoDeSeparacionConfinada(d) + " y 14.7.3.2"),
                t.SeparacionConfinada, soMax, "cm", notaSo + "; 16db y 48 de del estribo"));
        }
        else
        {
            r.Agregar(Revision.Maximo("Separación de estribos cerrados", ReglasDeColumnas.Inciso("14.7.3.2.b"),
                t.SeparacionConfinada, cerrados, "cm", "16db de la barra longitudinal y 48 de del estribo"));
        }

        r.Agregar(Revision.Maximo("Separación del refuerzo transversal fuera de lo",
            ReglasDeColumnas.Inciso(d == Ductilidad.Alta ? "8.4.5.5 y 14.7.3.2" : "14.7.3.2.b"), t.SeparacionCentral, central, "cm",
            (d == Ductilidad.Alta ? "el menor de 15 cm y 8db; " : string.Empty) + "16db y 48 de"
            + (col.ApoyaElementosDiscontinuos ? "; bajo elementos discontinuos, so en toda la altura (6.4.4.4.2.8, 7.4.4.2.6, 8.4.5.6)" : string.Empty)));

        if (!circular)
        {
            RevisarSoporteLateral(r, cargaAlta, extremos);
        }

        if (d == Ductilidad.Alta && !circular)
        {
            RevisarAsh(r, t.SeparacionConfinada, cargaAlta, 1.0, "en lo", "8.4.5.4");
        }

        if (circular)
        {
            RevisarZuncho(r, cargaAlta);
        }

        // El nudo de arriba.
        var notaNudo = d switch
        {
            Ductilidad.Alta => col.NudoConfinadoPorVigas ? "confinado por cuatro vigas: hasta 15 cm (8.5.3.2.a)" : "la misma de lo (8.5.3.1)",
            Ductilidad.Media => "el so de 7.4.4.2.2 dentro del peralte de la viga más alta (7.9.2.4)",
            _ => col.NudoConfinadoPorVigas ? "nudo confinado por vigas transversales: sin límite propio (6.9.7.1.1.1)" : "20 cm dentro de la viga más alta (6.9.7.1.1.4)"
        };
        r.Agregar(Revision.Maximo("Separación del refuerzo transversal en el nudo", ReglasDeColumnas.Inciso(ReglasDeColumnas.IncisoDelNudo(d)),
            t.SeparacionEnNudoUsada, r.SeparacionEnNudoMaxima, "cm", notaNudo + "; al menos dos capas dentro de la viga menos peraltada (6.9.7.1.1.3)"));

        if (d == Ductilidad.Alta && !circular)
        {
            RevisarAsh(r, t.SeparacionEnNudoUsada, cargaAlta, col.NudoConfinadoPorVigas ? 0.5 : 1.0, "en el nudo",
                col.NudoConfinadoPorVigas ? "8.5.3.2.b" : "8.5.3.1");
        }

        if (d == Ductilidad.Alta && armado.Recubrimiento > 10.0)
        {
            r.Avisos.Add("El recubrimiento pasa de 10 cm: hace falta refuerzo transversal adicional con recubrimiento ≤ 10 cm a no más de 30 cm (8.4.5.7).");
        }

        r.Avisos.Add($"El primer estribo va a no más de so/2 = {t.SeparacionConfinada / 2:0.#} cm de la cara del nudo o del apoyo "
                     + "(6.4.4.4.2.1, 6.4.4.4.2.5, 7.4.4.2.3); con vigas en todos los lados, el último a no más de 8 cm bajo la viga menos peraltada.");
    }

    private static void RevisarSoporteLateral(ResultadoDeColumna r, bool cargaAlta, bool extremos)
    {
        var d = r.Columna.Ductilidad;
        var a = r.Arreglo;
        r.Agregar(Revision.Maximo("Barras alternas sin soporte lateral seguidas", ReglasDeColumnas.Inciso("14.7.3.4.a"),
            a.AlternasSoportadas ? 0 : 1, 0, "", "cada barra de esquina y una sí y otra no deben ir en una esquina de estribo o en una grapa"));
        r.Agregar(Revision.Maximo("Distancia libre de una barra sin soporte a una soportada", ReglasDeColumnas.Inciso("14.7.3.4.b"),
            a.LibreMaxima, 15.0, "cm"));

        if (!extremos)
        {
            return;
        }

        r.Agregar(Revision.Maximo("Separación hx entre barras con soporte lateral", ReglasDeColumnas.Inciso(ReglasDeColumnas.IncisoDeHx(d)),
            a.Hx, ReglasDeColumnas.HxMaximo(d, cargaAlta), "cm",
            cargaAlta ? "Pu > 0.3Ag·f'c (o f'c > 700): límite reducido" : string.Empty));

        if (cargaAlta)
        {
            r.Agregar(Revision.Maximo("Barras del perímetro sin soporte lateral", ReglasDeColumnas.Inciso(ReglasDeColumnas.IncisoDeHx(d)),
                a.BarrasEnElPerimetro - a.Soportadas.Count, 0, "",
                $"con Pu = {r.PuMaxima:0} kg > 0.3Ag·f'c cada barra necesita una esquina de estribo o una grapa"));
        }
    }

    /// <summary>Ash en cada brazo y cada dirección (tabla 8.4.5.4), con un factor (0.5 en nudos confinados, 8.5.3.2.b).</summary>
    private static void RevisarAsh(ResultadoDeColumna r, double s, bool cargaAlta, double factor, string donde, string inciso)
    {
        var armado = r.Columna.Armado;
        var sec = armado.Seccion;
        var c = sec.Concreto;
        var fyt = ReglasDeColumnas.FytDeConfinamiento(sec.Acero);
        var ach = armado.AreaDelNucleo;
        var (valor, ecuacion) = ReglasDeColumnas.AshEntreSbc(sec.Ag, ach, c.Fc, fyt, cargaAlta, r.PuMaxima, r.Arreglo.Nl);
        var varios = r.Arreglo.Brazos.Count > 1;

        for (var i = 0; i < r.Arreglo.Brazos.Count; i++)
        {
            var b = r.Arreglo.Brazos[i];
            var brazo = varios ? $", brazo {i + 1}" : string.Empty;
            r.Agregar(Revision.Minimo($"Ash de las ramas paralelas a x {donde}{brazo}", ReglasDeColumnas.Inciso(inciso),
                b.AreaRamasX, factor * valor * s * b.BcRamasX, "cm²",
                $"{ecuacion} = {valor:0.00000} por s = {s:0.#} y bc = {b.BcRamasX:0.0} cm; Ag/Ach = {sec.Ag:0}/{ach:0}"
                + (factor < 1 ? "; la mitad por el nudo confinado" : string.Empty)));
            r.Agregar(Revision.Minimo($"Ash de las ramas paralelas a y {donde}{brazo}", ReglasDeColumnas.Inciso(inciso),
                b.AreaRamasY, factor * valor * s * b.BcRamasY, "cm²",
                $"{ecuacion} = {valor:0.00000} por s = {s:0.#} y bc = {b.BcRamasY:0.0} cm"));
        }
    }

    private static void RevisarZuncho(ResultadoDeColumna r, bool cargaAlta)
    {
        var col = r.Columna;
        var armado = col.Armado;
        var t = r.Transversal;
        var sec = armado.Seccion;
        var c = sec.Concreto;
        var fyt = ReglasDeColumnas.FytDeConfinamiento(sec.Acero);
        var dc = armado.B - (2 * armado.Recubrimiento);
        var ach = Math.PI * dc * dc / 4;
        var colocada = 4 * t.Estribo.AreaCm2 / (dc * t.SeparacionConfinada);

        if (t.Zuncho || col.Ductilidad == Ductilidad.Alta)
        {
            var (valor, ecuacion) = ReglasDeColumnas.CuantiaVolumetrica(col.Ductilidad, sec.Ag, ach, c.Fc, fyt, cargaAlta, r.PuMaxima);
            r.Agregar(Revision.Minimo("Cuantía volumétrica del zuncho o estribo circular", ReglasDeColumnas.Inciso(col.Ductilidad == Ductilidad.Alta ? "8.4.5.4" : "14.7.4.3"),
                colocada, valor, "", $"ρs = 4Ab/(dc·s) con dc = {dc:0.0} cm y s = {t.SeparacionConfinada:0.#} cm; {ecuacion}"));
        }

        if (t.Zuncho)
        {
            var (minimo, maximo) = ReglasDeColumnas.PasoLibreDelZuncho(col.TamanoAgregado);
            var libre = t.SeparacionConfinada - t.Estribo.DiametroCm;
            r.Agregar(Revision.Minimo("Paso libre del zuncho (mínimo)", ReglasDeColumnas.Inciso("14.7.4.1.a"), libre, minimo, "cm"));
            r.Agregar(Revision.Maximo("Paso libre del zuncho (máximo)", ReglasDeColumnas.Inciso("14.7.4.1.b"), libre, maximo, "cm"));
        }
    }

    private static void RevisarTraslapes(ResultadoDeColumna r)
    {
        var col = r.Columna;
        var armado = col.Armado;
        var s = armado.Seccion;
        var c = s.Concreto;
        var acero = s.Acero;
        var v = armado.MasGruesa;
        var h = col.AlturaLibre;
        var t = r.Transversal;
        var claseB = Desarrollo.TraslapeTension(v, c, acero, CondicionDeAnclaje.Inferior);

        if (col.Ductilidad == Ductilidad.Alta)
        {
            // 8.4.4.5: solo en la mitad central, con 14.5.1 y 14.5.2 (a tensión) y confinados según 8.4.5.2 y 8.4.5.3.
            r.Traslape = new TraslapeDeColumna(v, "clase B", claseB, h / 4, 3 * h / 4, true,
                $"8.4.4.5 con la tabla 14.5.2.1: 1.3Ld de {v}, sin saber si As colocada ≥ 2As requerida se toma la clase B");

            if (h > 0)
            {
                r.Agregar(Revision.Maximo("Traslape dentro de la mitad central", ReglasDeColumnas.Inciso("8.4.4.5"), claseB, h / 2, "cm",
                    "la mitad central mide H/2"));
                r.Agregar(Revision.Maximo("Separación del refuerzo transversal en el traslape", ReglasDeColumnas.Inciso("8.4.4.5, 8.4.5.2 y 8.4.5.3"),
                    t.SeparacionEnTraslapeUsada, r.SeparacionConfinadaMaxima, "cm",
                    "la zona del traslape se confina como lo; el arreglo so-s-so de CadLink no la tiene: se indica aparte"));
            }

            return;
        }

        // Baja y media: ¿en qué esfuerzo trabaja el acero con la excentricidad de cada carga?
        var tension = 0.0;

        foreach (var k in col.Combinaciones)
        {
            foreach (var (mx, my) in new[] { (k.MuxInferior, k.MuyInferior), (k.MuxSuperior, k.MuySuperior) })
            {
                var e = r.Superficie.EstadoEnLaFrontera(k.Pu, mx, my);

                if (e is null)
                {
                    tension = acero.Fy;
                    continue;
                }

                foreach (var b in s.Barras)
                {
                    tension = Math.Max(tension, Math.Min(acero.Fy, -e.Deformacion(b.X, b.Y) * acero.Es));
                }
            }
        }

        if (tension <= 0)
        {
            var ltc = Desarrollo.TraslapeCompresion(v, c, acero);
            var nota = "14.5.5.1";

            if (v.Octavos > 11)
            {
                // 14.5.5.1.2: las barras mayores que el no. 11 llevan además Ltt (la capa común no lo hace).
                ltc = Math.Max(ltc, claseB);
                nota += " y 14.5.5.1.2 (barra mayor que el no. 11: no menos que Ltt)";
            }
            else if (t.Zuncho && armado.Forma == FormaDeColumna.Circular)
            {
                ltc = Math.Max(0.75 * ltc, 30.0);
                nota += "; ×0.75 con zuncho de 14.7.4 (6.4.4.3.2.1.b)";
            }
            else if (CumpleAreaDeTraslape(r))
            {
                ltc = Math.Max(0.83 * ltc, 30.0);
                nota += "; ×0.83 con estribos de área ≥ 0.0015h·s en las dos direcciones (6.4.4.3.2.1.a)";
            }

            r.Traslape = new TraslapeDeColumna(v, "a compresión", ltc, h / 4, 3 * h / 4, false,
                nota + ": en todas las combinaciones el acero queda en compresión (6.4.4.3.2.1)");
        }
        else
        {
            var claseA = tension <= 0.5 * acero.Fy && col.TraslapesAlternados;
            var largo = claseA ? Desarrollo.TraslapeTension(v, c, acero, CondicionDeAnclaje.Inferior, claseA: true) : claseB;
            r.Traslape = new TraslapeDeColumna(v, claseA ? "clase A" : "clase B", largo, h / 4, 3 * h / 4, false,
                $"tabla 6.4.4.3.2.2: esfuerzo de tensión hasta {tension:0} kg/cm²"
                + (tension <= 0.5 * acero.Fy ? (claseA ? " ≤ 0.5fy con traslapes alternados" : " ≤ 0.5fy, pero sin traslapes alternados") : " > 0.5fy"));
        }

        if (h > 0)
        {
            r.Avisos.Add($"Traslape {r.Traslape.Tipo} de {v}: {r.Traslape.Longitud:0} cm; se recomienda en la mitad central "
                         + $"({h / 4:0} a {3 * h / 4:0} cm desde la cara inferior), fuera de las zonas confinadas.");
        }
    }

    /// <summary>¿Los estribos a lo largo del traslape dan al menos 0.0015h·s en cada dirección? (6.4.4.3.2.1.a)</summary>
    private static bool CumpleAreaDeTraslape(ResultadoDeColumna r)
    {
        var s = r.Transversal.SeparacionEnTraslapeUsada;
        var brazos = r.Arreglo.Brazos;

        // Solo cuentan las ramas perpendiculares a la dimensión h: las paralelas a x para el alto en y.
        return brazos.Count > 0 && brazos.All(b => b.AreaRamasX >= 0.0015 * b.Brazo.Alto * s && b.AreaRamasY >= 0.0015 * b.Brazo.Ancho * s);
    }

    /// <summary>La mayor separación entre centros de barras vecinas de una cara, su límite (7.4.4.1.1) y la dimensión de esa cara.</summary>
    private static (double Separacion, double Limite, double Dimension) SeparacionMaximaEntreCentros(ArmadoDeColumna armado)
    {
        var barras = armado.Seccion.Barras;

        if (armado.Forma == FormaDeColumna.Circular)
        {
            var n = barras.Count;
            var mayor = n < 2 ? 0 : Enumerable.Range(0, n).Max(i => Distancia(barras[i], barras[(i + 1) % n]));
            return (mayor, ReglasDeColumnas.SeparacionMaximaEntreBarras(armado.B), armado.B);
        }

        var peor = (Separacion: 0.0, Limite: double.PositiveInfinity, Dimension: 0.0);

        foreach (var cara in armado.Caras)
        {
            var limite = ReglasDeColumnas.SeparacionMaximaEntreBarras(cara.DimensionTransversal);

            for (var i = 0; i + 1 < cara.Barras.Count; i++)
            {
                var sep = Distancia(barras[cara.Barras[i]], barras[cara.Barras[i + 1]]);

                if (sep / limite > peor.Separacion / peor.Limite)
                {
                    peor = (sep, limite, cara.DimensionTransversal);
                }
            }
        }

        return peor;
    }

    private static double Distancia(BarraDeSeccion a, BarraDeSeccion b) => Math.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Y - b.Y) * (a.Y - b.Y)));
}
