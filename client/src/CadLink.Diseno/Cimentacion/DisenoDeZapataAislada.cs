using CadLink.Diseno.Concreto;

namespace CadLink.Diseno.Cimentacion;

// ============================================================================
//  DIMENSIONAMIENTO Y ARMADO AUTOMÁTICOS DE UNA ZAPATA AISLADA
//
//  El procedimiento del programa original (optimizacion.py: dimensionar_rigido), con las
//  revisiones de la NTC:
//
//    1. h parte del mayor de: el espesor mínimo pedido, el que da d ≥ 15 cm (9.4.6.1) y el que
//       aloja el anclaje de las espigas (Ldh y Ldc más el recubrimiento y la parrilla, 9.2.5.7).
//    2. Con h fijo, los volados crecen en pasos de 5 cm (iguales en los lados libres; en una zapata
//       de lindero o de esquina la cara de la columna queda al ras del borde y solo crece hacia
//       adentro) hasta que el terreno cumple en todas las combinaciones: capacidad de carga con el
//       área efectiva, equilibrio, tercio medio en elementos aislados y presión de servicio si el
//       terreno se dio como admisible.
//    3. Se arma (parrillas, superior si el concreto simple no basta, espigas) y se revisa todo; si
//       falla algo del concreto que el espesor arregla, h crece 5 cm y se vuelve al paso 2.
//
//  El área de una zapata de lindero sin trabe de liga no se agranda más de 1.5 veces la que pide
//  la carga centrada (el mismo tope del original, «FACTOR_AREA_LINDERO»): si con eso no cumple,
//  la salida correcta es una trabe de liga o una zapata combinada, y se dice.
//
//  EL ARMADO. En cada dirección, la parrilla de menos acero que da el momento en la cara con el d
//  de su capa (la dirección de más momento por metro va abajo) y no menos de 0.0018·b·h, con
//  s ≤ 2h y 45 cm. En una zapata rectangular, las varillas paralelas al lado corto se reparten
//  uniformes y se elige la separación con la que las varillas que caen dentro de la franja central
//  de ancho a1, contadas una por una, dan la fracción 2a1/(a1 + a2) del total que pide 9.4.7.8 (el
//  original repartía 2β/(β + 1) veces el acero, que no alcanza cuando las varillas de las orillas
//  quedan fuera de la franja); o, si se pide, con una separación propia en la franja central. Si
//  6.7.6.1.2 pide más acero en blosa, se aumenta. Una falla de la franja central no sube el espesor:
//  se arregla con el armado.
//
//  LO QUE FIJA UNA HOJA. Una hoja que revisa muchas zapatas con un mismo dato (la capa de abajo, la
//  parrilla superior) o con la varilla de su renglón puede fijarlos (DatosDeZapataAislada.XEnLaCapaInferior,
//  VarillaEnX y VarillaEnY, ParrillaSuperiorFija): la propuesta se elige con eso, para que la hoja la
//  revise igual que el motor. Sin parrilla superior (o con una que no alcanza), un momento negativo que el
//  concreto simple no toma (12.5.2.1) se arregla subiendo h.
//
//  EL RESULTADO se entrega también como el renglón de la tabla de zapatas aisladas de CadLink
//  (ancho, largo, desplante, espesor, doble parrilla y las cuatro varillas con su separación).
//
//  Adaptado de motor/cimentacion/optimizacion.py y motor/cimentacion/armado.py de STRUCTURAL DESIGN
//  (© 2026 Luis Maldonado de la Torre, licencia MIT; ver AGRADECIMIENTOS.md). Las ecuaciones son
//  las de la NTC-Concreto 2023 y la NTC-Cimentaciones 2023.
// ============================================================================

/// <summary>Lo que se necesita para proponer una zapata aislada.</summary>
public sealed record DatosDeZapataAislada
{
    /// <summary>Como se llama.</summary>
    public string Nombre { get; init; } = "Z-1";

    /// <summary>La columna.</summary>
    public required ElementoSobreZapata Columna { get; init; }

    /// <summary>El dado, si lo hay.</summary>
    public ElementoSobreZapata? Dado { get; init; }

    /// <summary>Altura del dado, cm.</summary>
    public double AlturaDelDado { get; init; }

    /// <summary>
    /// Altura, sobre la cara superior de la zapata, del punto donde se dan las fuerzas, cm; si no se
    /// da, la del dado. El brazo de los cortantes es h más esta altura.
    /// </summary>
    public double? AlturaDeLasFuerzas { get; init; }

