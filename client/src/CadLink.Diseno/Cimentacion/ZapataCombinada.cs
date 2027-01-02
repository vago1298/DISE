using CadLink.Diseno.Concreto;

namespace CadLink.Diseno.Cimentacion;

// ============================================================================
//  ZAPATA COMBINADA DE DOS (O MÁS) COLUMNAS ALINEADAS EN X (NTC-Concreto 2023, 9.4; NTC-Cim 3.4.2)
//
//  Una zapata rectangular rígida con varias columnas sobre el eje x. Para cada combinación:
//
//    - TERRENO, igual que en la aislada: la carga de todas las columnas, la zapata y el relleno, con
//      los momentos de cada columna (y su cortante por su brazo) y la excentricidad de cada carga
//      respecto al centro de la zapata, en el área efectiva (3.4.2.1, 3.4.2.3.7 a 3.4.2.3.9).
//    - PUNZONAMIENTO de cada columna con su propia carga y la reacción neta dentro de su sección
//      crítica (5.6, 6.7.4.4, 9.4.9), igual que en la aislada.
//    - DIRECCIÓN LONGITUDINAL: la zapata es una viga de ancho Ly. En cada sección x el momento y el
//      cortante salen del cuerpo libre a su izquierda: la reacción neta (presión menos el peso de la
//      zapata y del relleno, 9.4.7.6), las cargas de las columnas y sus momentos. Entre columnas el
//      momento suele ser negativo (tensión arriba): lleva parrilla superior. Se revisan la flexión
//      en las caras y entre columnas, el mínimo 0.0018·b·h de cada cara en tensión (6.7.6.1.1) y el
//      cortante a d de las caras (9.4.8.2).
//    - DIRECCIÓN TRANSVERSAL: bajo cada columna, una franja de ancho c + d (la columna más d/2 a cada
//      lado) toma la carga de la columna repartida uniforme en Ly y trabaja en voladizo desde la
//      cara (criterio usual de diseño de zapatas combinadas; la NTC no fija ese ancho). Fuera de
//      las franjas, el mínimo 0.0018·b·h.
//
//  Así no se repite el problema 7 de la revisión del original, que tomaba el momento total del
//  ancho con acero uniforme también en combinadas largas.
//
//  Adaptado de motor/cimentacion/verificacion.py (cuerpo libre de las cargas y la reacción, CortesRigido)
//  de STRUCTURAL DESIGN (© 2026 Luis Maldonado de la Torre, licencia MIT; ver AGRADECIMIENTOS.md).
//  Las ecuaciones son las de la NTC-Concreto 2023 y la NTC-Cimentaciones 2023.
// ============================================================================

/// <summary>Una columna sobre una zapata combinada: su sección, su posición respecto al centro de la zapata y sus cargas.</summary>
/// <param name="Nombre">«C-1».</param>
/// <param name="Seccion">La sección de la columna.</param>
/// <param name="PosicionX">Centro de la columna en x respecto al centro de la zapata, cm.</param>
/// <param name="Cargas">Sus combinaciones últimas, en el mismo orden que las de las demás columnas.</param>
public sealed record ColumnaDeZapataCombinada(string Nombre, ElementoSobreZapata Seccion, double PosicionX, IReadOnlyList<CargaEnCimentacion> Cargas)
{
    /// <summary>Centro de la columna en y, cm (0: sobre el eje de la zapata).</summary>
    public double PosicionY { get; init; }

    /// <summary>Altura, sobre la zapata, del punto donde se dan las fuerzas, cm.</summary>
    public double AlturaDeLasFuerzas { get; init; }
}

/// <summary>Una zapata combinada rectangular. Todo en cm.</summary>
public sealed record ZapataCombinada
{
    /// <summary>Como se llama.</summary>
    public string Nombre { get; init; } = "ZM-1";

    /// <summary>Largo en x (a lo largo del eje de columnas), cm.</summary>
    public required double Lx { get; init; }

    /// <summary>Ancho en y, cm.</summary>
    public required double Ly { get; init; }

    /// <summary>Espesor, cm.</summary>
    public required double Espesor { get; init; }

