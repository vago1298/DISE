using CadLink.Diseno.Concreto;

namespace CadLink.Diseno.Cimentacion;

// ============================================================================
//  ZAPATA CORRIDA BAJO MURO (NTC-Concreto 2023, 9.3.1.3, 9.4 y 6.6; NTC-Cimentaciones 3.4.2)
//
//  Se diseña un metro de zapata como losa en una dirección apoyada en el terreno (9.3.1.3): el
//  muro baja su carga por metro (P, el momento transversal M y el cortante V), la zapata reparte la
//  reacción en su ancho B y trabaja en voladizo a cada lado del muro.
//
//    - TERRENO: la carga total por metro (muro, zapata y relleno; el suelo con factor 1, 3.3.1)
//      con su excentricidad (M + V·H, más la del muro si es de lindero) en el ancho efectivo
//      B' = B − 2e (3.4.2.3.7), contra r con L igual a la longitud del cimiento (3.4.2.3.3b);
//      excentricidad en el tercio medio (3.4.2.3.10).
//    - SECCIÓN CRÍTICA (tabla 9.4.7.4): en el paño de un muro de concreto; a la mitad entre el paño
//      y el eje en uno de mampostería (c/4 hacia adentro del paño).
//    - FLEXIÓN (6.6.5.1 → 5.2) con As,mín = 0.0018·b·h (6.6.6.1.1), s ≤ 3h y 45 cm (6.6.7.1.2) y la
//      sección controlada por tensión (6.6.3.3.1).
//    - CORTANTE a d de la sección crítica (9.4.8.2) con Vc de 5.5.3.2.1. Aquí λs se desprecia por
//      omisión: 9.3.1.6 lo permite justamente en zapatas corridas apoyadas en el terreno (el libro
//      del usuario hace lo mismo).
//    - REFUERZO LONGITUDINAL por contracción y temperatura, 0.0018·B·h (13.8.2.1.1), con s ≤ 5h y
//      45 cm (6.6.7.5.2.1).
//    - En la de LINDERO, el muro queda a B/2 − c/2 del centro. Una contratrabe o trabe de liga puede
//      tomar toda o parte de esa excentricidad: la fracción que se le asigne sale como el momento
//      por metro con que se diseña la contratrabe, y el resto lo toma la zapata girando.
//
//  Escrito desde cero con la NTC 2023 (el programa original no tenía zapatas corridas de concreto;
//  su cimiento corrido era de concreto ciclópeo de la E.070). Sigue la forma de las hojas ZAPATA
//  CENTRAL y ZAPATA LINDERO del libro ZAPATA_CORRIDA_NTC2023 del usuario.
// ============================================================================

/// <summary>Material del muro que carga la zapata corrida: decide la sección crítica (tabla 9.4.7.4).</summary>
public enum MaterialDelMuro
{
    /// <summary>Muro de concreto: sección crítica en el paño.</summary>
    Concreto,

    /// <summary>Muro de mampostería de tabique o piedra: a la mitad entre el paño y el eje.</summary>
    Mamposteria
}

/// <summary>Una zapata corrida bajo un muro, por metro de longitud. Todo en cm.</summary>
public sealed record ZapataCorrida
{
    /// <summary>Como se llama.</summary>
    public string Nombre { get; init; } = "ZC-1";

    /// <summary>Ancho B, cm.</summary>
    public required double Ancho { get; init; }

    /// <summary>Espesor h, cm.</summary>
    public required double Espesor { get; init; }

    /// <summary>Profundidad de desplante, cm.</summary>
    public required double Desplante { get; init; }

    /// <summary>Espesor del muro (o ancho de la contratrabe) sobre la zapata, cm.</summary>
    public required double AnchoDelMuro { get; init; }

    /// <summary>El material del muro.</summary>
    public MaterialDelMuro Muro { get; init; } = MaterialDelMuro.Concreto;