    /// <summary>Profundidad de desplante, cm.</summary>
    public required double Desplante { get; init; }

    /// <summary>El concreto.</summary>
    public required MaterialConcreto Concreto { get; init; }

    /// <summary>El acero.</summary>
    public MaterialAcero Acero { get; init; } = new();

    /// <summary>Recubrimiento libre, cm.</summary>
    public double Recubrimiento { get; init; } = 7.5;

    /// <summary>−1: la columna al ras del borde −x (lindero); +1: del borde +x; 0: volado en los dos lados.</summary>
    public int LinderoX { get; init; }

    /// <summary>−1, 0 o +1, como <see cref="LinderoX"/>, en y.</summary>
    public int LinderoY { get; init; }

    /// <summary>Las varillas que bajan de la columna; si no se dan, se proponen las mínimas de 6.10.3.4.1.</summary>
    public EspigasDeColumna? Espigas { get; init; }

    /// <summary>Espesor mínimo que se acepta, cm.</summary>
    public double EspesorMinimo { get; init; } = 25;

    /// <summary>Espesor máximo que se intenta, cm.</summary>
    public double EspesorMaximo { get; init; } = 200;

    /// <summary>Lado máximo que se intenta, cm.</summary>
    public double LadoMaximo { get; init; } = 1000;

    /// <summary>Paso de las dimensiones, cm.</summary>
    public double Paso { get; init; } = 5;

    /// <summary>Las varillas permitidas en las parrillas.</summary>
    public IReadOnlyList<VarillaCorrugada>? Varillas { get; init; }

    /// <summary>En una zapata rectangular, poner las varillas cortas de la franja central a su propia separación (9.4.7.8) en lugar de uniformes.</summary>
    public bool FranjaCentralConSeparacionPropia { get; init; }

    // Lo que fija una hoja que revisa todas sus zapatas con un mismo dato (la hoja ETABS de ZAPATA AISLADA - NTC 2023: su
    // botón «PROPONER LAS ZAPATAS» pide aquí cada zapata y la calcula después con la hoja). Por omisión, Proponer lo elige.

    /// <summary>
    /// Qué varillas van en la capa de abajo de la parrilla inferior (la exterior, la de más peralte): true las paralelas a x,
    /// false las paralelas a y. Null (por omisión): las de la dirección con más momento por unidad de ancho.
    /// </summary>
    public bool? XEnLaCapaInferior { get; init; }

    /// <summary>
    /// La varilla de la parrilla inferior paralela a x, si se fija: solo se elige su separación (y si ni a la mínima alcanza,
    /// sube h). Null (por omisión): la de <see cref="Varillas"/> que da menos acero.
    /// </summary>
    public VarillaCorrugada? VarillaEnX { get; init; }

    /// <summary>La varilla de la parrilla inferior paralela a y, si se fija (como <see cref="VarillaEnX"/>).</summary>
    public VarillaCorrugada? VarillaEnY { get; init; }

    /// <summary>
    /// La parrilla superior la fija quien pide la propuesta: <see cref="SuperiorX"/> y <see cref="SuperiorY"/> en todas las
    /// vueltas, o ninguna si no se dan. Si con ella no cumple el momento negativo (sin parrilla, el concreto simple de 12.5.2.1;
    /// con la dada, su flexión, su acero mínimo o su separación), sube h hasta que el concreto simple lo tome. Por omisión
    /// (false), Proponer la elige cuando el concreto simple no alcanza.
    /// </summary>
    public bool ParrillaSuperiorFija { get; init; }

    /// <summary>La parrilla superior paralela a x, con <see cref="ParrillaSuperiorFija"/>.</summary>
    public ParrillaDeZapata? SuperiorX { get; init; }

    /// <summary>La parrilla superior paralela a y, con <see cref="ParrillaSuperiorFija"/>.</summary>
    public ParrillaDeZapata? SuperiorY { get; init; }
}

