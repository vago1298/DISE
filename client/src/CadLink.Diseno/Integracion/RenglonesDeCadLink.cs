using System.Globalization;
using CadLink.Diseno.Cimentacion;
using CadLink.Diseno.Concreto.Columnas;
using CadLink.Diseno.Concreto.Vigas;

namespace CadLink.Diseno.Integracion;

// ============================================================================
//  DE LO QUE PROPONE EL MOTOR A LOS RENGLONES DE LAS TABLAS DE CADLINK
//
//  Las tablas de CadLink son por TIPO de sección, no por elemento: varios elementos con la misma
//  sección del modelo comparten un renglón (T-1, C-2, Z-3). Aquí se arman renglones neutros con los
//  mismos nombres de campo y los mismos textos que la App (SeccionConcretoRow, BastonSeccion y
//  ZapataAisladaRow): «TRABE», «COLUMNA», «COLUMNA CIRCULAR», «Superior», «Ambos extremos», «#4»,
//  separaciones «10-20-10», «CENTRAL», «SI»/«NO». La App los copia a sus filas sin traducir nada.
//
//  Las vigas van como TRABE y no como VIGA: VIGA no está en la lista de elementos de la tabla y no
//  lleva alzado (MainWindow.TipoDe solo reconoce TRABE o un ID que empiece por «T-»).
//
//  CUANDO LOS ELEMENTOS DE UN TIPO PIDEN ARMADOS DISTINTOS se propone el del elemento que
//  GOBIERNA y se dice cuál es:
//    - en las trabes, el tramo cuyo armado CUBRE a más tramos del tipo, y entre esos el de más
//      acero longitudinal (corridas, piel y bastones por su longitud). «Cubrir» es no traer menos
//      que lo que pidió el otro tramo, campo por campo: área de las corridas y de la piel; bastón de
//      igual o más área y longitud en cada extremo y al centro; Av/s y separación en cada zona. Un
//      tramo que solo queda cubierto volteado (lo que pide a la izquierda lo trae el renglón a la
//      derecha) se dice, porque en el plano hay que indicar el sentido;
//    - en las columnas, la de mayor área de acero longitudinal;
//    - en las zapatas, la de mayor área, luego la más gruesa.
//  LOS ESTRIBOS DEL RENGLÓN ENVUELVEN A TODO EL TIPO: el estribo más grueso, las separaciones más
//  chicas de cada zona y, en columnas, la zona confinada más larga (depende de la altura libre de
//  cada una). Envolver el refuerzo transversal es del lado seguro y no cambia la resistencia a
//  flexión (ni los Mpr del cortante por capacidad); envolver el longitudinal sí la cambiaría, y por
//  eso el longitudinal es el de un solo elemento.
//  Y no se da por hecho que el que gobierna alcance para todos: cada elemento del tipo se REVISA con
//  el renglón. En columnas y zapatas con la revisión completa del motor (RevisionDeColumnas,
//  RevisionDeZapataAislada); en trabes, con la comparación campo por campo. Lo que no queda cubierto
//  se avisa y el renglón queda marcado: hay que separar ese elemento en otro tipo.
//
//  LOS BASTONES VAN COMO LOS PROPONE EL DETALLADOR, pero CadLink dibuja en una trabe un solo bastón
//  superior, en ambos extremos, y un solo bastón inferior, al centro: al dibujar se queda con el
//  primero de cada lecho, le pone esa ubicación y descarta los demás (BastonesCad de la App, con
//  CadLink.Cad.Bastones.Normalizar). La validación de la App avisa cuando un lecho trae dos
//  (MainWindow.RevisarBastones), pero no cuando uno cambia de lugar: un bastón en un solo extremo,
//  uno inferior en los apoyos o uno superior de paño a paño se dibujarían en otro sitio sin aviso.
//  No se juntan aquí en uno más grande: con otra varilla en otro apoyo cambiaría el anclaje que el
//  detallador ya revisó. Se avisa qué se perdería o se movería y el renglón lo dice en
//  BastonesCabenEnCadLink, para que la App no lo pase como si nada.
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>Un bastón del cuadro de bastones de CadLink (BastonSeccion), con sus textos.</summary>
/// <param name="Posicion">«Superior» o «Inferior».</param>
/// <param name="Ubicacion">«Ambos extremos», «Extremo izquierdo», «Extremo derecho» o «Centro».</param>
/// <param name="Cantidad">Varillas.</param>
/// <param name="Diametro">«#5».</param>
/// <param name="DistanciaM">La longitud real, m (del paño hacia dentro en un extremo; la total al centro).</param>
public sealed record RenglonDeBaston(string Posicion, string Ubicacion, int Cantidad, string Diametro, double DistanciaM);

/// <summary>Un renglón de la tabla de secciones de concreto (SeccionConcretoRow), con los mismos nombres de campo.</summary>
public sealed class RenglonDeSeccionConcreto
{
    /// <summary>«TRABE», «COLUMNA» o «COLUMNA CIRCULAR».</summary>
    public string Elemento { get; init; } = RenglonesDeCadLink.ElementoTrabe;

    /// <summary>«T-1», «C-2».</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Columna C: base, cm (el diámetro en la circular).</summary>
    public double BaseCm { get; init; }

    /// <summary>Columna D: altura, cm.</summary>
    public double AlturaCm { get; init; }

    /// <summary>Esquinas del lecho superior.</summary>
    public int NEsqSup { get; init; }

    /// <summary>Su varilla.</summary>
    public string DiamEsqSup { get; init; } = string.Empty;