    /// <summary>Profundidad de desplante, cm.</summary>
    public required double Desplante { get; init; }

    /// <summary>Las columnas.</summary>
    public required IReadOnlyList<ColumnaDeZapataCombinada> Columnas { get; init; }

    /// <summary>El concreto.</summary>
    public required MaterialConcreto Concreto { get; init; }

    /// <summary>El acero.</summary>
    public MaterialAcero Acero { get; init; } = new();

    /// <summary>Recubrimiento libre, cm.</summary>
    public double Recubrimiento { get; init; } = 7.5;
}

/// <summary>El armado de una zapata combinada.</summary>
public sealed record ArmadoDeZapataCombinada
{
    /// <summary>Varillas longitudinales (paralelas a x) del lecho inferior, en el ancho Ly.</summary>
    public required ParrillaDeZapata InferiorLongitudinal { get; init; }

    /// <summary>Varillas longitudinales del lecho superior.</summary>
    public ParrillaDeZapata? SuperiorLongitudinal { get; init; }

    /// <summary>Varillas transversales (paralelas a y) del lecho inferior fuera de las franjas de columna.</summary>
    public required ParrillaDeZapata InferiorTransversal { get; init; }

    /// <summary>Varillas transversales en la franja de ancho c + d bajo cada columna.</summary>
    public required ParrillaDeZapata FranjaTransversal { get; init; }
}

/// <summary>Lo que se revisó de una zapata combinada.</summary>
public sealed class ResultadoDeZapataCombinada : ResultadoDeRevision
{
    /// <summary>Las presiones de cada combinación.</summary>
    public List<PresionEnCombinacion> Presiones { get; } = new();

    /// <summary>El punzonamiento que rige en cada columna.</summary>
    public List<RevisionDePunzonamiento> Punzonamientos { get; } = new();

    /// <summary>Las estaciones del diagrama longitudinal, cm.</summary>
    public List<double> Estaciones { get; } = new();

    /// <summary>La envolvente de momento positivo (tensión abajo) en cada estación, kg-cm.</summary>
    public List<double> MomentoMaximo { get; } = new();

    /// <summary>La envolvente de momento negativo (tensión arriba, con signo) en cada estación, kg-cm.</summary>
    public List<double> MomentoMinimo { get; } = new();

    /// <summary>Mu positivo longitudinal que rige, kg-cm.</summary>
    public double MuPositivo { get; set; }

    /// <summary>Mu negativo longitudinal que rige (valor absoluto), kg-cm.</summary>
    public double MuNegativo { get; set; }

    /// <summary>Mu transversal en la franja que rige, kg-cm.</summary>
    public double MuTransversal { get; set; }

    /// <summary>
    /// El cortante y el momento del cuerpo libre en el extremo derecho de la zapata (x = Lx/2), por
    /// combinación: la comprobación de los diagramas, que deben cerrar en cero porque la reacción
    /// equilibra las cargas.
    /// </summary>
    public List<CierreDelCuerpoLibre> Cierres { get; } = new();
}

/// <summary>V y M en el extremo derecho de una zapata combinada para una combinación, kg y kg-cm (deben ser cero).</summary>
public sealed record CierreDelCuerpoLibre(string Combinacion, double Cortante, double Momento);

/// <summary>La revisión de zapatas combinadas.</summary>
public static class RevisionDeZapataCombinada
{
    private const string Ntc = "NTC-Concreto 2023, ";

    private const string NtcCim = "NTC-Cimentaciones 2023, ";