/// <summary>El renglón de la tabla de zapatas aisladas de CadLink (ZapataAisladaRow), en sus unidades.</summary>
/// <param name="Tipo">«CENTRAL» o «LINDERO» (la de esquina se lleva como de lindero).</param>
/// <param name="Id">Nombre de la zapata.</param>
/// <param name="AnchoM">Lado en x, m.</param>
/// <param name="LargoM">Lado en y, m.</param>
/// <param name="ProfundidadM">Desplante, m.</param>
/// <param name="EspesorM">Espesor, m.</param>
/// <param name="DobleParrilla">«SI» o «NO».</param>
/// <param name="VarInf">Parrilla inferior, varilla que corre a lo largo (paralela a y).</param>
/// <param name="SepInf">Su separación, cm.</param>
/// <param name="VarInfTrans">Parrilla inferior, varilla transversal (paralela a x).</param>
/// <param name="SepInfTrans">Su separación, cm.</param>
public sealed record FilaDeZapataAislada(
    string Tipo, string Id, double AnchoM, double LargoM, double ProfundidadM, double EspesorM, string DobleParrilla,
    string VarInf, string SepInf, string VarInfTrans, string SepInfTrans, string VarSup, string SepSup, string VarSupTrans, string SepSupTrans, string Fc);

/// <summary>Una zapata propuesta con su armado, su revisión y el renglón para la tabla.</summary>
public sealed class ZapataAisladaPropuesta
{
    /// <summary>La geometría.</summary>
    public required ZapataAislada Zapata { get; init; }

    /// <summary>El armado.</summary>
    public required ArmadoDeZapata Armado { get; init; }

    /// <summary>La revisión completa con ese armado.</summary>
    public required ResultadoDeZapataAislada Revision { get; init; }

    /// <summary>Las decisiones del dimensionamiento, para la memoria.</summary>
    public List<string> Pasos { get; } = new();

    /// <summary>El renglón para la tabla de zapatas aisladas de CadLink.</summary>
    public FilaDeZapataAislada Fila
    {
        get
        {
            static string Sep(ParrillaDeZapata? p) => p is null ? "" : p.Separacion.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
            var z = Zapata;
            var a = Armado;
            return new FilaDeZapataAislada(
                z.Tipo == TipoDeZapataAislada.Central ? "CENTRAL" : "LINDERO", z.Nombre,
                UnidadesMks.CmAMetros(z.Lx), UnidadesMks.CmAMetros(z.Ly), UnidadesMks.CmAMetros(z.Desplante), UnidadesMks.CmAMetros(z.Espesor),
                a.DobleParrilla ? "SI" : "NO",
                a.InferiorY.Varilla.Nombre, Sep(a.InferiorY), a.InferiorX.Varilla.Nombre, Sep(a.InferiorX),
                a.SuperiorY?.Varilla.Nombre ?? "", Sep(a.SuperiorY), a.SuperiorX?.Varilla.Nombre ?? "", Sep(a.SuperiorX),
                z.Concreto.Fc.ToString("0", System.Globalization.CultureInfo.InvariantCulture));
        }
    }
}

