using CadLink.Diseno.Cimentacion;
using CadLink.Diseno.Concreto.Columnas;
using CadLink.Diseno.Concreto.Vigas;

namespace CadLink.Diseno.Integracion;

// ============================================================================
//  EL DISEÑO COMPLETO DESDE EL ANÁLISIS: DEL MODELO DE FUERZAS A LAS TABLAS DE CADLINK
//
//  Junta todo en el orden en que lo haría el ingeniero:
//    1. revisa la selección de combinaciones contra el modelo (CombinacionesDelModelo.Revisar);
//    2. ensambla y detalla las vigas continuas (EnsambleDeVigas, DetalladorDeVigas);
//    3. apila y diseña las columnas (EnsambleDeColumnas, DisenoDeColumnas);
//    4. propone las zapatas aisladas con las reacciones de la base (EnsambleDeZapatas,
//       DisenoDeZapataAislada), con las varillas de la columna de planta baja ya diseñada como
//       espigas;
//    5. convierte lo propuesto a los renglones de CadLink agrupados por tipo (RenglonesDeCadLink).
//  Lo que se decide en cada paso queda en los avisos: nada se omite en silencio.
//
//  Dos avisos son de este paso y no de los módulos:
//    - en ductilidad media o alta, un tramo sin Vg (no se eligió combinación gravitacional ni hay
//      combinaciones con sismo) dejaría el cortante por capacidad de 8.3.5.1 sin su parte
//      gravitacional;
//    - una viga con más compresión que f'c·Ag/10 en alguna combinación de diseño ya no es un
//      miembro a flexión (NTC-Concreto 2023, 6.3.1.1): se diseña como columna. El detallador
//      revisa la compresión que se le da (la menor con sismo, del lado seguro para Vc); aquí se
//      revisa la mayor.
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>Los materiales, la ductilidad y los criterios con que se diseña desde el análisis.</summary>
public sealed class OpcionesDeIntegracion
{
    /// <summary>El concreto de las vigas.</summary>
    public MaterialConcreto ConcretoDeVigas { get; init; } = new(250);

    /// <summary>El concreto de las columnas.</summary>
    public MaterialConcreto ConcretoDeColumnas { get; init; } = new(250);

    /// <summary>El concreto de las zapatas.</summary>
    public MaterialConcreto ConcretoDeZapatas { get; init; } = new(250);

    /// <summary>
    /// El concreto por el nombre del material de la sección en el modelo; manda sobre los de arriba
    /// cuando el material está aquí.
    /// </summary>
    public IReadOnlyDictionary<string, MaterialConcreto>? ConcretoPorMaterial { get; init; }

    /// <summary>El acero de refuerzo.</summary>
    public MaterialAcero Acero { get; init; } = new();

    /// <summary>El grado de ductilidad (el de la NTC-Sismo 4.2.c: el mayor Q de las dos direcciones).</summary>
    public Ductilidad Ductilidad { get; init; } = Ductilidad.Media;

    /// <summary>El grupo de la estructura.</summary>
    public GrupoDeEstructura Grupo { get; init; } = GrupoDeEstructura.B1;

    /// <summary>Sistema dual (tabla 4.3.1 de la NTC-Sismo), para el confinamiento de columnas de ductilidad baja.</summary>
    public bool SistemaDual { get; init; }

    /// <summary>Recubrimiento libre al estribo en vigas, cm.</summary>
    public double RecubrimientoDeVigas { get; init; } = 4.0;

    /// <summary>Recubrimiento libre al estribo en columnas, cm.</summary>
    public double RecubrimientoDeColumnas { get; init; } = ArmadosDeColumna.RecubrimientoUsual;

    /// <summary>Tamaño máximo del agregado, cm.</summary>
    public double TamanoAgregado { get; init; } = 2.0;

    /// <summary>
    /// La esbeltez de las columnas en las dos direcciones; si no se da, restringidas con k = 1. En
    /// columnas no restringidas todo el momento se toma como lateral (EnsambleDeColumnas).
    /// </summary>
    public DatosDeEsbeltez? Esbeltez { get; init; }