    /// <summary>Intermedias del lecho superior.</summary>
    public int NIntSup { get; init; }

    /// <summary>Su varilla (vacía si no hay: la tabla hereda la de esquina).</summary>
    public string DiamIntSup { get; init; } = string.Empty;

    /// <summary>Esquinas del lecho inferior.</summary>
    public int NEsqInf { get; init; }

    /// <summary>Su varilla.</summary>
    public string DiamEsqInf { get; init; } = string.Empty;

    /// <summary>Intermedias del lecho inferior.</summary>
    public int NIntInf { get; init; }

    /// <summary>Su varilla.</summary>
    public string DiamIntInf { get; init; } = string.Empty;

    /// <summary>Intermedias laterales por cara (la piel en trabes).</summary>
    public int NInter { get; init; }

    /// <summary>Su varilla.</summary>
    public string DiamInter { get; init; } = string.Empty;

    /// <summary>Circular: varillas totales.</summary>
    public int NVarTotal { get; init; }

    /// <summary>Circular: su varilla.</summary>
    public string DiamVarTotal { get; init; } = string.Empty;

    /// <summary>Circular: «SI» si el zuncho sube en hélice.</summary>
    public string ZunchoHelicoidal { get; init; } = string.Empty;

    /// <summary>Columna O: recubrimiento, cm.</summary>
    public double RecubrimientoCm { get; init; }

    /// <summary>Columna P: la varilla del estribo.</summary>
    public string Estribo { get; init; } = string.Empty;

    /// <summary>Columna Q: separaciones «10-20-10», cm.</summary>
    public string SeparacionCm { get; init; } = string.Empty;

    /// <summary>Columna R: «SI» para el estribo diamante (no se propone aquí).</summary>
    public string EstriboDiamante { get; init; } = string.Empty;

    /// <summary>Columna U: f'c, «250».</summary>
    public string Fc { get; init; } = string.Empty;

    /// <summary>Los bastones (solo trabes), para el cuadro de bastones de la fila.</summary>
    public IReadOnlyList<RenglonDeBaston> Bastones { get; init; } = Array.Empty<RenglonDeBaston>();

    /// <summary>Columnas: grapas paralelas a x (la App las agrega como GrapaSeccion).</summary>
    public int GrapasParalelasAX { get; init; }

    /// <summary>Columnas: grapas paralelas a y.</summary>
    public int GrapasParalelasAY { get; init; }

    /// <summary>Columnas: la longitud de cada zona confinada, cm.</summary>
    public double LongitudConfinadaCm { get; init; }

    /// <summary>El nombre de la sección en el modelo: el tipo que agrupa los elementos.</summary>
    public string SeccionDelModelo { get; init; } = string.Empty;

    /// <summary>El elemento cuyo armado se propone.</summary>
    public string Gobierna { get; init; } = string.Empty;

    /// <summary>Todos los elementos del tipo.</summary>
    public IReadOnlyList<string> Elementos { get; init; } = Array.Empty<string>();

    /// <summary>El armado propuesto cubre a todos los elementos del tipo (ver Avisos).</summary>
    public bool CubreATodos { get; init; } = true;

    /// <summary>
    /// Los bastones caben tal cual en la tabla y en el dibujo de CadLink: a lo más uno superior, en
    /// ambos extremos, y uno inferior, al centro. Si es false, los Avisos dicen cuáles se perderían o
    /// cambiarían de lugar al dibujar.
    /// </summary>
    public bool BastonesCabenEnCadLink { get; init; } = true;

    /// <summary>Lo que hay que avisar del renglón.</summary>
    public List<string> Avisos { get; } = new();
}

/// <summary>Un renglón de la tabla de zapatas aisladas (ZapataAisladaRow), con los mismos nombres de campo.</summary>
public sealed class RenglonDeZapataAislada
{
    /// <summary>«CENTRAL» o «LINDERO».</summary>
    public string Tipo { get; init; } = "CENTRAL";

    /// <summary>«Z-1».</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Ancho (lado en x), m.</summary>
    public double AnchoM { get; init; }

    /// <summary>Largo (lado en y), m.</summary>
    public double LargoM { get; init; }

    /// <summary>Desplante, m.</summary>
    public double ProfundidadM { get; init; }

    /// <summary>Espesor, m.</summary>
    public double EspesorM { get; init; }

    /// <summary>«SI» o «NO».</summary>
    public string DobleParrilla { get; init; } = "NO";

    /// <summary>Parrilla inferior, varilla que corre a lo largo.</summary>
    public string VarInf { get; init; } = string.Empty;

    /// <summary>Su separación, cm.</summary>
    public string SepInf { get; init; } = string.Empty;

    /// <summary>Parrilla inferior, varilla transversal.</summary>
    public string VarInfTrans { get; init; } = string.Empty;

    /// <summary>Su separación, cm.</summary>
    public string SepInfTrans { get; init; } = string.Empty;

    /// <summary>Parrilla superior, varilla que corre.</summary>
    public string VarSup { get; init; } = string.Empty;

    /// <summary>Su separación.</summary>
    public string SepSup { get; init; } = string.Empty;

    /// <summary>Parrilla superior, varilla transversal.</summary>
    public string VarSupTrans { get; init; } = string.Empty;

    /// <summary>Su separación.</summary>
    public string SepSupTrans { get; init; } = string.Empty;

    /// <summary>«COLUMNA DE CONCRETO».</summary>
    public string TipoColumna { get; init; } = RenglonesDeCadLink.TipoColumnaDeConcreto;