/// <summary>El dimensionamiento y el armado automáticos de una zapata aislada.</summary>
public static class DisenoDeZapataAislada
{
    /// <summary>
    /// Propone Lx, Ly, h y el armado que cumplen todas las revisiones (o, si no se logra dentro de
    /// los límites, lo más cercano, con sus fallas a la vista).
    /// </summary>
    public static ZapataAisladaPropuesta Proponer(
        DatosDeZapataAislada datos, IReadOnlyList<CargaEnCimentacion> ultimas, TerrenoDeCimentacion terreno,
        CriteriosDeZapata? criterios = null, IReadOnlyList<CargaEnCimentacion>? servicio = null)
    {
        var cr = criterios ?? new CriteriosDeZapata();
        var c = datos.Concreto;
        var a = datos.Acero;
        var paso = datos.Paso;
        var apoyo = datos.Dado ?? datos.Columna;
        var (hx, hy) = apoyo.MedioAnchoDeCaja();
        var pasos = new List<string>();

        // Espigas: las dadas o las mínimas (6.10.3.4.1) con #5, al menos cuatro.
        var espigas = datos.Espigas;

        if (espigas is null)
        {
            var v5 = CatalogoVarillas.Numero(5);
            var n = Math.Max(4, (int)Math.Ceiling((0.005 * apoyo.Area / v5.AreaCm2) - 1e-9));
            espigas = new EspigasDeColumna(n, v5) { SonLasDeLaColumna = false };
            pasos.Add($"No se dieron las varillas de la columna: se proponen {espigas} como espigas mínimas (0.005·Ag, 6.10.3.4.1).");
        }

        // 1. Espesor inicial.
        var dbRef = 1.59;
        var hMin = Math.Max(datos.EspesorMinimo, 15 + datos.Recubrimiento + (1.5 * dbRef));
        var ldh = Desarrollo.Gancho(espigas.Varilla, c, a, recubrimientoAmplio: true);
        var ldc = Desarrollo.Compresion(espigas.Varilla, c, a);
        var porAnclaje = Math.Max(ldh, ldc) + datos.Recubrimiento + (2 * dbRef) - (datos.Dado is null ? 0 : datos.AlturaDelDado);
        hMin = Math.Max(hMin, porAnclaje);
        var h = Math.Ceiling((hMin / paso) - 1e-9) * paso;
        pasos.Add($"Espesor inicial h = {h:0} cm: mínimo pedido, d ≥ 15 cm (9.4.6.1) y anclaje de {espigas.Varilla.Nombre} (Ldh = {ldh:0.0}, Ldc = {ldc:0.0} cm).");

        // Volado inicial: si la resistencia (o la admisible) es un número fijo, el área que pide la
        // mayor carga, un poco por debajo; con parámetros del suelo r cambia con B y se parte del menor.
        var constante = terreno.Forma is FormaDelDatoDelTerreno.ResistenciaDeDiseno or FormaDelDatoDelTerreno.PresionAdmisible;
        var pMax = ultimas.Concat(servicio ?? Array.Empty<CargaEnCimentacion>()).Select(u => u.P).DefaultIfEmpty(0).Max();
        var areaCentrada = constante ? Math.Max(pMax * 1.1 / Math.Max(terreno.Valor, 1e-6), 4 * hx * hy) : 4 * hx * hy;
        var volado = Math.Max(paso, Math.Floor((((-(2 * (hx + hy))) + Math.Sqrt((4 * (hx + hy) * (hx + hy)) + (4 * Math.Max(areaCentrada - (4 * hx * hy), 0)))) / 4 / paso) - 1) * paso);
        var limiteLindero = constante && (datos.LinderoX != 0 || datos.LinderoY != 0) ? 1.5 * areaCentrada : double.PositiveInfinity;

        ZapataAislada Geometria(double v, double hh)
        {
            var lx = datos.LinderoX != 0 ? (2 * hx) + v : (2 * hx) + (2 * v);
            var ly = datos.LinderoY != 0 ? (2 * hy) + v : (2 * hy) + (2 * v);
            var px = datos.LinderoX == 0 ? 0 : datos.LinderoX * ((lx / 2) - hx);
            var py = datos.LinderoY == 0 ? 0 : datos.LinderoY * ((ly / 2) - hy);
            return new ZapataAislada
            {
                Nombre = datos.Nombre,
                Lx = lx,
                Ly = ly,
                Espesor = hh,
                Desplante = datos.Desplante,
                Columna = datos.Columna,
                Dado = datos.Dado,
                AlturaDelDado = datos.AlturaDelDado,
                PosicionX = px,
                PosicionY = py,
                BrazoDeLasFuerzas = hh + (datos.AlturaDeLasFuerzas ?? datos.AlturaDelDado),
                Concreto = c,
                Acero = a,
                Recubrimiento = datos.Recubrimiento
            };
        }

        var prueba = ArmadoDePrueba(espigas);
        ZapataAisladaPropuesta? ultima = null;

        while (h <= datos.EspesorMaximo + 1e-9)
        {
            // 2. Volado que satisface al terreno con este espesor.
            var z = Geometria(volado, h);

            while (true)
            {
                var soloTerreno = RevisionDeZapataAislada.Revisar(z, prueba, ultimas, terreno, cr, servicio, true);
                var cumple = soloTerreno.Revisiones.Where(EsDelTerreno).All(x => x.Cumple);

                if (cumple)
                {
                    break;
                }

                if (Math.Max(z.Lx, z.Ly) >= datos.LadoMaximo - 1e-9 || z.Lx * z.Ly >= limiteLindero)
                {
                    pasos.Add(z.Lx * z.Ly >= limiteLindero
                        ? $"La zapata de lindero llegó a 1.5 veces el área de la centrada ({z.Lx:0} × {z.Ly:0} cm) sin cumplir con el terreno: use una trabe de liga (TrabesDeLiga.ZapataDeLindero) o una zapata combinada."
                        : $"Se llegó al lado máximo ({datos.LadoMaximo:0} cm) sin cumplir con el terreno.");
                    break;
                }

                volado += paso;
                z = Geometria(volado, h);
            }

            // 3. Armado y revisión completa.
            var armado = Armar(z, ultimas, terreno, cr, servicio, espigas, datos, prueba);
            var rev = RevisionDeZapataAislada.Revisar(z, armado, ultimas, terreno, cr, servicio);
            ultima = new ZapataAisladaPropuesta { Zapata = z, Armado = armado, Revision = rev };

            var fallasDelConcreto = rev.Fallas.Where(x => !EsDelTerreno(x) && !EsDelArmado(x)).ToList();

            if (fallasDelConcreto.Count == 0)
            {
                pasos.Add($"Cumple con {z.Lx:0} × {z.Ly:0} × {h:0} cm.");
                break;
            }

            pasos.Add($"Con h = {h:0} cm no cumple: {string.Join("; ", fallasDelConcreto.Select(f => f.Concepto))}. Se aumenta h.");
            h += paso;
        }

        ultima ??= new ZapataAisladaPropuesta
        {
            Zapata = Geometria(volado, datos.EspesorMaximo),
            Armado = prueba,
            Revision = RevisionDeZapataAislada.Revisar(Geometria(volado, datos.EspesorMaximo), prueba, ultimas, terreno, cr, servicio)
        };
        ultima.Pasos.AddRange(pasos);
        return ultima;
    }