    /// <summary>Las opciones del diseño automático de columnas.</summary>
    public OpcionesDeDisenoDeColumna? OpcionesDeColumnas { get; init; }

    /// <summary>
    /// Inclinaciones del eje neutro de las superficies de interacción de las columnas: 72 (cada 5°)
    /// por omisión; menos es más rápido y más burdo.
    /// </summary>
    public int MeridianosDeColumnas { get; init; } = 72;

    /// <summary>El terreno, para proponer zapatas; sin él no se proponen.</summary>
    public TerrenoDeCimentacion? Terreno { get; init; }

    /// <summary>Los criterios de las zapatas.</summary>
    public CriteriosDeZapata? CriteriosDeZapatas { get; init; }

    /// <summary>Profundidad de desplante de las zapatas, cm.</summary>
    public double Desplante { get; init; } = 150.0;

    /// <summary>Altura, sobre la cara superior de la zapata, de los nudos de la base del modelo, cm.</summary>
    public double AlturaDeLasFuerzas { get; init; }

    /// <summary>Las columnas de lindero, por su nombre («C3 (N1)»): −1, 0 o +1 en x y en y.</summary>
    public IReadOnlyDictionary<string, (int X, int Y)>? Linderos { get; init; }

    /// <summary>Las tolerancias del ensamble.</summary>
    public OpcionesDeEnsamble Ensamble { get; init; } = new();

    /// <summary>Diseñar las vigas.</summary>
    public bool DisenarVigas { get; init; } = true;

    /// <summary>Diseñar las columnas.</summary>
    public bool DisenarColumnas { get; init; } = true;

    /// <summary>Proponer las zapatas.</summary>
    public bool DisenarZapatas { get; init; } = true;
}

/// <summary>Una viga continua ensamblada y detallada.</summary>
public sealed class VigaDisenada
{
    /// <summary>La viga del modelo.</summary>
    public required VigaEnsamblada Viga { get; init; }

    /// <summary>Los datos que recibió el detallador.</summary>
    public required VigaContinuaDeConcreto Datos { get; init; }

    /// <summary>Lo que propuso.</summary>
    public required ArmadoDeVigaContinua Armado { get; init; }
}

/// <summary>Una columna ensamblada y diseñada.</summary>
public sealed class ColumnaDisenada
{
    /// <summary>La columna del modelo.</summary>
    public required ColumnaEnsamblada Columna { get; init; }

    /// <summary>Los datos que recibió el diseño.</summary>
    public required ColumnaDeConcreto Datos { get; init; }

    /// <summary>Lo que propuso.</summary>
    public required DisenoDeColumna Diseno { get; init; }
}

/// <summary>Una zapata ensamblada y propuesta.</summary>
public sealed class ZapataDisenada
{
    /// <summary>La zapata del modelo.</summary>
    public required ZapataEnsamblada Zapata { get; init; }

    /// <summary>Los datos que recibió el dimensionamiento.</summary>
    public required DatosDeZapataAislada Datos { get; init; }

    /// <summary>Lo que propuso.</summary>
    public required ZapataAisladaPropuesta Propuesta { get; init; }
}

/// <summary>Todo lo que sale de diseñar desde el análisis.</summary>
public sealed class ResultadoDeIntegracion
{
    /// <summary>La revisión de las combinaciones elegidas.</summary>
    public required RevisionDeLaSeleccion Seleccion { get; init; }

    /// <summary>Las vigas detalladas.</summary>
    public List<VigaDisenada> Vigas { get; } = new();

    /// <summary>Las columnas diseñadas.</summary>
    public List<ColumnaDisenada> Columnas { get; } = new();

    /// <summary>Las zapatas propuestas.</summary>
    public List<ZapataDisenada> Zapatas { get; } = new();

    /// <summary>Las vigas que no se pudieron ensamblar como viga continua.</summary>
    public List<VigaSinDisenar> SinDisenar { get; } = new();

    /// <summary>Los renglones de la tabla de secciones (trabes y columnas), por tipo.</summary>
    public List<RenglonDeSeccionConcreto> Secciones { get; } = new();

    /// <summary>Los renglones de la tabla de zapatas aisladas, por tipo.</summary>
    public List<RenglonDeZapataAislada> RenglonesDeZapatas { get; } = new();