    /// <summary>El ID del renglón de la columna que baja («C-2»), si se conoce.</summary>
    public string IdColumna { get; init; } = string.Empty;

    /// <summary>Ancho de la columna, cm (la tabla guarda uno solo).</summary>
    public double AnchoColumnaCm { get; init; }

    /// <summary>f'c, «250».</summary>
    public string Fc { get; init; } = string.Empty;

    /// <summary>La sección de la columna del modelo: el tipo que agrupa las zapatas.</summary>
    public string SeccionDelModelo { get; init; } = string.Empty;

    /// <summary>La zapata cuya propuesta se usa.</summary>
    public string Gobierna { get; init; } = string.Empty;

    /// <summary>Todas las zapatas del tipo (por la columna que baja).</summary>
    public IReadOnlyList<string> Elementos { get; init; } = Array.Empty<string>();

    /// <summary>La zapata propuesta cumple con las cargas de todas las del tipo.</summary>
    public bool CubreATodos { get; init; } = true;

    /// <summary>Lo que hay que avisar.</summary>
    public List<string> Avisos { get; } = new();
}

/// <summary>La conversión de los resultados del motor a los renglones de CadLink, agrupados por tipo.</summary>
public static class RenglonesDeCadLink
{
    /// <summary>El elemento de las vigas en la tabla de CadLink.</summary>
    public const string ElementoTrabe = "TRABE";

    /// <summary>El de las columnas rectangulares.</summary>
    public const string ElementoColumna = "COLUMNA";

    /// <summary>El de las circulares.</summary>
    public const string ElementoColumnaCircular = "COLUMNA CIRCULAR";

    /// <summary>ZapataAisladaRow.TipoColumnaConcreto.</summary>
    public const string TipoColumnaDeConcreto = "COLUMNA DE CONCRETO";

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    // ------------------------------------------------------------------------------------
    //  Un elemento
    // ------------------------------------------------------------------------------------

    /// <summary>El renglón de un tramo detallado (sin agrupar).</summary>
    /// <param name="t">El tramo detallado por DetalladorDeVigas.</param>
    /// <param name="b">Ancho de la sección, cm.</param>
    /// <param name="h">Peralte, cm.</param>
    /// <param name="recubrimiento">Recubrimiento libre al estribo, cm.</param>
    /// <param name="concreto">El concreto.</param>
    /// <param name="id">El ID del renglón.</param>
    public static RenglonDeSeccionConcreto DeTramo(TramoDetallado t, double b, double h, double recubrimiento, MaterialConcreto concreto, string id = "")
    {
        var cambios = BastonesQueCadLinkCambia(t.BastonesDeLaPieza);
        var r = new RenglonDeSeccionConcreto
        {
            Elemento = ElementoTrabe,
            Id = id,
            BaseCm = b,
            AlturaCm = h,
            NEsqSup = t.Superior.NEsquina,
            DiamEsqSup = t.Superior.DiametroEsquina.Nombre,
            NIntSup = t.Superior.NIntermedias,
            DiamIntSup = t.Superior.NIntermedias > 0 ? t.Superior.DiametroIntermedias.Nombre : string.Empty,
            NEsqInf = t.Inferior.NEsquina,
            DiamEsqInf = t.Inferior.DiametroEsquina.Nombre,
            NIntInf = t.Inferior.NIntermedias,
            DiamIntInf = t.Inferior.NIntermedias > 0 ? t.Inferior.DiametroIntermedias.Nombre : string.Empty,
            NInter = t.PielPorCara,
            DiamInter = t.PielPorCara > 0 && t.Piel is not null ? t.Piel.Nombre : string.Empty,
            RecubrimientoCm = recubrimiento,
            Estribo = t.Cortante.Estribo.Nombre,
            SeparacionCm = t.Cortante.FormatoCadLink,
            Fc = concreto.Fc.ToString("0.##", Inv),
            Bastones = t.BastonesDeLaPieza.Select(x => new RenglonDeBaston(x.TextoLecho, x.TextoUbicacion, x.Cantidad, x.Diametro.Nombre, x.LongitudM)).ToList(),
            BastonesCabenEnCadLink = cambios.Count == 0
        };

        if (cambios.Count > 0)
        {
            r.Avisos.Add("CadLink dibuja en una trabe un solo bastón superior, en ambos extremos, y un solo bastón inferior, al centro: "
                         + string.Join("; ", cambios) + ". Dibuje esos bastones a mano en el alzado.");
        }

        if (t.Cortante.Ramas > 2)
        {
            r.Avisos.Add($"El estribo lleva {t.Cortante.Ramas} ramas ({t.Cortante.RazonDeLasRamas}): agregue las grapas en la sección; la tabla no guarda el número de ramas.");
        }

        return r;
    }