    /// <summary>¿La revisión es del terreno (la arregla el área) y no del concreto (la arregla el espesor)?</summary>
    private static bool EsDelTerreno(Revision r) =>
        r.Clausula.StartsWith("NTC-Cimentaciones", StringComparison.Ordinal)
        || r.Concepto.StartsWith("Equilibrio", StringComparison.Ordinal)
        || r.Concepto.StartsWith("Excentricidad", StringComparison.Ordinal)
        || r.Concepto.StartsWith("Deslizamiento", StringComparison.Ordinal);

    /// <summary>
    /// ¿La revisión es del reparto del armado y no la arregla el espesor? La franja central de 9.4.7.8
    /// se cumple con más varillas en la franja (Armar las elige así); un espesor mayor solo sube el
    /// acero mínimo 0.0018·b·h y con él lo que pide la franja.
    /// </summary>
    private static bool EsDelArmado(Revision r) => r.Clausula.Contains("9.4.7.8", StringComparison.Ordinal);

    private static ArmadoDeZapata ArmadoDePrueba(EspigasDeColumna espigas)
    {
        var v = CatalogoVarillas.Numero(5);
        return new ArmadoDeZapata { InferiorX = new ParrillaDeZapata(v, 20), InferiorY = new ParrillaDeZapata(v, 20), Espigas = espigas };
    }