    /// <summary>Lo que hay que avisar.</summary>
    public List<string> Avisos { get; } = new();

    /// <summary>¿Todo lo diseñado cumple y cada renglón cubre a los elementos de su tipo?</summary>
    public bool Cumple =>
        Vigas.All(v => v.Armado.Cumple) && Columnas.All(c => c.Diseno.Cumple) && Zapatas.All(z => z.Propuesta.Revision.Cumple)
        && Secciones.All(s => s.CubreATodos) && RenglonesDeZapatas.All(z => z.CubreATodos);
}

/// <summary>El diseño completo desde el modelo de fuerzas.</summary>
public static class DisenoDesdeElAnalisis
{
    /// <summary>Diseña vigas, columnas y zapatas y las convierte a renglones de CadLink.</summary>
    public static ResultadoDeIntegracion Disenar(ModeloDeFuerzas m, SeleccionDeCombinaciones s, OpcionesDeIntegracion? opciones = null)
    {
        var o = opciones ?? new OpcionesDeIntegracion();
        var r = new ResultadoDeIntegracion { Seleccion = CombinacionesDelModelo.Revisar(m, s) };
        r.Avisos.AddRange(r.Seleccion.Avisos);

        if (!r.Seleccion.HayConQueDisenar)
        {
            r.Avisos.Add("No hay ninguna combinación de diseño con resultados: no se diseña nada.");
            return r;
        }

        if (o.DisenarVigas)
        {
            DisenarLasVigas(m, s, o, r);
        }

        if (o.DisenarColumnas)
        {
            DisenarLasColumnas(m, s, o, r);
        }

        if (o.DisenarZapatas)
        {
            DisenarLasZapatas(m, s, o, r);
        }

        r.Secciones.AddRange(RenglonesDeCadLink.DeVigas(r.Vigas));
        var columnas = RenglonesDeCadLink.DeColumnas(r.Columnas);
        r.Secciones.AddRange(columnas);

        if (o.Terreno is not null)
        {
            var ids = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (var renglon in columnas)
            {
                foreach (var e in renglon.Elementos)
                {
                    ids[e] = renglon.Id;
                }
            }

            r.RenglonesDeZapatas.AddRange(RenglonesDeCadLink.DeZapatas(r.Zapatas, o.Terreno, o.CriteriosDeZapatas, ids));
        }

        return r;
    }

    /// <summary>El concreto de una sección: el de su material, si se dio, o el de su clase de elemento.</summary>
    public static MaterialConcreto ConcretoDe(SeccionDeBarra seccion, MaterialConcreto porOmision, OpcionesDeIntegracion o) =>
        o.ConcretoPorMaterial is not null && o.ConcretoPorMaterial.TryGetValue(seccion.Material, out var c) ? c : porOmision;

    private static void DisenarLasVigas(ModeloDeFuerzas m, SeleccionDeCombinaciones s, OpcionesDeIntegracion o, ResultadoDeIntegracion r)
    {
        var vigas = EnsambleDeVigas.Ensamblar(m, s, o.Ensamble);
        r.SinDisenar.AddRange(vigas.SinDisenar);
        r.Avisos.AddRange(vigas.Avisos);
        var ductil = o.Ductilidad != Ductilidad.Baja;

        foreach (var v in vigas.Vigas)
        {
            var concreto = ConcretoDe(v.Tramos[0].BarraCentral.Seccion, o.ConcretoDeVigas, o);
            var datos = v.ParaElMotor(concreto, o.Acero, o.Ductilidad, o.RecubrimientoDeVigas, o.TamanoAgregado, o.RecubrimientoDeColumnas);

            foreach (var t in v.Tramos)
            {
                if (ductil && t.CortanteGravitacionalIzquierdo <= 0 && t.CortanteGravitacionalDerecho <= 0)
                {
                    v.Avisos.Add($"{t.Nombre}: no hay combinación gravitacional elegida ni combinaciones con sismo, así que Vg = 0 y el cortante por capacidad "
                                 + "(NTC-Concreto 2023, 8.3.5.1) queda sin su parte gravitacional. Elija la combinación gravitacional que acompaña al sismo.");
                }

                var ag = t.BarraCentral.Seccion.T2 * t.BarraCentral.Seccion.T3;

                if (t.CargaAxialMaxima > concreto.Fc * ag / 10)
                {
                    v.Avisos.Add($"{t.Nombre}: Pu = {t.CargaAxialMaxima:0} kg pasa de f'c·Ag/10 = {concreto.Fc * ag / 10:0} kg en alguna combinación de diseño: "
                                 + "ya no es un miembro a flexión y se diseña como columna (NTC-Concreto 2023, 6.3.1.1).");
                }
            }

            try
            {
                r.Vigas.Add(new VigaDisenada { Viga = v, Datos = datos, Armado = DetalladorDeVigas.Detallar(datos) });
            }
            catch (ArgumentException e)
            {
                r.Avisos.Add($"{v.Nombre}: no se pudo detallar ({e.Message}).");
            }
        }
    }