    /// <summary>El renglón de una columna diseñada (sin agrupar); null en T y L, que la tabla no tiene.</summary>
    public static RenglonDeSeccionConcreto? DeColumna(DisenoDeColumna d, string id = "")
    {
        var f = d.Fila;

        if (f is null)
        {
            return null;
        }

        return new RenglonDeSeccionConcreto
        {
            Elemento = f.Elemento,
            Id = id,
            BaseCm = f.BaseCm,
            AlturaCm = f.AlturaCm,
            NEsqSup = f.NEsqSup,
            DiamEsqSup = f.DiamEsqSup,
            NIntSup = f.NIntSup,
            DiamIntSup = f.NIntSup > 0 ? f.DiamIntSup : string.Empty,
            NEsqInf = f.NEsqInf,
            DiamEsqInf = f.DiamEsqInf,
            NIntInf = f.NIntInf,
            DiamIntInf = f.NIntInf > 0 ? f.DiamIntInf : string.Empty,
            NInter = f.NInter,
            DiamInter = f.NInter > 0 ? f.DiamInter : string.Empty,
            NVarTotal = f.NVarTotal,
            DiamVarTotal = f.DiamVarTotal,
            ZunchoHelicoidal = f.ZunchoHelicoidal,
            RecubrimientoCm = f.RecubrimientoCm,
            Estribo = f.Estribo,
            SeparacionCm = f.SeparacionCm,
            Fc = f.Fc,
            GrapasParalelasAX = f.GrapasParalelasAX,
            GrapasParalelasAY = f.GrapasParalelasAY,
            LongitudConfinadaCm = f.LongitudConfinadaCm
        };
    }