    /// <summary>Elige las parrillas para la geometría dada.</summary>
    private static ArmadoDeZapata Armar(
        ZapataAislada z, IReadOnlyList<CargaEnCimentacion> ultimas, TerrenoDeCimentacion terreno, CriteriosDeZapata cr,
        IReadOnlyList<CargaEnCimentacion>? servicio, EspigasDeColumna espigas, DatosDeZapataAislada datos, ArmadoDeZapata prueba)
    {
        var c = z.Concreto;
        var a = z.Acero;
        var h = z.Espesor;
        var sMax = Math.Min(2 * h, 45.0);
        var varillas = datos.Varillas ?? ParrillasDeCimentacion.VarillasUsuales;

        // Los momentos no dependen del armado: se sacan de una revisión con el armado de prueba.
        var base0 = RevisionDeZapataAislada.Revisar(z, prueba, ultimas, terreno, cr, servicio);
        var fx = base0.FlexionEnX;
        var fy = base0.FlexionEnY;

        if (fx is null || fy is null)
        {
            return prueba;
        }

        // La dirección con más momento por unidad de ancho va abajo, salvo que se fije la capa; la varilla de cada dirección,
        // la de menos acero de las permitidas o la que se fije.
        var xAbajo = datos.XEnLaCapaInferior ?? (fx.MuInferior / z.Ly >= fy.MuInferior / z.Lx);
        IReadOnlyList<VarillaCorrugada> varillasX = datos.VarillaEnX is { } vx ? new[] { vx } : varillas;
        IReadOnlyList<VarillaCorrugada> varillasY = datos.VarillaEnY is { } vy ? new[] { vy } : varillas;
        var extra = new Dictionary<string, double> { ["x"] = 0, ["y"] = 0 };
        var franja = new Dictionary<string, double> { ["x"] = 1, ["y"] = 1 };
        ArmadoDeZapata armado = prueba;

        for (var vuelta = 0; vuelta < 4; vuelta++)
        {
            ParrillaDeZapata? px = null, py = null;
            var dbOtro = 1.59;

            for (var iter = 0; iter < 2; iter++)
            {
                px = ElegirDireccion("x", fx.MuInferior, z, c, a, sMax, varillasX, xAbajo, py?.Varilla.DiametroCm ?? dbOtro, extra["x"], franja["x"], datos);
                py = ElegirDireccion("y", fy.MuInferior, z, c, a, sMax, varillasY, !xAbajo, px?.Varilla.DiametroCm ?? dbOtro, extra["y"], franja["y"], datos);
            }

            px ??= new ParrillaDeZapata(varillasX[^1], ParrillasDeCimentacion.SeparacionMinima);
            py ??= new ParrillaDeZapata(varillasY[^1], ParrillasDeCimentacion.SeparacionMinima);

            ParrillaDeZapata? sx = null, sy = null;

            if (datos.ParrillaSuperiorFija)
            {
                // La que se dio (o ninguna), haga falta o no: la revisión dice si alcanza y, si no, Proponer sube h.
                (sx, sy) = (datos.SuperiorX, datos.SuperiorY);
            }
            else if (fx.RequiereParrillaSuperior || fy.RequiereParrillaSuperior)
            {
                // La parrilla superior se pone en las dos direcciones (las varillas se sostienen entre sí).
                sx = ParrillasDeCimentacion.Elegir(v => Math.Max(
                        Flexion.AceroRequerido(fx.MuSuperior, SeccionDeViga.Rectangular(z.Ly, h), h - z.Recubrimiento - (v.DiametroCm / 2), c, a) ?? double.PositiveInfinity,
                        0.0018 * z.Ly * h), z.Ly, z.Recubrimiento, sMax, varillas);
                sy = ParrillasDeCimentacion.Elegir(v => Math.Max(
                        Flexion.AceroRequerido(fy.MuSuperior, SeccionDeViga.Rectangular(z.Lx, h), h - z.Recubrimiento - (v.DiametroCm / 2) - 1.59, c, a) ?? double.PositiveInfinity,
                        0.0018 * z.Lx * h), z.Lx, z.Recubrimiento, sMax, varillas);
            }

            armado = new ArmadoDeZapata
            {
                InferiorX = px,
                InferiorY = py,
                SuperiorX = sx,
                SuperiorY = sy,
                XEnLaCapaInferior = xAbajo,
                Espigas = espigas
            };

            // 6.7.6.1.2: si pide más acero en blosa, se aumenta el de esa dirección y se vuelve a elegir.
            // 9.4.7.8: la franja se eligió con el d de la otra capa de la vuelta anterior; si con el
            // armado final todavía le falta, se le pide un poco más y se vuelve a elegir.
            var rev = RevisionDeZapataAislada.Revisar(z, armado, ultimas, terreno, cr, servicio);
            var faltas = rev.Fallas.Where(f => f.Clausula.Contains("6.7.6.1.2", StringComparison.Ordinal)).ToList();
            var faltasFranja = rev.Fallas.Where(EsDelArmado).ToList();

            if (faltas.Count == 0 && faltasFranja.Count == 0)
            {
                break;
            }

            foreach (var f in faltas)
            {
                var dir = f.Concepto.EndsWith("en x", StringComparison.Ordinal) ? "x" : "y";
                extra[dir] = Math.Max(extra[dir], 1) * (f.Limite / Math.Max(f.Valor, 1e-6)) * 1.02;
            }

            foreach (var f in faltasFranja)
            {
                var dir = f.Concepto.Contains("en x)", StringComparison.Ordinal) ? "x" : "y";
                franja[dir] *= f.Limite / Math.Max(f.Valor, 1e-6) * 1.02;
            }
        }

        return armado;
    }