    /// <summary>Revisa la zapata combinada con su armado.</summary>
    public static ResultadoDeZapataCombinada Revisar(
        ZapataCombinada z, ArmadoDeZapataCombinada armado, TerrenoDeCimentacion terreno, CriteriosDeZapata? criterios = null)
    {
        var cr = criterios ?? new CriteriosDeZapata();
        var c = z.Concreto;
        var a = z.Acero;
        var h = z.Espesor;
        var r = new ResultadoDeZapataCombinada();
        var n = z.Columnas.Count == 0 ? 0 : z.Columnas.Min(col => col.Cargas.Count);
        var gc = cr.PesoDelConcreto / 1e6;
        var gr = cr.PesoDelRelleno / 1e6;
        var area = z.Lx * z.Ly;
        var areaCol = z.Columnas.Sum(col => col.Seccion.Area);
        var relleno = Math.Max(0, z.Desplante - h);
        var zapata = PoligonosConvexos.Rectangulo(-z.Lx / 2, -z.Ly / 2, z.Lx / 2, z.Ly / 2);

        // Peraltes: longitudinales abajo (rigen en una combinada), transversales encima.
        var dl = h - z.Recubrimiento - (armado.InferiorLongitudinal.Varilla.DiametroCm / 2);
        var dt = h - z.Recubrimiento - armado.InferiorLongitudinal.Varilla.DiametroCm - (armado.FranjaTransversal.Varilla.DiametroCm / 2);

        r.Agregar(Revision.Minimo("Resistencia del concreto de la cimentación", Ntc + "9.2.1.3 y tabla 2.2.6.3", c.Fc, 250, "kg/cm²"));
        r.Agregar(Revision.Minimo("Recubrimiento libre", Ntc + "9.2.2.2 (tabla 9.2.2.2)", z.Recubrimiento, 7.5, "cm"));
        r.Agregar(Revision.Minimo("Peralte efectivo de la zapata", Ntc + "9.4.6.1", Math.Min(dl, dt), 15.0, "cm"));

        // EL RELLENO NO ESTÁ ENCIMA DE LAS COLUMNAS: ΣQ·FC lo cuenta en A − ΣAc y el cuerpo libre resta
        // w = FC·γc·h + γr·(Df − h) en toda el área, así que cada columna entra con su carga menos el
        // relleno que desplaza su huella, P − Δ con Δ = γr·(Df − h)·Ac: en la excentricidad, en los
        // diagramas y en el punzonamiento. Antes w restaba también el relleno sobre las columnas y el
        // cuerpo libre no cerraba: en el extremo derecho quedaban V = −γr·(Df − h)·ΣAc y M = V·L/2
        // (−0.29 t y −0.74 t·m en el ejemplo de la hoja ZAPATA COMBINADA); ahora V = M = 0.
        var factorHueco = areaCol > area && areaCol > 0 ? area / areaCol : 1.0;
        var huecos = z.Columnas.Select(col => gr * relleno * col.Seccion.Area * factorHueco).ToList();

        // Las combinaciones con equilibrio, con su índice en las cargas de las columnas (las que no
        // tienen equilibrio no entran, y sin el índice los diagramas tomarían las cargas de otra).
        var estados = new List<(string Nombre, bool Sismo, PresionDeContacto Diseno, double W, int K)>();
        Revision? peorCarga = null;

        for (var k = 0; k < n; k++)
        {
            var cargas = z.Columnas.Select(col => col.Cargas[k]).ToList();
            var nombre = cargas[0].Nombre;
            var sismo = cargas.Any(q => q.ConSismo);
            var fc = cargas.Max(q => q.FactorDePermanentes);
            var total = cargas.Sum(q => q.P) + (fc * gc * h * area) + (gr * relleno * Math.Max(0, area - areaCol));
            var mx = z.Columnas.Select((col, i) => cargas[i].Mx + (cargas[i].Vy * (h + col.AlturaDeLasFuerzas)) + ((cargas[i].P - huecos[i]) * col.PosicionY)).Sum();
            var my = z.Columnas.Select((col, i) => cargas[i].My + (cargas[i].Vx * (h + col.AlturaDeLasFuerzas)) + ((cargas[i].P - huecos[i]) * col.PosicionX)).Sum();
            var ex = total > 0 ? my / total : 0;
            var ey = total > 0 ? mx / total : 0;
            var bp = z.Lx - (2 * Math.Abs(ex));
            var lp = z.Ly - (2 * Math.Abs(ey));
            var hay = total > 0 && bp > 0 && lp > 0;
            var hh = Math.Sqrt(Math.Pow(cargas.Sum(q => q.Vx), 2) + Math.Pow(cargas.Sum(q => q.Vy), 2));
            var res = hay ? terreno.Resistencia(new CasoDeCapacidad(bp, lp, z.Desplante, total > 0 ? hh / total : 0, false), cr.Colindancia ?? false) : null;
            var rigida = PresionDeContacto.Lineal(z.Lx, z.Ly, total, ex, ey);

            r.Presiones.Add(new PresionEnCombinacion
            {
                Combinacion = nombre,
                CargaTotal = total,
                Ex = ex,
                Ey = ey,
                AnchoEfectivoX = bp,
                AnchoEfectivoY = lp,
                PresionEfectiva = hay ? total / (bp * lp) : double.PositiveInfinity,
                Resistencia = res,
                PresionMaximaLineal = rigida.HayEquilibrio ? rigida.Maxima : double.PositiveInfinity,
                PresionMinimaLineal = rigida.HayEquilibrio ? rigida.Minima : 0,
                FraccionEnContacto = rigida.HayEquilibrio ? rigida.FraccionEnContacto : 0,
                HayEquilibrio = hay
            });

            if (!hay)
            {
                r.Agregar(Revision.Minimo("Equilibrio de la zapata con el suelo (resultante dentro de la zapata)", NtcCim + "3.4.2.3.7", 0, 1, "",
                    $"{nombre}: la resultante cae fuera de la zapata (1 = hay equilibrio)"));
                continue;
            }

            if (res is not null)
            {
                var rev = Revision.Resistencia("Capacidad de carga del terreno, ΣQ·FC/A' < r", NtcCim + "3.4.2.1 y 3.4.2.3.7 a 3.4.2.3.9",
                    total / (bp * lp), res.R, "kg/cm²", $"{nombre}: ΣQFc = {total:0} kg en A' = {bp:0.#} × {lp:0.#} cm; {res.Ecuacion}");

                if (peorCarga is null || rev.Indice > peorCarga.Indice)
                {
                    peorCarga = rev;
                }
            }

            var w = (fc * gc * h) + (gr * relleno);
            var diseno = PresionDeContacto.Calcular(cr.Distribucion, z.Lx, z.Ly, total, ex, ey);
            estados.Add((nombre, sismo, diseno, w, k));

            // Punzonamiento de cada columna con su carga.
            for (var i = 0; i < z.Columnas.Count; i++)
            {
                var col = z.Columnas[i];
                var q = cargas[i];
                var huella = col.Seccion.Huella(col.PosicionX, col.PosicionY);
                var brazo = col.AlturaDeLasFuerzas;

                foreach (var s in CortanteEnDosDirecciones.Secciones(huella, zapata, (dl + dt) / 2))
                {
                    var p = CortanteEnDosDirecciones.Revisar(s, nombre, diseno, w, q.P - huecos[i], col.PosicionX, col.PosicionY,
                        q.Mx + (q.Vy * brazo), q.My + (q.Vx * brazo), c, q.ConSismo, huella.Beta, cr.DespreciarFactorDeTamano);

                    if (r.Punzonamientos.Count <= i)
                    {
                        r.Punzonamientos.Add(p);
                    }
                    else if (p.EsfuerzoMaximo / p.Resistencia > r.Punzonamientos[i].EsfuerzoMaximo / r.Punzonamientos[i].Resistencia)
                    {
                        r.Punzonamientos[i] = p;
                    }
                }
            }
        }

        if (peorCarga is not null)
        {
            r.Agregar(peorCarga);
        }

        for (var i = 0; i < r.Punzonamientos.Count; i++)
        {
            var p = r.Punzonamientos[i];
            r.Agregar(Revision.Resistencia($"Cortante en dos direcciones de {z.Columnas[i].Nombre}", Ntc + "5.6.2.1.1, 6.7.4.4.2 y 9.4.9",
                p.EsfuerzoMaximo, p.Resistencia, "kg/cm²",
                $"{p.Combinacion}, sección {p.Seccion.Descripcion}: Vu = {p.Vu:0} kg, bo = {p.Seccion.Bo:0.0} cm, αs = {p.Seccion.AlfaS:0}, FR = {p.FR:0.00}"));
        }

        if (estados.Count == 0)
        {
            return r;
        }

        // Diagramas longitudinales por cuerpo libre a la izquierda de cada estación.
        var caras = z.Columnas.SelectMany(col =>
        {
            var (hx, _) = col.Seccion.DistanciaASeccionCritica();
            return new[] { col.PosicionX - hx, col.PosicionX + hx };
        }).ToList();
        var estaciones = new SortedSet<double>(caras);

        for (var x = -z.Lx / 2; x <= z.Lx / 2 + 1e-9; x += 2.5)
        {
            estaciones.Add(Math.Round(x, 6));
        }

        bool DentroDeColumna(double x) => z.Columnas.Any(col =>
        {
            var (hx, _) = col.Seccion.DistanciaASeccionCritica();
            return x > col.PosicionX - hx + 1e-6 && x < col.PosicionX + hx - 1e-6;
        });

        double muMax = 0, muMin = 0;
        string cMax = "", cMin = "";

        foreach (var x in estaciones.Where(x => x > -z.Lx / 2 + 1e-6 && x < z.Lx / 2 - 1e-6 && !DentroDeColumna(x)))
        {
            var envMax = double.NegativeInfinity;
            var envMin = double.PositiveInfinity;

            for (var k = 0; k < estados.Count; k++)
            {
                var m = MomentoLongitudinal(z, estados[k].Diseno, estados[k].W, huecos, estados[k].K, x);
                envMax = Math.Max(envMax, m);
                envMin = Math.Min(envMin, m);

                if (m > muMax)
                {
                    (muMax, cMax) = (m, estados[k].Nombre);
                }

                if (m < muMin)
                {
                    (muMin, cMin) = (m, estados[k].Nombre);
                }
            }

            r.Estaciones.Add(x);
            r.MomentoMaximo.Add(envMax);
            r.MomentoMinimo.Add(envMin);
        }

        r.MuPositivo = muMax;
        r.MuNegativo = -muMin;

        for (var k = 0; k < estados.Count; k++)
        {
            r.Cierres.Add(new CierreDelCuerpoLibre(estados[k].Nombre,
                CortanteLongitudinal(z, estados[k].Diseno, estados[k].W, huecos, estados[k].K, z.Lx / 2),
                MomentoLongitudinal(z, estados[k].Diseno, estados[k].W, huecos, estados[k].K, z.Lx / 2)));
        }

        // Flexión longitudinal.
        var seccion = SeccionDeViga.Rectangular(z.Ly, h);
        var asInf = ParrillasDeCimentacion.AceroColocado(armado.InferiorLongitudinal, z.Ly, z.Recubrimiento);
        var resInf = Flexion.Resistencia(seccion, new[] { new CapaDeAcero(asInf, dl) }, c, a);
        var asMin = 0.0018 * z.Ly * h;
        var sMax = Math.Min(2 * h, 45.0);
        r.Agregar(Revision.Resistencia("Flexión longitudinal, lecho inferior", Ntc + "9.4.7.2, 9.4.7.6 y 5.2", muMax, resInf.MR, "kg-cm",
            $"{(cMax.Length > 0 ? cMax : "sin momento positivo")}: {armado.InferiorLongitudinal.Texto} en {z.Ly:0} cm, d = {dl:0.0} cm"));
        r.Agregar(Revision.Minimo("Acero mínimo longitudinal inferior", Ntc + "6.7.6.1.1", asInf, asMin, "cm²", "0.0018·b·h"));
        r.Agregar(Revision.Maximo("Separación de las varillas longitudinales inferiores", Ntc + "6.7.7.2.2", armado.InferiorLongitudinal.Separacion, sMax, "cm"));
        r.Agregar(Revision.Minimo("Sección controlada por tensión, lecho inferior", Ntc + "6.7.3.3.1", resInf.Et, a.Ety + 0.003, ""));

        var hs = Math.Max(0, h - 5);
        var mSimple = FactoresDeResistencia.ConcretoSimple * 1.33 * c.Lambda * Math.Sqrt(c.Fc) * z.Ly * hs * hs / 6;

        if (-muMin > 1e-6)
        {
            if (armado.SuperiorLongitudinal is null)
            {
                r.Agregar(Revision.Resistencia("Flexión longitudinal negativa sin lecho superior (concreto simple)", Ntc + "12.1.2 y 12.5.2.1", -muMin, mSimple, "kg-cm",
                    $"{cMin}: MR = 0.60·1.33√f'c·b(h − 5)²/6; una zapata combinada con tensión arriba debe llevar lecho superior"));
            }
            else
            {
                var ds = h - z.Recubrimiento - (armado.SuperiorLongitudinal.Varilla.DiametroCm / 2);
                var asSup = ParrillasDeCimentacion.AceroColocado(armado.SuperiorLongitudinal, z.Ly, z.Recubrimiento);
                var resSup = Flexion.Resistencia(seccion, new[] { new CapaDeAcero(asSup, ds) }, c, a);
                r.Agregar(Revision.Resistencia("Flexión longitudinal, lecho superior", Ntc + "9.4.7.2 y 5.2", -muMin, resSup.MR, "kg-cm",
                    $"{cMin}: {armado.SuperiorLongitudinal.Texto}, d = {ds:0.0} cm"));
                r.Agregar(Revision.Minimo("Acero mínimo longitudinal superior", Ntc + "6.7.6.1.1", asSup, asMin, "cm²", "0.0018·b·h cerca de la cara en tensión"));
                r.Agregar(Revision.Maximo("Separación de las varillas longitudinales superiores", Ntc + "6.7.7.2.2", armado.SuperiorLongitudinal.Separacion, sMax, "cm"));
            }
        }

        // Cortante longitudinal a d de las caras.
        var vc = RevisionDeZapataAislada.CortanteSinRefuerzo(c, z.Ly, dl, asInf / (z.Ly * dl), cr.DespreciarFactorDeTamano);
        double vu = 0;
        var cV = "";

        // A d de cada cara, hacia afuera de la columna (la cara izquierda hacia −x, la derecha hacia +x).
        var criticas = z.Columnas.SelectMany(col =>
        {
            var (hx, _) = col.Seccion.DistanciaASeccionCritica();
            return new[] { col.PosicionX - hx - dl, col.PosicionX + hx + dl };
        });

        foreach (var x in criticas)
        {
            if (x <= -z.Lx / 2 + 1e-6 || x >= z.Lx / 2 - 1e-6 || DentroDeColumna(x))
            {
                continue;
            }

            for (var k = 0; k < estados.Count; k++)
            {
                var v = Math.Abs(CortanteLongitudinal(z, estados[k].Diseno, estados[k].W, huecos, estados[k].K, x));

                if (v > vu)
                {
                    (vu, cV) = (v, estados[k].Nombre);
                }
            }
        }

        r.Agregar(Revision.Resistencia("Cortante longitudinal a d de las caras de las columnas", Ntc + "9.4.8.2 y 5.5.3.2.1", vu, vc.VcR, "kg",
            $"{cV}: b = {z.Ly:0} cm, d = {dl:0.0} cm; {vc.Ecuacion}"));

        // Transversal: franja de ancho c + d bajo cada columna con la carga de la columna repartida en Ly.
        // Se revisa la franja de cada columna: cada una tiene su ancho, su carga y su volado, y la de
        // menos momento puede tener más D/C si su franja es más angosta (antes solo se revisaba la de
        // mayor momento).
        double muT = 0;
        var paso = armado.FranjaTransversal;

        foreach (var col in z.Columnas)
        {
            var (_, hy) = col.Seccion.DistanciaASeccionCritica();
            var (hx, _) = col.Seccion.MedioAnchoDeCaja();
            var bt = Math.Min(z.Lx, (2 * hx) + dt);
            var volado = Math.Max((z.Ly / 2) - (col.PosicionY + hy), (col.PosicionY - hy) + (z.Ly / 2));
            double muCol = 0;
            var cCol = "";

            for (var k = 0; k < estados.Count; k++)
            {
                var p = col.Cargas[estados[k].K].P;
                var m = p / z.Ly * volado * volado / 2;

                if (m > muCol)
                {
                    (muCol, cCol) = (m, estados[k].Nombre);
                }
            }

            muT = Math.Max(muT, muCol);

            if (bt <= 0)
            {
                continue;
            }

            var nF = (int)Math.Floor((bt / paso.Separacion) + 1e-9) + 1;
            var asF = nF * paso.Varilla.AreaCm2;
            var resF = Flexion.Resistencia(SeccionDeViga.Rectangular(bt, h), new[] { new CapaDeAcero(asF, dt) }, c, a);
            r.Agregar(Revision.Resistencia($"Flexión transversal en la franja bajo {col.Nombre} (ancho c + d)", Ntc + "9.4.7.2 y 5.2", muCol, resF.MR, "kg-cm",
                $"{(cCol.Length > 0 ? cCol : "sin carga")}: P/Ly repartida en el voladizo desde la cara; {nF}{paso.Varilla.Nombre} en {bt:0} cm (criterio de franja c + d)"));
            r.Agregar(Revision.Minimo($"Acero mínimo en la franja transversal de {col.Nombre}", Ntc + "6.7.6.1.1", asF, 0.0018 * bt * h, "cm²"));
        }

        r.MuTransversal = muT;

        var asT = armado.InferiorTransversal.Varilla.AreaCm2 / armado.InferiorTransversal.Separacion;
        r.Agregar(Revision.Minimo("Acero transversal fuera de las franjas, por cm", Ntc + "6.7.6.1.1 y 13.8.2.1.1", asT, 0.0018 * h, "cm²/cm"));
        r.Agregar(Revision.Maximo("Separación de las varillas transversales", Ntc + "6.7.7.2.2", Math.Max(armado.InferiorTransversal.Separacion, armado.FranjaTransversal.Separacion), sMax, "cm"));
        return r;
    }