    /// <summary>Posición del eje del muro respecto al centro de la zapata, cm (en una de lindero, ±(B/2 − c/2)).</summary>
    public double PosicionDelMuro { get; init; }

    /// <summary>Longitud total del cimiento, cm, para B/L en los coeficientes de capacidad de carga.</summary>
    public double Longitud { get; init; } = 10_000;

    /// <summary>Distancia del punto donde se dan las fuerzas al fondo de la zapata, cm; si no se da, el espesor.</summary>
    public double? BrazoDeLasFuerzas { get; init; }

    /// <summary>El concreto.</summary>
    public required MaterialConcreto Concreto { get; init; }

    /// <summary>El acero.</summary>
    public MaterialAcero Acero { get; init; } = new();

    /// <summary>Recubrimiento libre, cm.</summary>
    public double Recubrimiento { get; init; } = 7.5;

    /// <summary>
    /// Fracción (0 a 1) del momento por la excentricidad del muro de lindero que toma la contratrabe
    /// o trabe de liga; la zapata toma el resto.
    /// </summary>
    public double FraccionQueTomaLaContratrabe { get; init; }

    /// <summary>El brazo de los cortantes, cm.</summary>
    public double Brazo => BrazoDeLasFuerzas ?? Espesor;

    /// <summary>¿El muro está al ras de un borde?</summary>
    public bool DeLindero => Math.Abs(Math.Abs(PosicionDelMuro) + (AnchoDelMuro / 2) - (Ancho / 2)) < 1.0;
}

/// <summary>El armado de una zapata corrida.</summary>
public sealed record ArmadoDeZapataCorrida
{
    /// <summary>Varillas transversales del lecho inferior (perpendiculares al muro).</summary>
    public required ParrillaDeZapata Transversal { get; init; }

    /// <summary>Varillas longitudinales (paralelas al muro), encima de las transversales.</summary>
    public required ParrillaDeZapata Longitudinal { get; init; }

    /// <summary>Transversales del lecho superior, si las pide el momento negativo.</summary>
    public ParrillaDeZapata? TransversalSuperior { get; init; }
}

/// <summary>Lo que se revisó de una zapata corrida.</summary>
public sealed class ResultadoDeZapataCorrida : ResultadoDeRevision
{
    /// <summary>La zapata.</summary>
    public required ZapataCorrida Zapata { get; init; }

    /// <summary>El armado.</summary>
    public required ArmadoDeZapataCorrida Armado { get; init; }

    /// <summary>Las presiones de cada combinación.</summary>
    public List<PresionEnCombinacion> Presiones { get; } = new();

    /// <summary>Peralte efectivo de las transversales, cm.</summary>
    public double D { get; init; }

    /// <summary>Mu por metro en la sección crítica (tensión abajo), kg-cm.</summary>
    public double Mu { get; set; }

    /// <summary>MR por metro, kg-cm.</summary>
    public double MR { get; set; }

    /// <summary>Vu por metro a d de la sección crítica, kg.</summary>
    public double Vu { get; set; }

    /// <summary>VcR por metro, kg.</summary>
    public double VcR { get; set; }

    /// <summary>El momento por metro que debe tomar la contratrabe de lindero, kg-cm (con la combinación que rige).</summary>
    public double MomentoParaLaContratrabe { get; set; }
}

/// <summary>La revisión y el diseño de zapatas corridas.</summary>
public static class RevisionDeZapataCorrida
{
    private const string Ntc = "NTC-Concreto 2023, ";

    private const string NtcCim = "NTC-Cimentaciones 2023, ";

    /// <summary>Un metro de zapata.</summary>
    private const double Metro = 100.0;