    /// <summary>La parrilla inferior de una dirección: As por flexión con el d de su capa, el mínimo y la franja central.</summary>
    /// <param name="factorExtra">Cuántas veces el acero requerido pide 6.7.6.1.2 en blosa (1: nada más).</param>
    /// <param name="factorFranja">Cuántas veces 2a1/(a1 + a2) del total pide la franja central (1, salvo el ajuste de Armar).</param>
    private static ParrillaDeZapata? ElegirDireccion(
        string dir, double mu, ZapataAislada z, MaterialConcreto c, MaterialAcero a, double sMax,
        IReadOnlyList<VarillaCorrugada> varillas, bool abajo, double dbOtra, double factorExtra, double factorFranja, DatosDeZapataAislada datos)
    {
        var ancho = dir == "x" ? z.Ly : z.Lx;
        var h = z.Espesor;
        var a1 = Math.Min(z.Lx, z.Ly);
        var a2 = Math.Max(z.Lx, z.Ly);
        var gamma = 2 * a1 / (a1 + a2);

        // Varillas paralelas al lado corto (repartidas en el largo): 9.4.7.8.
        var paraleloAlCorto = Math.Abs(z.Lx - z.Ly) > 1e-6 && Math.Abs(ancho - a2) < 1e-6;

        // El total que pide la flexión en la cara con el d de su capa, y no menos de 0.0018·b·h.
        double? Total(VarillaCorrugada v)
        {
            var d = abajo ? h - z.Recubrimiento - (v.DiametroCm / 2) : h - z.Recubrimiento - dbOtra - (v.DiametroCm / 2);
            var asFlex = Flexion.AceroRequerido(mu, SeccionDeViga.Rectangular(ancho, h), d, c, a);
            return asFlex is null ? null : Math.Max(asFlex.Value, 0.0018 * ancho * h);
        }

        double? Requerido(VarillaCorrugada v) => Total(v) is double t ? t * Math.Max(1, factorExtra) : null;

        // 9.4.7.8 con la parrilla uniforme: las varillas que caen dentro de la franja central de ancho a1,
        // contadas una por una como las cuenta la revisión (RevisarFranjaCentral), deben dar 2a1/(a1 + a2)
        // del total. Antes se repartían 2a2/(a1 + a2) veces el total suponiendo que la franja se lleva la
        // fracción a1/a2 de las varillas; con pocas varillas, las dos de las orillas (a r del borde) caen
        // fuera de la franja y la cuenta no alcanzaba: Proponer subía el espesor (de 60 a 115 cm en el
        // ejemplo de la hoja ZAPATA AISLADA) por una falla que se arregla con una varilla más.
        var centro = dir == "x" ? z.PosicionY : z.PosicionX;
        var medio = a1 / 2;
        var c0 = Math.Clamp(centro, (-a2 / 2) + medio, (a2 / 2) - medio);

        bool Franja(ParrillaDeZapata p) =>
            ParrillasDeCimentacion.AceroEnFranja(p, a2, z.Recubrimiento, c0 - medio, c0 + medio, centro, a1)
            >= (gamma * (Total(p.Varilla) ?? double.PositiveInfinity) * Math.Max(1, factorFranja)) - 1e-9;

        var uniforme = paraleloAlCorto && !datos.FranjaCentralConSeparacionPropia;
        var p = ParrillasDeCimentacion.Elegir(Requerido, ancho, z.Recubrimiento, sMax, varillas, uniforme ? Franja : null);

        if (p is null || !paraleloAlCorto || !datos.FranjaCentralConSeparacionPropia)
        {
            return p;
        }

        // Franja central de ancho a1 con 2a1/(a1 + a2) del total; el resto, con la separación general.
        var req = Requerido(p.Varilla) ?? 0;
        var sCentral = Math.Floor(Math.Min(sMax, p.Varilla.AreaCm2 * a1 / Math.Max(gamma * req, 1e-9)) / ParrillasDeCimentacion.PasoDeSeparacion) * ParrillasDeCimentacion.PasoDeSeparacion;
        var sResto = Math.Floor(Math.Min(sMax, p.Varilla.AreaCm2 * (a2 - a1) / Math.Max((1 - gamma) * req, 1e-9)) / ParrillasDeCimentacion.PasoDeSeparacion) * ParrillasDeCimentacion.PasoDeSeparacion;
        return new ParrillaDeZapata(p.Varilla, Math.Max(ParrillasDeCimentacion.SeparacionMinima, sResto))
        {
            SeparacionCentral = Math.Max(ParrillasDeCimentacion.SeparacionMinima, sCentral)
        };
    }
}