    /// <summary>
    /// M(x) por el cuerpo libre a la izquierda de x: reacción neta, cargas y momentos de las columnas
    /// a la izquierda. Positivo con tensión abajo.
    /// </summary>
    /// <param name="huecos">El relleno que desplaza la huella de cada columna, kg: la columna entra con P − Δ.</param>
    private static double MomentoLongitudinal(ZapataCombinada z, PresionDeContacto p, double w, IReadOnlyList<double> huecos, int k, double x)
    {
        var izquierda = PoligonosConvexos.Rectangulo(-z.Lx / 2, -z.Ly / 2, x, z.Ly / 2);
        var integral = p.Integrar(izquierda, x);
        var m = PoligonosConvexos.Momentos(izquierda);

        // ∫(q − w)(x − x') dA = −∫(q − w)(x' − x) dA.
        var reaccion = -(integral.MomentoEnX - (w * (m.Sx - (x * m.A))));

        for (var i = 0; i < z.Columnas.Count; i++)
        {
            var col = z.Columnas[i];

            if (col.PosicionX >= x)
            {
                continue;
            }

            var q = col.Cargas[k];
            reaccion -= (q.P - huecos[i]) * (x - col.PosicionX);
            reaccion += q.My + (q.Vx * (z.Espesor + col.AlturaDeLasFuerzas));
        }

        return reaccion;
    }

    /// <summary>V(x) del cuerpo libre a la izquierda de x: reacción neta menos las cargas netas (P − Δ) de las columnas a la izquierda.</summary>
    private static double CortanteLongitudinal(ZapataCombinada z, PresionDeContacto p, double w, IReadOnlyList<double> huecos, int k, double x)
    {
        var izquierda = PoligonosConvexos.Rectangulo(-z.Lx / 2, -z.Ly / 2, x, z.Ly / 2);
        var v = p.Integrar(izquierda).Fuerza - (w * PoligonosConvexos.Area(izquierda));
        return v - z.Columnas.Select((col, i) => col.PosicionX < x ? col.Cargas[k].P - huecos[i] : 0).Sum();
    }

}