    /// <summary>
    /// Revisa la zapata con su armado. Las cargas van POR METRO DE MURO: P (kg/m), My (el momento
    /// transversal que comprime el lado +x, kg-cm/m) y Vx (kg/m); Mx y Vy no se usan.
    /// </summary>
    public static ResultadoDeZapataCorrida Revisar(
        ZapataCorrida z, ArmadoDeZapataCorrida armado, IReadOnlyList<CargaEnCimentacion> ultimas, TerrenoDeCimentacion terreno,
        CriteriosDeZapata? criterios = null)
    {
        var cr = criterios ?? new CriteriosDeZapata { DespreciarFactorDeTamano = true };
        var c = z.Concreto;
        var a = z.Acero;
        var h = z.Espesor;
        var b = z.Ancho;
        var d = h - z.Recubrimiento - (armado.Transversal.Varilla.DiametroCm / 2);
        var r = new ResultadoDeZapataCorrida { Zapata = z, Armado = armado, D = d };
        var colindancia = cr.Colindancia ?? z.DeLindero;

        r.Agregar(Revision.Minimo("Resistencia del concreto de la cimentación", Ntc + "9.2.1.3 y tabla 2.2.6.3", c.Fc, 250, "kg/cm²"));
        r.Agregar(Revision.Minimo("Recubrimiento libre", Ntc + "9.2.2.2 (tabla 9.2.2.2)", z.Recubrimiento, 7.5, "cm"));
        r.Agregar(Revision.Minimo("Peralte efectivo de la zapata", Ntc + "9.4.6.1", d, 15.0, "cm"));

        var gc = cr.PesoDelConcreto / 1e6;
        var gr = cr.PesoDelRelleno / 1e6;
        var relleno = Math.Max(0, z.Desplante - h);
        // Lo que gravita sobre la zapata: su peso en todo el ancho y el relleno (con la sobrecarga) solo fuera del muro.
        var estados = new List<(CargaEnCimentacion C, PresionDeContacto Diseno, double Concreto, double Relleno)>();
        Revision? peorCarga = null;
        Revision? peorExc = null;
        var mContratrabe = 0.0;

        foreach (var u in ultimas)
        {
            var fc = u.FactorDePermanentes;
            var wz = gc * h * b * Metro;
            var wr = gr * relleno * Math.Max(0, b - z.AnchoDelMuro) * Metro;
            var wp = cr.CargaSobreElRelleno / 1e4 * Math.Max(0, b - z.AnchoDelMuro) * Metro;
            var total = u.P + (fc * (wz + wp)) + wr;
            var excentricoMuro = u.P * z.PosicionDelMuro;
            var m = u.My + (u.Vx * z.Brazo) + (excentricoMuro * (1 - z.FraccionQueTomaLaContratrabe));
            mContratrabe = Math.Max(mContratrabe, Math.Abs(excentricoMuro * z.FraccionQueTomaLaContratrabe));
            var e = total > 0 ? m / total : 0;
            var bp = b - (2 * Math.Abs(e));
            var hay = total > 0 && bp > 0;
            var q = hay ? total / (bp * Metro) : double.PositiveInfinity;
            var tan = total > 0 ? Math.Abs(u.Vx) / total : double.PositiveInfinity;
            var res = hay ? terreno.Resistencia(new CasoDeCapacidad(bp, z.Longitud, z.Desplante, tan, false), colindancia) : null;
            var rigida = PresionDeContacto.Lineal(b, Metro, total, e, 0);

            r.Presiones.Add(new PresionEnCombinacion
            {
                Combinacion = u.Nombre,
                CargaTotal = total,
                Ex = e,
                AnchoEfectivoX = bp,
                AnchoEfectivoY = Metro,
                PresionEfectiva = q,
                Resistencia = res,
                PresionMaximaLineal = rigida.HayEquilibrio ? rigida.Maxima : double.PositiveInfinity,
                PresionMinimaLineal = rigida.HayEquilibrio ? rigida.Minima : 0,
                FraccionEnContacto = rigida.HayEquilibrio ? rigida.FraccionEnContacto : 0,
                TanDelta = tan,
                HayEquilibrio = hay
            });

            if (!hay)
            {
                r.Agregar(Revision.Minimo("Equilibrio de la zapata con el suelo (resultante dentro del ancho)", NtcCim + "3.4.2.3.7", 0, 1, "",
                    $"{u.Nombre}: la resultante cae fuera del ancho (1 = hay equilibrio)"));
                continue;
            }

            if (res is not null)
            {
                var rev = Revision.Resistencia("Capacidad de carga del terreno, ΣQ·FC/A' < r", NtcCim + "3.4.2.1 y 3.4.2.3.7", q, res.R, "kg/cm²",
                    $"{u.Nombre}: ΣQFc = {total:0} kg/m en B' = {bp:0.#} cm; {res.Ecuacion}" + (res.FR > 0 ? $" con FR = {res.FR:0.00}" : ""));

                if (peorCarga is null || rev.Indice > peorCarga.Indice)
                {
                    peorCarga = rev;
                }
            }

            var exc = Revision.Maximo("Excentricidad en el tercio medio, e/(B/6)", NtcCim + "3.4.2.3.10", Math.Abs(e) / (b / 6), 1.0, "",
                $"{u.Nombre}: e = {e:0.0} cm");

            if (peorExc is null || exc.Indice > peorExc.Indice)
            {
                peorExc = exc;
            }

            var diseno = PresionDeContacto.Calcular(cr.Distribucion, b, Metro, total, e, 0);
            estados.Add((u, diseno, fc * gc * h, (gr * relleno) + (fc * cr.CargaSobreElRelleno / 1e4)));
        }

        if (peorCarga is not null)
        {
            r.Agregar(peorCarga);
        }
        else if (!terreno.PermiteRevisarFalla)
        {
            r.Avisos.Add("El terreno se dio como presión admisible: la revisión de falla 3.4.2.1 pide la capacidad de carga reducida r.");
        }

        if (peorExc is not null)
        {
            if (cr.ElementoAislado)
            {
                r.Agregar(peorExc);
            }
            else if (!peorExc.Cumple)
            {
                r.Avisos.Add($"La resultante sale del tercio medio ({peorExc.Nota}): 3.4.2.3.10 pide buscar que quede dentro.");
            }
        }

        r.MomentoParaLaContratrabe = mContratrabe;

        if (z.FraccionQueTomaLaContratrabe > 0)
        {
            r.Avisos.Add($"La contratrabe o trabe de liga de lindero debe tomar {UnidadesMks.KgCmATonMetro(mContratrabe):0.00} t·m por metro de muro (9.5).");
        }

        if (estados.Count == 0)
        {
            return r;
        }

        // Sección crítica (tabla 9.4.7.4): paño del muro de concreto; mitad entre paño y eje en mampostería.
        var alPaño = z.AnchoDelMuro / 2;
        var dist = z.Muro == MaterialDelMuro.Mamposteria ? alPaño / 2 : alPaño;
        var secciones = new List<(double X, int Lado, double Volado)>();
        var mas = z.PosicionDelMuro + dist;
        var menos = z.PosicionDelMuro - dist;

        if (mas < (b / 2) - 1e-6)
        {
            secciones.Add((mas, 1, (b / 2) - mas));
        }

        if (menos > (-b / 2) + 1e-6)
        {
            secciones.Add((menos, -1, menos + (b / 2)));
        }

        var zapata = PoligonosConvexos.Rectangulo(-b / 2, -Metro / 2, b / 2, Metro / 2);
        double muInf = 0, muSup = 0, vu = 0;
        string cInf = "", cSup = "", cV = "";

        // El tramo con relleno de una región que va de x hacia el borde del lado dado: (A, Sx) por metro.
        var caraMas = z.PosicionDelMuro + (z.AnchoDelMuro / 2);
        var caraMenos = z.PosicionDelMuro - (z.AnchoDelMuro / 2);

        (double A, double Sx) Relleno(double x, int lado)
        {
            var (x0, x1) = lado > 0 ? (Math.Max(x, caraMas), b / 2) : (-b / 2, Math.Min(x, caraMenos));
            return x1 > x0 ? (Metro * (x1 - x0), Metro * ((x1 * x1) - (x0 * x0)) / 2) : (0, 0);
        }

        foreach (var (u, dis, wc, wr) in estados)
        {
            foreach (var (x, lado, volado) in secciones)
            {
                var region = PoligonosConvexos.Recortar(lado > 0
                    ? PoligonosConvexos.Rectangulo(x, -Metro / 2, b / 2, Metro / 2)
                    : PoligonosConvexos.Rectangulo(-b / 2, -Metro / 2, x, Metro / 2), zapata);
                var mr = PoligonosConvexos.Momentos(region);
                var rf = Relleno(x, lado);
                var brazo = dis.Integrar(region, x).MomentoEnX - (wc * (mr.Sx - (x * mr.A))) - (wr * (rf.Sx - (x * rf.A)));
                var m = lado > 0 ? brazo : -brazo;

                if (m > muInf)
                {
                    (muInf, cInf) = (m, u.Nombre);
                }

                if (-m > muSup)
                {
                    (muSup, cSup) = (-m, u.Nombre);
                }

                if (volado > d)
                {
                    var xv = x + (lado * d);
                    var rv = PoligonosConvexos.Recortar(lado > 0
                        ? PoligonosConvexos.Rectangulo(xv, -Metro / 2, b / 2, Metro / 2)
                        : PoligonosConvexos.Rectangulo(-b / 2, -Metro / 2, xv, Metro / 2), zapata);
                    var v = Math.Abs(dis.Integrar(rv).Fuerza - (wc * PoligonosConvexos.Area(rv)) - (wr * Relleno(xv, lado).A));

                    if (v > vu)
                    {
                        (vu, cV) = (v, u.Nombre);
                    }
                }
            }
        }

        // Flexión por metro.
        var seccion = SeccionDeViga.Rectangular(Metro, h);
        var colocado = armado.Transversal.Varilla.AreaCm2 * Metro / armado.Transversal.Separacion;
        var res2 = Flexion.Resistencia(seccion, new[] { new CapaDeAcero(colocado, d) }, c, a);
        r.Mu = muInf;
        r.MR = res2.MR;
        r.Agregar(Revision.Resistencia("Flexión en la sección crítica, por metro", Ntc + "9.4.7.1, 9.4.7.4 y 5.2", muInf, res2.MR, "kg-cm",
            $"{(cInf.Length > 0 ? cInf : "sin momento")}: sección crítica {(z.Muro == MaterialDelMuro.Mamposteria ? "a la mitad entre el paño y el eje del muro" : "en el paño del muro")}; {armado.Transversal.Texto}, d = {d:0.0} cm"));
        r.Agregar(Revision.Minimo("Acero mínimo transversal, por metro", Ntc + "6.6.6.1.1", colocado, 0.0018 * Metro * h, "cm²", "0.0018·b·h"));
        r.Agregar(Revision.Maximo("Separación de las varillas transversales", Ntc + "6.6.7.1.2", armado.Transversal.Separacion, Math.Min(3 * h, 45), "cm",
            "el menor de 3h y 45 cm"));
        r.Agregar(Revision.Minimo("Sección controlada por tensión", Ntc + "6.6.3.3.1 y tabla 3.8.2.2", res2.Et, a.Ety + 0.003, "", $"εt = {res2.Et:0.0000}"));

        if (secciones.Count > 0 && muInf > 0)
        {
            var volado = secciones.Min(s => s.Volado);
            var (rev, _) = ParrillasDeCimentacion.Anclaje("transversales", armado.Transversal.Varilla, c, a, volado - z.Recubrimiento, false, z.Recubrimiento);
            r.Agregar(rev);
        }

        // Momento negativo: concreto simple o lecho superior.
        var hs = Math.Max(0, h - 5);
        var mSimple = FactoresDeResistencia.ConcretoSimple * 1.33 * c.Lambda * Math.Sqrt(c.Fc) * Metro * hs * hs / 6;

        if (muSup > mSimple + 1e-6)
        {
            if (armado.TransversalSuperior is null)
            {
                r.Agregar(Revision.Resistencia("Momento negativo sin lecho superior: lo toma el concreto simple", Ntc + "12.5.2.1 y 12.4.4", muSup, mSimple, "kg-cm",
                    $"{cSup}: MR = 0.60·1.33√f'c·b(h − 5)²/6"));
            }
            else
            {
                var ds = h - z.Recubrimiento - (armado.TransversalSuperior.Varilla.DiametroCm / 2);
                var cs = armado.TransversalSuperior.Varilla.AreaCm2 * Metro / armado.TransversalSuperior.Separacion;
                var rs = Flexion.Resistencia(seccion, new[] { new CapaDeAcero(cs, ds) }, c, a);
                r.Agregar(Revision.Resistencia("Flexión negativa, lecho superior, por metro", Ntc + "9.4.7.4 y 5.2", muSup, rs.MR, "kg-cm", $"{cSup}: {armado.TransversalSuperior.Texto}"));
            }
        }

        // Cortante en una dirección.
        var vc = RevisionDeZapataAislada.CortanteSinRefuerzo(c, Metro, d, colocado / (Metro * d), cr.DespreciarFactorDeTamano);
        r.Vu = vu;
        r.VcR = vc.VcR;

        if (secciones.Any(s => s.Volado > d))
        {
            r.Agregar(Revision.Resistencia("Cortante a d de la sección crítica, por metro", Ntc + "9.4.8.2 y 5.5.3.2.1", vu, vc.VcR, "kg",
                $"{(cV.Length > 0 ? cV : "sin cortante")}: {vc.Ecuacion}" + (cr.DespreciarFactorDeTamano ? " (λs despreciado, 9.3.1.6)" : "")));
        }

        // Refuerzo longitudinal por contracción y temperatura.
        var nLong = ParrillasDeCimentacion.NumeroDeVarillas(b, armado.Longitudinal.Separacion, z.Recubrimiento);
        var asLong = nLong * armado.Longitudinal.Varilla.AreaCm2;
        r.Agregar(Revision.Minimo("Acero longitudinal por contracción y temperatura", Ntc + "13.8.2.1.1", asLong, 0.0018 * b * h, "cm²",
            $"{nLong}{armado.Longitudinal.Varilla.Nombre} en el ancho B = {b:0} cm; 0.0018·B·h"));
        r.Agregar(Revision.Maximo("Separación del acero longitudinal", Ntc + "6.6.7.5.2.1", armado.Longitudinal.Separacion, Math.Min(5 * h, 45), "cm",
            "el menor de 5h y 45 cm"));
        return r;
    }