    /// <summary>El renglón de una zapata propuesta (sin agrupar).</summary>
    public static RenglonDeZapataAislada DeZapata(ZapataAisladaPropuesta p, string id = "", string idColumna = "")
    {
        var f = p.Fila;
        var r = new RenglonDeZapataAislada
        {
            Tipo = f.Tipo,
            Id = string.IsNullOrWhiteSpace(id) ? f.Id : id,
            AnchoM = f.AnchoM,
            LargoM = f.LargoM,
            ProfundidadM = f.ProfundidadM,
            EspesorM = f.EspesorM,
            DobleParrilla = f.DobleParrilla,
            VarInf = f.VarInf,
            SepInf = f.SepInf,
            VarInfTrans = f.VarInfTrans,
            SepInfTrans = f.SepInfTrans,
            VarSup = f.VarSup,
            SepSup = f.SepSup,
            VarSupTrans = f.VarSupTrans,
            SepSupTrans = f.SepSupTrans,
            IdColumna = idColumna,
            AnchoColumnaCm = p.Zapata.Columna.Lado1,
            Fc = f.Fc
        };

        var col = p.Zapata.Columna;

        if (!col.Circular && Math.Abs(col.LadoEfectivo2 - col.Lado1) > 1e-6)
        {
            r.Avisos.Add($"La columna es de {col.Lado1.ToString("0.#", Inv)} × {col.LadoEfectivo2.ToString("0.#", Inv)} cm y la tabla de zapatas guarda un solo ancho de columna "
                         + $"({col.Lado1.ToString("0.#", Inv)} cm): el dado y el dibujo deben ajustarse a mano.");
        }

        return r;
    }

    // ------------------------------------------------------------------------------------
    //  Por tipo
    // ------------------------------------------------------------------------------------

    /// <summary>Los renglones de las trabes: un tipo por sección del modelo (y f'c), con el tramo que gobierna.</summary>
    public static IReadOnlyList<RenglonDeSeccionConcreto> DeVigas(IEnumerable<VigaDisenada> vigas, int primerNumero = 1)
    {
        var piezas = new List<(string Elemento, string Seccion, TramoDetallado Detalle, VigaDisenada Viga, int K)>();

        foreach (var v in vigas)
        {
            for (var k = 0; k < v.Armado.Tramos.Count && k < v.Viga.Tramos.Count; k++)
            {
                piezas.Add((v.Viga.Tramos[k].Nombre, v.Viga.Tramos[k].BarraCentral.Seccion.Nombre, v.Armado.Tramos[k], v, k));
            }
        }

        var salida = new List<RenglonDeSeccionConcreto>();
        var numero = primerNumero;

        foreach (var grupo in piezas.GroupBy(p => (p.Seccion, p.Viga.Datos.Concreto.Fc)).OrderBy(g => g.Key.Seccion, StringComparer.Ordinal).ThenBy(g => g.Key.Fc))
        {
            var lista = grupo.ToList();
            var estribos = EstribosDelTipo(lista.Select(p => p.Detalle.Cortante).ToList());

            // El que gobierna: el que cubre a más tramos del tipo (con los estribos del tipo); luego el de más acero.
            int Cubiertos(TramoDetallado candidato) => lista.Count(q => Faltas(candidato, q.Detalle, false).Count == 0 || Faltas(candidato, q.Detalle, true).Count == 0);
            var gob = lista.Select(p => (Pieza: p, Renglon: ConEstribos(p.Detalle, estribos)))
                .OrderByDescending(c => Cubiertos(c.Renglon)).ThenByDescending(c => Peso(c.Pieza.Detalle)).ThenBy(c => Densidad(c.Pieza.Detalle)).First();
            var sec = gob.Pieza.Viga.Datos.Tramos[gob.Pieza.K].Seccion;
            var avisos = new List<string>();
            var cubre = true;

            foreach (var p in lista.Where(p => !ReferenceEquals(p.Detalle, gob.Pieza.Detalle)))
            {
                var faltas = Faltas(gob.Renglon, p.Detalle, false);

                if (faltas.Count == 0)
                {
                    continue;
                }

                if (Faltas(gob.Renglon, p.Detalle, true).Count == 0)
                {
                    avisos.Add($"{p.Elemento} queda cubierto con el armado del tipo colocado VOLTEADO (lo que pide a la izquierda lo trae el renglón a la derecha): indíquelo en el plano.");
                    continue;
                }

                cubre = false;
                avisos.Add($"{p.Elemento} pide más de lo que trae el renglón: {string.Join("; ", faltas)}. Conviene separarlo en otro tipo.");
            }

            if (gob.Renglon.Cortante.FormatoCadLink != gob.Pieza.Detalle.Cortante.FormatoCadLink
                || gob.Renglon.Cortante.Estribo != gob.Pieza.Detalle.Cortante.Estribo)
            {
                avisos.Add($"Los estribos del renglón ({gob.Renglon.Cortante.Estribo.Nombre} @ {gob.Renglon.Cortante.FormatoCadLink}) envuelven a los de todos los tramos del tipo; "
                           + $"el que gobierna pedía {gob.Pieza.Detalle.Cortante.Estribo.Nombre} @ {gob.Pieza.Detalle.Cortante.FormatoCadLink}.");
            }

            foreach (var p in lista.Where(p => !p.Detalle.Cumple))
            {
                avisos.Add($"{p.Elemento} no cumple con su propio armado: {string.Join("; ", p.Detalle.Fallas.Take(3).Select(f => f.Concepto))}.");
            }

            var cortos = lista.Where(p => !p.Detalle.Cortante.CubreAlzadoCadLink && p.Detalle.Cortante.LongitudConfinada > 0).Select(p => p.Elemento).ToList();

            if (cortos.Count > 0)
            {
                avisos.Add($"En {string.Join(", ", cortos)} la zona confinada (2h) es más larga que Ln/4, que es como reparte el alzado de CadLink "
                           + "(L/4 – L/2 – L/4): dibuje la zona confinada con su longitud real.");
            }

            var r = DeTramo(gob.Renglon, sec.Bw, sec.H, gob.Pieza.Viga.Datos.Recubrimiento, gob.Pieza.Viga.Datos.Concreto, $"T-{numero++}");
            var renglon = Con(r, grupo.Key.Seccion, gob.Pieza.Elemento, lista.Select(p => p.Elemento).ToList(), cubre);
            renglon.Avisos.AddRange(r.Avisos);
            renglon.Avisos.AddRange(avisos);
            salida.Add(renglon);
        }

        return salida;
    }

    /// <summary>Los renglones de las columnas: un tipo por sección del modelo (y f'c), con la que gobierna, revisando a las demás con su armado.</summary>
    public static IReadOnlyList<RenglonDeSeccionConcreto> DeColumnas(IEnumerable<ColumnaDisenada> columnas, int primerNumero = 1)
    {
        var salida = new List<RenglonDeSeccionConcreto>();
        var numero = primerNumero;

        foreach (var grupo in columnas.Where(c => c.Diseno.Fila is not null)
                     .GroupBy(c => (c.Columna.Barra.Seccion.Nombre, c.Datos.Armado.Seccion.Concreto.Fc))
                     .OrderBy(g => g.Key.Nombre, StringComparer.Ordinal).ThenBy(g => g.Key.Fc))
        {
            var lista = grupo.ToList();
            var gob = lista.OrderByDescending(c => Math.Round(c.Diseno.Armado.Seccion.Ast, 6))
                .ThenBy(c => c.Diseno.Transversal.SeparacionConfinada).ThenBy(c => c.Diseno.Transversal.SeparacionCentral).First();
            var transversal = TransversalDelTipo(gob.Diseno.Transversal, lista.Select(c => c.Diseno.Transversal).ToList());
            var avisos = new List<string>();
            var cubre = true;

            foreach (var c in lista)
            {
                var rev = RevisionDeColumnas.Revisar(c.Datos with { Armado = gob.Diseno.Armado }, transversal);

                if (!rev.Cumple)
                {
                    cubre = false;
                    avisos.Add($"{c.Columna.Nombre} no cumple con el armado del tipo: {string.Join("; ", rev.Fallas.Take(3).Select(f => f.Concepto))}. Conviene separarla en otro tipo.");
                }
            }

            if (transversal.Separaciones != gob.Diseno.Transversal.Separaciones || Math.Abs(transversal.LongitudConfinada - gob.Diseno.Transversal.LongitudConfinada) > 1e-9
                || transversal.Estribo != gob.Diseno.Transversal.Estribo)
            {
                avisos.Add($"Los estribos del renglón ({transversal.Estribo.Nombre} @ {transversal.Separaciones}, zona confinada de {transversal.LongitudConfinada:0} cm) envuelven a los "
                           + $"de todas las columnas del tipo; la que gobierna pedía {gob.Diseno.Transversal.Estribo.Nombre} @ {gob.Diseno.Transversal.Separaciones} en {gob.Diseno.Transversal.LongitudConfinada:0} cm.");
            }

            foreach (var c in lista.Where(c => !c.Diseno.Cumple))
            {
                avisos.Add($"{c.Columna.Nombre} no cumple con su propio diseño: {string.Join("; ", c.Diseno.Revision.Fallas.Take(3).Select(f => f.Concepto))}.");
            }

            var hMinima = lista.Min(c => c.Columna.AlturaLibre);

            if (transversal.LongitudConfinada > (hMinima / 4) + 1e-9)
            {
                avisos.Add($"La zona confinada del tipo mide {transversal.LongitudConfinada:0} cm y el alzado de CadLink reparte L/4 – L/2 – L/4 "
                           + $"(H/4 = {hMinima / 4:0.#} cm en la más baja): la tabla no guarda lo; dibuje la zona confinada con su longitud real.");
            }

            var r = DeColumna(new DisenoDeColumna
            {
                Armado = gob.Diseno.Armado,
                Transversal = transversal,
                Revision = gob.Diseno.Revision,
                Fila = FilaDeSeccionCadLink.De(gob.Diseno.Armado, transversal)
            }, $"C-{numero++}")!;
            var renglon = Con(r, grupo.Key.Nombre, gob.Columna.Nombre, lista.Select(c => c.Columna.Nombre).ToList(), cubre);
            renglon.Avisos.AddRange(gob.Diseno.Avisos);
            renglon.Avisos.AddRange(avisos);
            salida.Add(renglon);
        }

        return salida;
    }

    /// <summary>
    /// Los renglones de las zapatas: un tipo por la sección de la columna que baja, central o de
    /// lindero (y f'c), con la mayor, revisada con las cargas de cada una de las demás.
    /// </summary>
    /// <param name="zapatas">Las zapatas propuestas.</param>
    /// <param name="terreno">El terreno con que se propusieron.</param>
    /// <param name="criterios">Los criterios con que se propusieron.</param>
    /// <param name="idDeColumna">El ID del renglón de cada columna (por su nombre «C3 (N1)»), para IdColumna.</param>
    /// <param name="primerNumero">El primer número de «Z-n».</param>
    public static IReadOnlyList<RenglonDeZapataAislada> DeZapatas(
        IEnumerable<ZapataDisenada> zapatas, TerrenoDeCimentacion terreno, CriteriosDeZapata? criterios = null,
        IReadOnlyDictionary<string, string>? idDeColumna = null, int primerNumero = 1)
    {
        var salida = new List<RenglonDeZapataAislada>();
        var numero = primerNumero;

        foreach (var grupo in zapatas.GroupBy(z => (z.Zapata.Columna.Seccion.Nombre, z.Propuesta.Zapata.Tipo, z.Datos.Concreto.Fc))
                     .OrderBy(g => g.Key.Nombre, StringComparer.Ordinal).ThenBy(g => g.Key.Tipo).ThenBy(g => g.Key.Fc))
        {
            var lista = grupo.ToList();
            var gob = lista.OrderByDescending(z => Math.Round(z.Propuesta.Zapata.Lx * z.Propuesta.Zapata.Ly, 3))
                .ThenByDescending(z => z.Propuesta.Zapata.Espesor).ThenByDescending(z => AceroDeZapata(z.Propuesta.Armado)).First();
            var avisos = new List<string>();
            var cubre = true;

            foreach (var z in lista.Where(z => !ReferenceEquals(z, gob)))
            {
                var geometria = gob.Propuesta.Zapata with { Nombre = z.Zapata.Nombre, Columna = z.Datos.Columna };
                var rev = RevisionDeZapataAislada.Revisar(geometria, gob.Propuesta.Armado, z.Zapata.Ultimas, terreno, criterios, z.Zapata.Servicio);

                if (!rev.Cumple)
                {
                    cubre = false;
                    avisos.Add($"La zapata de {z.Zapata.Nombre} no cumple con la del tipo: {string.Join("; ", rev.Fallas.Take(3).Select(f => f.Concepto))}. Conviene separarla en otro tipo.");
                }
            }

            foreach (var z in lista.Where(z => !z.Propuesta.Revision.Cumple))
            {
                avisos.Add($"La zapata de {z.Zapata.Nombre} no cumple con su propia propuesta: {string.Join("; ", z.Propuesta.Revision.Fallas.Take(3).Select(f => f.Concepto))}.");
            }

            var idColumna = idDeColumna is not null && idDeColumna.TryGetValue(gob.Zapata.Nombre, out var ic) ? ic : string.Empty;
            var r = DeZapata(gob.Propuesta, $"Z-{numero++}", idColumna);
            var renglon = new RenglonDeZapataAislada
            {
                Tipo = r.Tipo,
                Id = r.Id,
                AnchoM = r.AnchoM,
                LargoM = r.LargoM,
                ProfundidadM = r.ProfundidadM,
                EspesorM = r.EspesorM,
                DobleParrilla = r.DobleParrilla,
                VarInf = r.VarInf,
                SepInf = r.SepInf,
                VarInfTrans = r.VarInfTrans,
                SepInfTrans = r.SepInfTrans,
                VarSup = r.VarSup,
                SepSup = r.SepSup,
                VarSupTrans = r.VarSupTrans,
                SepSupTrans = r.SepSupTrans,
                TipoColumna = r.TipoColumna,
                IdColumna = r.IdColumna,
                AnchoColumnaCm = r.AnchoColumnaCm,
                Fc = r.Fc,
                SeccionDelModelo = grupo.Key.Nombre,
                Gobierna = gob.Zapata.Nombre,
                Elementos = lista.Select(z => z.Zapata.Nombre).ToList(),
                CubreATodos = cubre
            };
            renglon.Avisos.AddRange(r.Avisos);
            renglon.Avisos.AddRange(avisos);
            salida.Add(renglon);
        }

        return salida;
    }

    // ------------------------------------------------------------------------------------
    //  Qué gobierna y qué cubre
    // ------------------------------------------------------------------------------------

    /// <summary>El volumen de acero longitudinal de un tramo, cm³: corridas y piel por Ln, bastones por su longitud.</summary>
    public static double Peso(TramoDetallado t)
    {
        var corridos = (t.Superior.Area + t.Inferior.Area + (2 * t.PielPorCara * (t.Piel?.AreaCm2 ?? 0))) * t.ClaroLibre;
        var bastones = t.BastonesDeLaPieza.Sum(b => b.Cantidad * b.Diametro.AreaCm2 * b.LongitudM * 100 * (b.Ubicacion == UbicacionDeBaston.AmbosExtremos ? 2 : 1));
        return corridos + bastones;
    }

    /// <summary>Para desempatar: la menor separación de estribos del tramo (más juntos gobierna).</summary>
    private static double Densidad(TramoDetallado t) =>
        new[] { t.Cortante.SeparacionIzquierda, t.Cortante.SeparacionCentro, t.Cortante.SeparacionDerecha }.Where(s => s > 0).DefaultIfEmpty(0).Min();

    /// <summary>
    /// Lo que el tramo <paramref name="p"/> pide y el armado de <paramref name="g"/> no trae, campo por
    /// campo; vacía si lo cubre. Con <paramref name="volteado"/> se compara la izquierda de p con la
    /// derecha de g.
    /// </summary>
    public static IReadOnlyList<string> Faltas(TramoDetallado g, TramoDetallado p, bool volteado)
    {
        const double eps = 1e-6;
        var faltas = new List<string>();

        if (g.Superior.Area < p.Superior.Area - eps)
        {
            faltas.Add($"corridas superiores {p.Superior} (el renglón trae {g.Superior})");
        }

        if (g.Inferior.Area < p.Inferior.Area - eps)
        {
            faltas.Add($"corridas inferiores {p.Inferior} (el renglón trae {g.Inferior})");
        }

        var pielG = 2 * g.PielPorCara * (g.Piel?.AreaCm2 ?? 0);
        var pielP = 2 * p.PielPorCara * (p.Piel?.AreaCm2 ?? 0);

        if (pielG < pielP - eps)
        {
            faltas.Add($"piel {p.PielPorCara}{p.Piel?.Nombre} por cara");
        }

        foreach (var b in p.BastonesDeLaPieza)
        {
            foreach (var lugar in Lugares(b.Ubicacion, volteado))
            {
                var mejor = g.BastonesDeLaPieza.Where(x => x.Lecho == b.Lecho && Lugares(x.Ubicacion, false).Contains(lugar))
                    .OrderByDescending(x => x.Cantidad * x.Diametro.AreaCm2).ThenByDescending(x => x.LongitudM).FirstOrDefault();

                if (mejor is null || mejor.Cantidad * mejor.Diametro.AreaCm2 < (b.Cantidad * b.Diametro.AreaCm2) - eps || mejor.LongitudM < b.LongitudM - eps)
                {
                    faltas.Add($"bastón {b}");
                    break;
                }
            }
        }

        var zonasP = new[] { p.Cortante.SeparacionIzquierda, p.Cortante.SeparacionCentro, p.Cortante.SeparacionDerecha };

        if (volteado)
        {
            zonasP = new[] { zonasP[2], zonasP[1], zonasP[0] };
        }

        var zonasG = new[] { g.Cortante.SeparacionIzquierda, g.Cortante.SeparacionCentro, g.Cortante.SeparacionDerecha };
        var avG = g.Cortante.Ramas * g.Cortante.Estribo.AreaCm2;
        var avP = p.Cortante.Ramas * p.Cortante.Estribo.AreaCm2;

        for (var i = 0; i < 3; i++)
        {
            if (zonasP[i] <= 0 || zonasG[i] <= 0)
            {
                continue;
            }

            if (zonasG[i] > zonasP[i] + eps || (avG / zonasG[i]) < (avP / zonasP[i]) - eps)
            {
                faltas.Add($"estribos {p.Cortante.Estribo.Nombre} @ {p.Cortante.FormatoCadLink} cm con {p.Cortante.Ramas} ramas (el renglón trae {g.Cortante.Estribo.Nombre} @ {g.Cortante.FormatoCadLink})");
                break;
            }
        }

        return faltas;
    }

    /// <summary>Los estribos que envuelven a los de un tipo de trabe: el más grueso, las más ramas y la menor separación de los extremos y del centro.</summary>
    private static ResultadoDeCortante EstribosDelTipo(IReadOnlyList<ResultadoDeCortante> todos)
    {
        static double Positiva(double s) => s > 0 ? s : double.PositiveInfinity;
        var estribo = todos.Select(c => c.Estribo).MaxBy(v => v.Octavos)!;
        var ramas = todos.Max(c => c.Ramas);
        var extremos = todos.Min(c => Math.Min(Positiva(c.SeparacionIzquierda), Positiva(c.SeparacionDerecha)));
        var centro = todos.Min(c => Positiva(c.SeparacionCentro));
        string Cm(double s) => s.ToString("0.#", Inv);
        return new ResultadoDeCortante
        {
            Estribo = estribo,
            Ramas = ramas,
            RazonDeLasRamas = todos.First(c => c.Ramas == ramas).RazonDeLasRamas,
            SeparacionIzquierda = extremos,
            SeparacionCentro = centro,
            SeparacionDerecha = extremos,
            FormatoCadLink = $"{Cm(extremos)}-{Cm(centro)}-{Cm(extremos)}"
        };
    }

    /// <summary>El tramo con los estribos del tipo en lugar de los suyos.</summary>
    private static TramoDetallado ConEstribos(TramoDetallado t, ResultadoDeCortante estribos)
    {
        var r = new TramoDetallado
        {
            Indice = t.Indice,
            Nombre = t.Nombre,
            ClaroLibre = t.ClaroLibre,
            Superior = t.Superior,
            Inferior = t.Inferior,
            PielPorCara = t.PielPorCara,
            Piel = t.Piel,
            BastonesDeLaPieza = t.BastonesDeLaPieza,
            Cortes = t.Cortes,
            Cortante = estribos,
            RevisionDeFlexion = t.RevisionDeFlexion,
            PanoIzquierdo = t.PanoIzquierdo,
            Centro = t.Centro,
            PanoDerecho = t.PanoDerecho
        };
        r.Revisiones.AddRange(t.Revisiones);
        r.Avisos.AddRange(t.Avisos);
        return r;
    }

    /// <summary>
    /// El refuerzo transversal que envuelve al de un tipo de columna: el estribo más grueso, las
    /// separaciones más chicas y la zona confinada más larga, con las grapas de la que gobierna (las
    /// grapas dependen de sus barras).
    /// </summary>
    private static RefuerzoTransversal TransversalDelTipo(RefuerzoTransversal gob, IReadOnlyList<RefuerzoTransversal> todos)
    {
        static double Minima(IEnumerable<double> xs) => xs.Where(x => x > 0).DefaultIfEmpty(0).Min();
        return new RefuerzoTransversal
        {
            Estribo = todos.Select(t => t.Estribo).MaxBy(v => v.Octavos)!,
            Grapa = gob.Grapa,
            GrapasParalelasAX = gob.GrapasParalelasAX,
            GrapasParalelasAY = gob.GrapasParalelasAY,
            Zuncho = gob.Zuncho,
            SeparacionConfinada = Minima(todos.Select(t => t.SeparacionConfinada)),
            SeparacionCentral = Minima(todos.Select(t => t.SeparacionCentral)),
            LongitudConfinada = todos.Max(t => t.LongitudConfinada),
            SeparacionEnNudo = Minima(todos.Select(t => t.SeparacionEnNudoUsada)),
            SeparacionEnTraslape = Minima(todos.Select(t => t.SeparacionEnTraslape))
        };
    }

    /// <summary>
    /// Lo que CadLink haría con los bastones de una trabe al dibujarlos: se queda con el primero de
    /// cada lecho, al superior lo pone en ambos extremos y al inferior al centro, y descarta los demás
    /// (MainWindow.BastonesCad → CadLink.Cad.Bastones.Normalizar). Vacía si todos quedan como están.
    /// </summary>
    private static List<string> BastonesQueCadLinkCambia(IEnumerable<BastonPropuesto> bastones)
    {
        var cambios = new List<string>();
        var lechos = new HashSet<Lecho>();

        foreach (var b in bastones)
        {
            if (!lechos.Add(b.Lecho))
            {
                cambios.Add($"el bastón {b} se descartaría (ya hay otro {b.TextoLecho.ToLowerInvariant()})");
                continue;
            }

            var suya = b.Lecho == Lecho.Superior ? UbicacionDeBaston.AmbosExtremos : UbicacionDeBaston.Centro;

            if (b.Ubicacion != suya)
            {
                cambios.Add($"el bastón {b} se dibujaría {(suya == UbicacionDeBaston.AmbosExtremos ? "en ambos extremos" : "al centro")}");
            }
        }

        return cambios;
    }

    /// <summary>Dónde va un bastón: «I» (extremo izquierdo), «D» (derecho) o «C» (centro).</summary>
    private static IReadOnlyList<char> Lugares(UbicacionDeBaston u, bool volteado) => u switch
    {
        UbicacionDeBaston.AmbosExtremos => new[] { 'I', 'D' },
        UbicacionDeBaston.ExtremoIzquierdo => new[] { volteado ? 'D' : 'I' },
        UbicacionDeBaston.ExtremoDerecho => new[] { volteado ? 'I' : 'D' },
        _ => new[] { 'C' }
    };

    private static double AceroDeZapata(ArmadoDeZapata a)
    {
        static double PorMetro(ParrillaDeZapata? p) => p is null || p.Separacion <= 0 ? 0 : p.Varilla.AreaCm2 / p.Separacion;
        return PorMetro(a.InferiorX) + PorMetro(a.InferiorY) + PorMetro(a.SuperiorX) + PorMetro(a.SuperiorY);
    }

    /// <summary>El renglón con los datos del tipo.</summary>
    private static RenglonDeSeccionConcreto Con(RenglonDeSeccionConcreto r, string seccion, string gobierna, IReadOnlyList<string> elementos, bool cubre) => new()
    {
        Elemento = r.Elemento,
        Id = r.Id,
        BaseCm = r.BaseCm,
        AlturaCm = r.AlturaCm,
        NEsqSup = r.NEsqSup,
        DiamEsqSup = r.DiamEsqSup,
        NIntSup = r.NIntSup,
        DiamIntSup = r.DiamIntSup,
        NEsqInf = r.NEsqInf,
        DiamEsqInf = r.DiamEsqInf,
        NIntInf = r.NIntInf,
        DiamIntInf = r.DiamIntInf,
        NInter = r.NInter,
        DiamInter = r.DiamInter,
        NVarTotal = r.NVarTotal,
        DiamVarTotal = r.DiamVarTotal,
        ZunchoHelicoidal = r.ZunchoHelicoidal,
        RecubrimientoCm = r.RecubrimientoCm,
        Estribo = r.Estribo,
        SeparacionCm = r.SeparacionCm,
        EstriboDiamante = r.EstriboDiamante,
        Fc = r.Fc,
        Bastones = r.Bastones,
        GrapasParalelasAX = r.GrapasParalelasAX,
        GrapasParalelasAY = r.GrapasParalelasAY,
        LongitudConfinadaCm = r.LongitudConfinadaCm,
        SeccionDelModelo = seccion,
        Gobierna = gobierna,
        Elementos = elementos,
        CubreATodos = cubre,
        BastonesCabenEnCadLink = r.BastonesCabenEnCadLink
    };
}