    private static void DisenarLasColumnas(ModeloDeFuerzas m, SeleccionDeCombinaciones s, OpcionesDeIntegracion o, ResultadoDeIntegracion r)
    {
        var restringidas = o.Esbeltez is null || o.Esbeltez.Restringida;
        var columnas = EnsambleDeColumnas.Ensamblar(m, s, o.Ensamble, restringidas);
        r.Avisos.AddRange(columnas.Avisos);

        foreach (var c in columnas.Todas)
        {
            if (c.Combinaciones.Count == 0)
            {
                r.Avisos.Add($"{c.Nombre}: sin combinaciones de diseño con resultados; no se diseña.");
                continue;
            }

            var concreto = ConcretoDe(c.Barra.Seccion, o.ConcretoDeColumnas, o);
            var datos = c.ParaElMotor(concreto, o.Acero, o.Ductilidad, o.Grupo, o.RecubrimientoDeColumnas, o.TamanoAgregado, o.Esbeltez, o.SistemaDual,
                o.MeridianosDeColumnas);
            r.Columnas.Add(new ColumnaDisenada { Columna = c, Datos = datos, Diseno = DisenoDeColumnas.Disenar(datos, o.OpcionesDeColumnas) });
        }
    }

    private static void DisenarLasZapatas(ModeloDeFuerzas m, SeleccionDeCombinaciones s, OpcionesDeIntegracion o, ResultadoDeIntegracion r)
    {
        if (o.Terreno is null)
        {
            r.Avisos.Add("No se dio el terreno (el dato del estudio de mecánica de suelos): las zapatas no se proponen.");
            return;
        }

        var zapatas = EnsambleDeZapatas.Ensamblar(m, s, o.Ensamble);
        r.Avisos.AddRange(zapatas.Avisos);

        foreach (var z in zapatas.Zapatas)
        {
            if (z.Ultimas.Count == 0)
            {
                r.Avisos.Add($"La zapata de {z.Nombre}: sin reacciones de las combinaciones de diseño; no se propone.");
                continue;
            }

            // Las espigas: las varillas de la columna que baja, si ya se diseñó.
            var columna = r.Columnas.FirstOrDefault(c => ReferenceEquals(c.Columna.Barra, z.Columna));
            var espigas = columna is null ? null : new EspigasDeColumna(columna.Diseno.Armado.NumeroDeBarras, columna.Diseno.Armado.MasGruesa);
            var (lx, ly) = o.Linderos is not null && o.Linderos.TryGetValue(z.Nombre, out var l) ? l : (0, 0);
            // La zapata no está en el modelo: su concreto es el de las zapatas, no el material de la columna.
            var datos = z.ParaElMotor(o.ConcretoDeZapatas, o.Acero, o.Desplante, z.Nombre, o.AlturaDeLasFuerzas, lx, ly, espigas);
            r.Zapatas.Add(new ZapataDisenada
            {
                Zapata = z,
                Datos = datos,
                Propuesta = DisenoDeZapataAislada.Proponer(datos, z.Ultimas, o.Terreno, o.CriteriosDeZapatas, z.Servicio.Count > 0 ? z.Servicio : null)
            });
        }
    }
}