    /// <summary>
    /// Propone el ancho, el espesor y el armado de una zapata corrida: B crece en pasos de 5 cm hasta
    /// que el terreno cumple, h hasta que cumple el concreto; las varillas son las de menos acero.
    /// </summary>
    public static (ZapataCorrida Zapata, ArmadoDeZapataCorrida Armado, ResultadoDeZapataCorrida Revision) Proponer(
        ZapataCorrida inicial, IReadOnlyList<CargaEnCimentacion> ultimas, TerrenoDeCimentacion terreno, CriteriosDeZapata? criterios = null,
        IReadOnlyList<VarillaCorrugada>? varillas = null)
    {
        var cr = criterios ?? new CriteriosDeZapata { DespreciarFactorDeTamano = true };
        var z = inicial;
        var lindero = inicial.DeLindero;
        var signo = Math.Sign(inicial.PosicionDelMuro);
        var lista = varillas ?? ParrillasDeCimentacion.VarillasUsuales;
        var prueba = new ArmadoDeZapataCorrida
        {
            Transversal = new ParrillaDeZapata(CatalogoVarillas.Numero(4), 20),
            Longitudinal = new ParrillaDeZapata(CatalogoVarillas.Numero(4), 20)
        };

        ZapataCorrida Con(double b, double h) => z with
        {
            Ancho = b,
            Espesor = h,
            PosicionDelMuro = lindero ? signo * ((b / 2) - (z.AnchoDelMuro / 2)) : z.PosicionDelMuro
        };

        var ancho = Math.Max(inicial.Ancho, inicial.AnchoDelMuro + 10);
        var espesor = Math.Max(inicial.Espesor, 15 + inicial.Recubrimiento + 1);
        espesor = Math.Ceiling(espesor / 5) * 5;
        ResultadoDeZapataCorrida? rev = null;
        ArmadoDeZapataCorrida armado = prueba;

        for (var vuelta = 0; vuelta < 60; vuelta++)
        {
            z = Con(ancho, espesor);
            var soloTerreno = Revisar(z, prueba, ultimas, terreno, cr);

            if (!soloTerreno.Revisiones.Where(x => x.Clausula.StartsWith("NTC-Cimentaciones", StringComparison.Ordinal)).All(x => x.Cumple) && ancho < 600)
            {
                ancho += 5;
                continue;
            }

            var mu = soloTerreno.Mu;
            var h = espesor;
            double? Req(VarillaCorrugada v)
            {
                var d = h - z.Recubrimiento - (v.DiametroCm / 2);
                var asf = Flexion.AceroRequerido(mu, SeccionDeViga.Rectangular(Metro, h), d, z.Concreto, z.Acero);
                return asf is null ? null : Math.Max(asf.Value, 0.0018 * Metro * h);
            }

            var trans = ElegirPorMetro(Req, Math.Min(3 * h, 45), lista) ?? prueba.Transversal;
            var nMin = 0.0018 * ancho * h;
            var longi = ParrillasDeCimentacion.Elegir(_ => nMin, ancho, z.Recubrimiento, Math.Min(5 * h, 45), new[] { CatalogoVarillas.Numero(3), CatalogoVarillas.Numero(4), CatalogoVarillas.Numero(5) })
                        ?? prueba.Longitudinal;
            ParrillaDeZapata? sup = null;

            if (soloTerreno.Revisiones.Any(x => x.Concepto.StartsWith("Momento negativo sin lecho superior", StringComparison.Ordinal) && !x.Cumple))
            {
                sup = trans;
            }

            armado = new ArmadoDeZapataCorrida { Transversal = trans, Longitudinal = longi, TransversalSuperior = sup };
            rev = Revisar(z, armado, ultimas, terreno, cr);

            if (rev.Fallas.All(x => x.Clausula.StartsWith("NTC-Cimentaciones", StringComparison.Ordinal)) || espesor >= 150)
            {
                break;
            }

            espesor += 5;
        }

        return (z, armado, rev ?? Revisar(z, armado, ultimas, terreno, cr));
    }

    /// <summary>La varilla y separación por metro de menos acero que da el requerido, con s entre 10 cm y el máximo.</summary>
    private static ParrillaDeZapata? ElegirPorMetro(Func<VarillaCorrugada, double?> requerido, double sMax, IReadOnlyList<VarillaCorrugada> varillas)
    {
        ParrillaDeZapata? mejor = null;
        var mejorArea = double.PositiveInfinity;

        foreach (var v in varillas)
        {
            var req = requerido(v);

            if (req is null)
            {
                continue;
            }

            for (var s = Math.Floor(sMax / ParrillasDeCimentacion.PasoDeSeparacion) * ParrillasDeCimentacion.PasoDeSeparacion; s >= ParrillasDeCimentacion.SeparacionMinima - 1e-9; s -= ParrillasDeCimentacion.PasoDeSeparacion)
            {
                var colocado = v.AreaCm2 * Metro / s;

                if (colocado + 1e-9 < req.Value)
                {
                    continue;
                }

                if (colocado < mejorArea - 1e-9)
                {
                    mejor = new ParrillaDeZapata(v, s);
                    mejorArea = colocado;
                }

                break;
            }
        }

        return mejor;
    }
}
