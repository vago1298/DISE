namespace CadLink.Diseno.Concreto.Losas;

// ============================================================================
//  LOSA NERVADA (ENCASETONADA) EN DOS DIRECCIONES SIN CAPITEL (NTC-Concreto 2023, 6.7.2.6 y 6.7.8) (RONDA 27)
//
//  El mismo cálculo que el libro del usuario «LOSA NERVADA 2D SIN CAPITEL - NTC 2023.xlsx», renglón por renglón, para
//  diseñar de una vez los tableros que se leen de ETABS o SAP2000 (el libro diseña uno a la vez). Lo que el libro
//  es, se respeta: sus fórmulas, sus tablas (diámetros y áreas de las varillas de su hoja TABLAS, las fracciones del
//  método directo y las cargas) y sus D/C. Las pruebas comparan cada resultado con el que guardó Excel en el libro.
//
//    GEOMETRIA: espesor equivalente por peso teq = t + (2·s·bw − bw²)(h − t)/s², la inercia del módulo T y el espesor
//      macizo de igual inercia; la zona maciza (≥ 2.5h, 6.7.2.6.3.1); los requisitos de 6.7.2.6.3 y 6.7.8.1 (bw ≥ 10,
//      nervaduras de eje ≥ 25 y adyacentes ≥ 20, profundidad ≤ 3.5bw, separación libre ≤ 80 cm y ≤ l/6, firme, seis
//      hileras de casetones); el espesor mínimo de la tabla 6.7.3.1.1 (Ln/30 o Ln/33, ≥ 13 cm) con el espesor de igual
//      inercia (si no cumple, «revisar»: se calculan las flechas); las cargas y la aplicabilidad del método directo.
//    FLEXION: Mo = wu·l2·Ln²/8 por dirección, las fracciones de la hoja TABLAS y el reparto a franjas (75 % / 25 % del
//      negativo, 60 % / 40 % del positivo, 6.7.2.6.4.2); cada nervadura de franja de columna y central (negativo como
//      rectángulo bw, positivo como T con el firme), y el negativo al paño de la columna en la zona maciza; integridad
//      y firme.
//    CORTANTE: punzonamiento a d/2 del paño de la columna y a d/2 del borde de la zona maciza con el momento transmitido
//      (γv·Msc·c/Jc), el acero concentrado sobre la columna (γf·Msc), el cortante en las nervaduras y la carga
//      concentrada sobre el firme.
//
//  Lo que el libro tiene distinto de la NTC o de lo usual se dice en docs/losas-desde-etabs.md (comparación); aquí no
//  se corrige, para que el lote dé lo mismo que el libro.
//
//  Escrito desde cero para CadLink a partir de las fórmulas del libro.
// ============================================================================

/// <summary>Dónde está el tablero en la losa: el tipo de la hoja GEOMETRIA (C7).</summary>
public enum TipoDeTableroNervado
{
    Interior,
    DeBorde,
    DeEsquina
}

/// <summary>Los datos de un tablero de losa nervada, como en el libro (cm, m, kg).</summary>
public sealed record TableroNervado
{
    public string Nombre { get; init; } = "T-1";

    // DATOS
    public double Fc { get; init; } = 250;

    public bool Clase2 { get; init; }

    public bool Caliza { get; init; }

    public double Fy { get; init; } = 4200;

    public double Es { get; init; } = 2_000_000;

    public double PesoDelConcreto { get; init; } = 2400;

    public double FactorCM { get; init; } = 1.3;

    public double FactorCV { get; init; } = 1.5;

    public double FRFlexion { get; init; } = 0.9;

    public double FRCortante { get; init; } = 0.75;

    public double FRPunzonamiento { get; init; } = 0.65;

    public double Lambda { get; init; } = 1;

    public double Recubrimiento { get; init; } = 2;

    // GEOMETRIA
    public TipoDeTableroNervado Tipo { get; init; } = TipoDeTableroNervado.Interior;

    public bool VigasDeBorde { get; init; }

    /// <summary>Claro entre ejes en X, l1, m (el claro extremo de un tablero de borde va en X).</summary>
    public double L1 { get; init; } = 9.48;

    /// <summary>Claro entre ejes en Y, l2, m.</summary>
    public double L2 { get; init; } = 12.2;

    public double C1 { get; init; } = 20;

    public double C2 { get; init; } = 20;

    public int ClarosContinuos { get; init; } = 3;

    public double DiferenciaDeClaros { get; init; }

    public double Peralte { get; init; } = 30;

    public double Firme { get; init; } = 6;

    public double AnchoNervadura { get; init; } = 12.5;

    public double AnchoNervaduraEje { get; init; } = 25;

    public double AnchoNervaduraAdyacente { get; init; } = 20;

    public double Separacion { get; init; } = 62.5;

    public bool RellenoEstructural { get; init; }

    public double PesoCaseton { get; init; } = 2;

    public double ZonaMaciza { get; init; } = 180;

    /// <summary>Carga muerta sin el peso propio (acabados, plafón, muros divisorios y la adicional), kg/m².</summary>
    public double CargaMuerta { get; init; } = 390;

    public double CargaViva { get; init; } = 250;

    // FLEXION: varillas (#) y cuántas por nervadura en cada sección.
    public double VarillaInferiorX { get; init; } = 5;

    public double VarillaInferiorY { get; init; } = 5;

    public double VarillaSuperiorX { get; init; } = 5;

    public double VarillaSuperiorY { get; init; } = 5;

    public int NColumnaNegX { get; init; } = 2;

    public int NColumnaPosX { get; init; } = 2;

    public int NCentralNegX { get; init; } = 2;

    public int NCentralPosX { get; init; } = 2;

    public int NMacizaX { get; init; } = 14;

    public int NColumnaNegY { get; init; } = 2;

    public int NColumnaPosY { get; init; } = 2;

    public int NCentralNegY { get; init; } = 1;

    public int NCentralPosY { get; init; } = 2;

    public int NMacizaY { get; init; } = 14;

    /// <summary>Acero de la malla del firme, cm²/m (6x6-6/6 = 1.23).</summary>
    public double MallaDelFirme { get; init; } = 1.23;

    // CORTANTE
    /// <summary>Msc de ETABS o SAP2000, kg-m (0: el estimado del método directo).</summary>
    public double MomentoTransmitido { get; init; }

    public double CargaConcentrada { get; init; } = 1000;
}

/// <summary>Un resultado del libro: el renglón de RESUMEN con su D/C.</summary>
/// <param name="Hoja">La hoja del libro.</param>
/// <param name="Concepto">La revisión.</param>
/// <param name="Referencia">La referencia de la NTC.</param>
/// <param name="DC">La D/C (99 si la sección no resiste).</param>
/// <param name="Revisar">No es NO CUMPLE sino «REVISAR» (el espesor mínimo: rigen las flechas).</param>
public sealed record RevisionNervada(string Hoja, string Concepto, string Referencia, double DC, bool Revisar = false)
{
    public bool Cumple => DC <= 1 + 1e-9;

    public string Estado => Cumple ? "CUMPLE" : Revisar ? "REVISAR" : "NO CUMPLE";
}

/// <summary>Lo que sale del tablero nervado (los valores intermedios con el nombre de su celda del libro).</summary>
public sealed class ResultadoDeLosaNervada
{
    public List<RevisionNervada> Revisiones { get; } = new();

    /// <summary>Los valores intermedios por su celda del libro («GEOMETRIA!C28», «FLEXION!C23»...).</summary>
    public Dictionary<string, double> Valores { get; } = new(StringComparer.Ordinal);

    public List<string> Avisos { get; } = new();

    /// <summary>Cumple todo lo que no es «revisar».</summary>
    public bool Cumple => Revisiones.Where(r => !r.Revisar).All(r => r.Cumple);

    /// <summary>El espesor no exime de calcular flechas (tabla 6.7.3.1.1).</summary>
    public bool RequiereFlecha => Revisiones.Any(r => r.Revisar && !r.Cumple);

    public RevisionNervada? Gobierna => Revisiones.Where(r => !r.Revisar).MaxBy(r => r.DC);

    public double V(string celda) => Valores.TryGetValue(celda, out var v) ? v : double.NaN;
}

/// <summary>El cálculo del libro de losa nervada sin capitel.</summary>
public static class DisenoDeLosaNervada
{
    private static readonly (double N, double Db, double Area)[] Varillas =
    {
        (3, 0.95, 0.71), (4, 1.27, 1.27), (5, 1.59, 1.99), (6, 1.9, 2.87), (8, 2.54, 5.07),
    };

    /// <summary>Las varillas de la hoja TABLAS del libro.</summary>
    public static IReadOnlyList<double> NumerosDeVarilla => Varillas.Select(v => v.N).ToList();

    private static (double Db, double Area) Var(double n) =>
        Varillas.FirstOrDefault(v => Math.Abs(v.N - n) < 1e-9) is { Db: > 0 } x ? (x.Db, x.Area) : (new VarillaCorrugada(n).DiametroCm, new VarillaCorrugada(n).AreaCm2);

    /// <summary>Las fracciones de Mo del método directo (TABLAS C32:E34): M− exterior, M+ y M− interior.</summary>
    private static (double Ext, double Pos, double Int) Fracciones(string claro) => claro switch
    {
        "Interior" => (0.65, 0.35, 0.65),
        "Extremo sin viga de borde" => (0.26, 0.52, 0.70),
        _ => (0.30, 0.50, 0.70),
    };

    public static ResultadoDeLosaNervada Revisar(TableroNervado t)
    {
        ArgumentNullException.ThrowIfNull(t);
        var r = new ResultadoDeLosaNervada();
        void Pon(string k, double v) => r.Valores[k] = v;
        void Rev(string hoja, string concepto, string refe, double dc, bool revisar = false) => r.Revisiones.Add(new RevisionNervada(hoja, concepto, refe, dc, revisar));

        // ---- DATOS
        var fpc = 0.85 * t.Fc;
        var beta1 = t.Fc <= 300 ? 0.85 : Math.Max(1.05 - (t.Fc / 1400), 0.65);
        var fcOk = t.Clase2 ? t.Fc >= 200 && t.Fc <= 350 : t.Fc >= 250 && t.Fc < 400;
        Pon("DATOS!C19", fpc);
        Pon("DATOS!C20", beta1);
        Pon("DATOS!C21", (t.Clase2 ? 8000 : t.Caliza ? 14000 : 11000) * Math.Sqrt(t.Fc));
        Rev("DATOS", "f'c dentro del rango de la clase elegida", "Tabla 2.2.1", fcOk ? 0 : 2);

        // ---- GEOMETRIA
        var (h, tf, bw, s) = (t.Peralte, t.Firme, t.AnchoNervadura, t.Separacion);
        var sl = s - bw;
        var hn = h - tf;
        var teq = tf + (((2 * s * bw) - (bw * bw)) * hn / (s * s));
        var ybar = ((s * tf * tf / 2) + (bw * hn * (tf + (hn / 2)))) / ((s * tf) + (bw * hn));
        var inercia = (s * tf * tf * tf / 12) + (s * tf * Math.Pow(ybar - (tf / 2), 2)) + (bw * hn * hn * hn / 12) + (bw * hn * Math.Pow(tf + (hn / 2) - ybar, 2));
        var hI = Math.Cbrt(12 * inercia / s);
        Pon("GEOMETRIA!C26", sl);
        Pon("GEOMETRIA!C27", hn);
        Pon("GEOMETRIA!C28", teq);
        Pon("GEOMETRIA!C29", ybar);
        Pon("GEOMETRIA!C30", inercia);
        Pon("GEOMETRIA!C31", hI);

        var eMin = 2.5 * h;
        Rev("GEOMETRIA", "Zona maciza ≥ 2.5h", "6.7.2.6.3.1", Cociente(eMin, t.ZonaMaciza));
        var bm1 = t.C1 + (2 * t.ZonaMaciza);
        var bm2 = t.C2 + (2 * t.ZonaMaciza);
        Pon("GEOMETRIA!C38", bm1);
        Pon("GEOMETRIA!C39", bm2);
        Rev("GEOMETRIA", "Nervaduras típicas bw ≥ 10 cm", "6.7.8.1.2 y 6.7.2.6.3.2", Cociente(10, bw));
        Rev("GEOMETRIA", "Nervadura sobre ejes ≥ 25 cm y adyacentes ≥ 20 cm", "6.7.2.6.3.2",
            Math.Max(Cociente(25, t.AnchoNervaduraEje), Cociente(20, t.AnchoNervaduraAdyacente)));
        Rev("GEOMETRIA", "Profundidad de nervadura ≤ 3.5·bw", "6.7.8.1.3 (interpretado como en ACI 318)", Cociente(hn, 3.5 * bw));
        var lMin = Math.Min(t.L1, t.L2);
        Rev("GEOMETRIA", "Separación libre ≤ 80 cm y ≤ l/6", "6.7.8.1.4", Math.Max(sl / 80, Cociente(sl, lMin * 100 / 6)));
        var tMin = Math.Max(5, t.RellenoEstructural ? Math.Max(sl / 15, 4) : Math.Max(sl / 13, 5));
        Pon("GEOMETRIA!C47", tMin);
        Rev("GEOMETRIA", "Espesor del firme", "6.7.8.2.1.1, 6.7.8.3.1 y 6.7.2.6.3.3", Cociente(tMin, tf));
        Rev("GEOMETRIA", "Al menos 6 hileras de casetones por entre-eje en cada dirección", "6.7.2.6.3.4", Cociente(6, lMin * 100 / s));

        var lnMayor = Math.Max((t.L1 * 100) - t.C1, (t.L2 * 100) - t.C2);
        var denominador = t.Tipo != TipoDeTableroNervado.Interior && !t.VigasDeBorde ? 30 : 33;
        var hMin = Math.Max(lnMayor / denominador * (t.Fy == 4200 ? 1 : 1 + ((t.Fy - 4200) / (5600 - 4200) * 0.1)), 13);
        Pon("GEOMETRIA!C53", lnMayor);
        Pon("GEOMETRIA!C54", denominador);
        Pon("GEOMETRIA!C55", hMin);
        Rev("GEOMETRIA", "Espesor equivalente de igual inercia ≥ h mín", "6.7.3.1.1 (si no cumple, calcule las flechas)", Cociente(hMin, hI), revisar: true);

        var pp = (teq / 100 * t.PesoDelConcreto) + t.PesoCaseton;
        var cm = pp + t.CargaMuerta;
        var wu = (t.FactorCM * cm) + (t.FactorCV * t.CargaViva);
        var dwMac = (h - teq) / 100 * t.PesoDelConcreto;
        Pon("GEOMETRIA!C60", pp);
        Pon("GEOMETRIA!C65", cm);
        Pon("GEOMETRIA!C68", wu);
        Pon("GEOMETRIA!C69", dwMac);
        Rev("GEOMETRIA", "Al menos 3 claros continuos en cada dirección", "Método directo de diseño", Cociente(3, t.ClarosContinuos));
        Rev("GEOMETRIA", "Claros adyacentes difieren ≤ 1/3", "Método directo de diseño", t.DiferenciaDeClaros / (1.0 / 3));
        Rev("GEOMETRIA", "Relación de claros del tablero ≤ 2", "Método directo y 6.7.3.1.1", Math.Max(t.L1, t.L2) / Math.Max(lMin, 1e-9) / 2);
        Rev("GEOMETRIA", "Carga viva ≤ 2 veces la carga muerta (sin factorizar)", "Método directo de diseño", Cociente(t.CargaViva, 2 * cm));

        // ---- FLEXION
        var (dbIx, _) = Var(t.VarillaInferiorX);
        var (dbIy, _) = Var(t.VarillaInferiorY);
        var (dbSx, _) = Var(t.VarillaSuperiorX);
        var (dbSy, _) = Var(t.VarillaSuperiorY);
        var dIx = h - t.Recubrimiento - (dbIx / 2);
        var dIy = h - t.Recubrimiento - dbIx - (dbIy / 2);
        var dSx = h - t.Recubrimiento - (dbSx / 2);
        var dSy = h - t.Recubrimiento - dbSx - (dbSy / 2);
        var eMinT = (t.Fy / t.Es) + 0.003;
        var bcs = 0.5 * lMin * 100;
        var asMin = Math.Max(0.0018 * teq * s, 1.27);
        Pon("FLEXION!C11", dIx);
        Pon("FLEXION!C12", dIy);
        Pon("FLEXION!C13", dSx);
        Pon("FLEXION!C14", dSy);
        Pon("FLEXION!C15", eMinT);
        Pon("FLEXION!C16", bcs);
        Pon("FLEXION!C17", asMin);

        double Req(double mu, double b, double d, double minimo)
        {
            var x = 1 - (2 * mu * 100 / (t.FRFlexion * b * d * d * fpc));
            return x < 0 ? -1 : Math.Max((1 - Math.Sqrt(x)) * fpc * b * d / t.Fy, minimo);
        }

        // Una nervadura con su negativo (rectángulo bw) o su positivo (T con el firme); devuelve la D/C.
        double Nervadura(string pre, double mu, bool positivo, double d, int n, double varilla)
        {
            var area = Var(varilla).Area;
            var b = positivo ? s : bw;
            var req = Req(mu, b, d, asMin);
            var As = n * area;
            double a, mr;

            if (!positivo)
            {
                a = As * t.Fy / (fpc * bw);
                mr = t.FRFlexion * As * t.Fy * (d - (a / 2)) / 100;
            }
            else if (As * t.Fy / (fpc * s) <= tf)
            {
                a = As * t.Fy / (fpc * s);
                mr = t.FRFlexion * As * t.Fy * (d - (a / 2)) / 100;
            }
            else
            {
                a = ((As * t.Fy) - (fpc * (s - bw) * tf)) / (fpc * bw);
                mr = t.FRFlexion * ((fpc * (s - bw) * tf * (d - (tf / 2))) + (fpc * bw * a * (d - (a / 2)))) / 100;
            }

            var et = 0.003 * (d - (a / beta1)) / (a / beta1);
            var dc = req < 0 ? 99 : Math.Max(Math.Max(Cociente(mu, mr), Cociente(req, As)), Cociente(eMinT, et));
            Pon(pre + ".Mu", mu);
            Pon(pre + ".AsReq", req);
            Pon(pre + ".As", As);
            Pon(pre + ".a", a);
            Pon(pre + ".MR", mr);
            Pon(pre + ".et", et);
            Pon(pre + ".DC", dc);
            return dc;
        }

        // El negativo al paño de la columna en el ancho macizo.
        double Maciza(string pre, double mu, double b, double d, int n, double varilla)
        {
            var area = Var(varilla).Area;
            var req = Req(mu, b, d, 0.0018 * b * h);
            var As = n * area;
            var sep = b / Math.Max(n, 1);
            var a = As * t.Fy / (fpc * b);
            var mr = t.FRFlexion * As * t.Fy * (d - (a / 2)) / 100;
            var et = 0.003 * (d - (a / beta1)) / (a / beta1);
            var dc = req < 0 ? 99 : Math.Max(Math.Max(Cociente(mu, mr), Cociente(req, As)), Math.Max(Cociente(eMinT, et), sep / Math.Min(2 * h, 45)));
            Pon(pre + ".b", b);
            Pon(pre + ".Mu", mu);
            Pon(pre + ".AsReq", req);
            Pon(pre + ".As", As);
            Pon(pre + ".s", sep);
            Pon(pre + ".MR", mr);
            Pon(pre + ".DC", dc);
            return dc;
        }

        var claroX = t.Tipo == TipoDeTableroNervado.Interior ? "Interior" : t.VigasDeBorde ? "Extremo con viga de borde" : "Extremo sin viga de borde";
        var claroY = t.Tipo != TipoDeTableroNervado.DeEsquina ? "Interior" : t.VigasDeBorde ? "Extremo con viga de borde" : "Extremo sin viga de borde";
        var direcciones = new[]
        {
            (Eje: "X", Claro: claroX, L: t.L1, Lt: t.L2, C: t.C1, DInf: dIx, DSup: dSx, VInf: t.VarillaInferiorX, VSup: t.VarillaSuperiorX,
                N: (t.NColumnaNegX, t.NColumnaPosX, t.NCentralNegX, t.NCentralPosX, t.NMacizaX), BMac: bm2),
            (Eje: "Y", Claro: claroY, L: t.L2, Lt: t.L1, C: t.C2, DInf: dIy, DSup: dSy, VInf: t.VarillaInferiorY, VSup: t.VarillaSuperiorY,
                N: (t.NColumnaNegY, t.NColumnaPosY, t.NCentralNegY, t.NCentralPosY, t.NMacizaY), BMac: bm1),
        };

        var mo = new Dictionary<string, double>();
        var asMacizaX = 0.0;
        var reqMacizaX = 0.0;
        var bMacizaX = 0.0;
        var asColNegX = 0.0;

        foreach (var dir in direcciones)
        {
            var (fe, fp, fi) = Fracciones(dir.Claro);
            var ln = Math.Max(dir.L - (dir.C / 100), 0.65 * dir.L);
            var m0 = wu * dir.Lt * ln * ln / 8;
            var mExt = dir.Claro == "Interior" ? 0 : fe * m0;
            var mPos = fp * m0;
            var mInt = fi * m0;
            var bms = (dir.Lt * 100) - bcs;
            var mNeg = Math.Max(mInt, mExt);
            mo[dir.Eje] = m0;
            Pon($"{dir.Eje}.Ln", ln);
            Pon($"{dir.Eje}.Mo", m0);
            Pon($"{dir.Eje}.Mext", mExt);
            Pon($"{dir.Eje}.Mpos", mPos);
            Pon($"{dir.Eje}.Mint", mInt);
            Pon($"{dir.Eje}.bms", bms);

            var e = dir.Eje;
            Rev("FLEXION", $"Nervadura de franja de columna, negativo ({e})", "5.2, 6.7.2.6.4.2 y 6.7.6.1", Nervadura($"{e}.colNeg", 0.75 * mNeg * s / bcs, false, dir.DSup, dir.N.Item1, dir.VSup));
            Rev("FLEXION", $"Nervadura de franja de columna, positivo ({e})", "5.2, 6.7.2.6.4.2 y 6.7.6.1", Nervadura($"{e}.colPos", 0.6 * mPos * s / bcs, true, dir.DInf, dir.N.Item2, dir.VInf));
            Rev("FLEXION", $"Nervadura de franja central, negativo ({e})", "5.2, 6.7.2.6.4.2 y 6.7.6.1", Nervadura($"{e}.cenNeg", 0.25 * mNeg * s / bms, false, dir.DSup, dir.N.Item3, dir.VSup));
            Rev("FLEXION", $"Nervadura de franja central, positivo ({e})", "5.2, 6.7.2.6.4.2 y 6.7.6.1", Nervadura($"{e}.cenPos", 0.4 * mPos * s / bms, true, dir.DInf, dir.N.Item4, dir.VInf));
            var bMac = Math.Min(dir.BMac, bcs);
            Rev("FLEXION", $"Negativo al paño de la columna ({e})", "5.2, 6.7.2.6.3.1 y 6.7.7.2.2", Maciza($"{e}.maciza", 0.75 * mNeg, bMac, dir.DSup, dir.N.Item5, dir.VSup));

            if (e == "X")
            {
                asMacizaX = r.V("X.maciza.As");
                reqMacizaX = r.V("X.maciza.AsReq");
                bMacizaX = bMac;
                asColNegX = r.V("X.colNeg.As");
            }
        }

        var minPos = new[] { t.NColumnaPosX, t.NCentralPosX, t.NColumnaPosY, t.NCentralPosY }.Min();
        var minNeg = new[] { t.NColumnaNegX, t.NCentralNegX, t.NColumnaNegY, t.NCentralNegY }.Min();
        Rev("FLEXION", "Al menos una varilla inferior y una superior continuas por nervadura", "6.7.2.6.4.2 b) y 6.7.8.1", Math.Max(Cociente(1, minPos), Cociente(1, minNeg)));
        Rev("FLEXION", "Malla del firme ≥ acero por temperatura", "6.7.8.2.1.2 y 6.7.6.1", Cociente(0.0018 * 100 * tf, t.MallaDelFirme));

        // ---- CORTANTE
        var pos = t.Tipo switch { TipoDeTableroNervado.Interior => "Interior", TipoDeTableroNervado.DeBorde => "Borde", _ => "Esquina" };
        var (alfaS, frac) = pos switch { "Interior" => (40.0, 1.0), "Borde" => (30.0, 0.5), _ => (20.0, 0.25) };
        var at = frac * t.L1 * t.L2;
        var vcol = (wu * at) + (t.FactorCM * frac * (dwMac * bm1 * bm2) / 10000);
        var lnX = r.V("X.Ln");
        var mscEst = pos == "Interior"
            ? 0.07 * 0.5 * t.FactorCV * t.CargaViva * t.L2 * lnX * lnX
            : (pos == "Borde" ? 1 : 0.5) * (t.VigasDeBorde ? 0.3 : 0.26) * mo["X"];
        var msc = t.MomentoTransmitido > 0 ? t.MomentoTransmitido : mscEst;
        var dProm = (dSx + dSy) / 2;
        var lambdaS = Math.Min(Math.Sqrt(2 / (1 + (0.04 * dProm))), 1);
        Pon("CORTANTE!C10", at);
        Pon("CORTANTE!C11", vcol);
        Pon("CORTANTE!C12", mscEst);
        Pon("CORTANTE!C14", msc);
        Pon("CORTANTE!C15", dProm);
        Pon("CORTANTE!C16", lambdaS);

        (double B1, double B2, double Bo, double Xbar, double C, double Jc) Seccion(double a1, double a2, double d)
        {
            var b1 = pos == "Interior" ? a1 + d : a1 + (d / 2);
            var b2 = pos == "Esquina" ? a2 + (d / 2) : a2 + d;
            var bo = pos == "Interior" ? (2 * b1) + (2 * b2) : pos == "Borde" ? (2 * b1) + b2 : b1 + b2;
            var xbar = pos == "Interior" ? b1 / 2 : pos == "Borde" ? b1 * b1 / bo : b1 * b1 / (2 * bo);
            var c = pos == "Interior" ? b1 / 2 : b1 - xbar;
            var jc = pos switch
            {
                "Interior" => (d * b1 * b1 * b1 / 6) + (b1 * d * d * d / 6) + (d * b2 * b1 * b1 / 2),
                "Borde" => (2 * ((d * b1 * b1 * b1 / 12) + (b1 * d * d * d / 12) + (b1 * d * Math.Pow((b1 / 2) - xbar, 2)))) + (b2 * d * Math.Pow(b1 - xbar, 2)),
                _ => (d * b1 * b1 * b1 / 12) + (b1 * d * d * d / 12) + (b1 * d * Math.Pow((b1 / 2) - xbar, 2)) + (b2 * d * xbar * xbar),
            };
            return (b1, b2, bo, xbar, c, jc);
        }

        double VcR(double beta, double d, double bo) =>
            t.FRPunzonamiento * lambdaS * t.Lambda * Math.Sqrt(t.Fc) * Math.Min(1, Math.Min(0.5 * (1 + (2 / beta)), 0.27 * (2 + (alfaS * d / bo))));

        // A d/2 del paño de la columna.
        var sc = Seccion(t.C1, t.C2, dProm);
        var ao = sc.B1 * sc.B2 / 10000;
        var vu = Math.Max(vcol - (wu * ao), 0);
        var ac = sc.Bo * dProm;
        var gf = 1 / (1 + (2.0 / 3 * Math.Sqrt(sc.B1 / sc.B2)));
        var gv = 1 - gf;
        var vuEsf = (vu / ac) + (msc <= 0.2 * vu * dProm / 100 ? 0 : gv * msc * 100 * sc.C / sc.Jc);
        var betaC = Math.Max(t.C1, t.C2) / Math.Min(t.C1, t.C2);
        var vcr = VcR(betaC, dProm, sc.Bo);
        Pon("CORTANTE!C23", sc.Bo);
        Pon("CORTANTE!C25", vu);
        Pon("CORTANTE!C29", sc.Jc);
        Pon("CORTANTE!C30", gf);
        Pon("CORTANTE!C32", vuEsf);
        Pon("CORTANTE!C34", vcr);
        Rev("CORTANTE", "Punzonamiento a d/2 del paño de la columna", "5.6.3, 5.6.2.1.1 y 6.7.4.2", Cociente(vuEsf, vcr));

        // A d/2 del borde de la zona maciza: solo las nervaduras.
        var sm = Seccion(bm1, bm2, dProm);
        var aoM = sm.B1 * sm.B2 / 10000;
        var vuM = Math.Max(vcol - (wu * aoM), 0);
        var nn = pos == "Interior"
            ? (2 * (Math.Floor(sm.B1 / s) + 1)) + (2 * (Math.Floor(sm.B2 / s) + 1))
            : pos == "Borde" ? (2 * (Math.Floor(sm.B1 / s) + 1)) + Math.Floor(sm.B2 / s) + 1 : Math.Floor(sm.B1 / s) + Math.Floor(sm.B2 / s) + 2;
        var aef = nn * bw * dProm;
        var gfM = 1 / (1 + (2.0 / 3 * Math.Sqrt(sm.B1 / sm.B2)));
        var vuEsfM = (vuM / aef) + (msc <= 0.2 * vuM * dProm / 100 ? 0 : (1 - gfM) * msc * 100 * sm.C / sm.Jc * sm.Bo * dProm / aef);
        var vcrM = VcR(Math.Max(bm1, bm2) / Math.Min(bm1, bm2), dProm, sm.Bo);
        Pon("CORTANTE!C44", vuM);
        Pon("CORTANTE!C45", nn);
        Pon("CORTANTE!C52", vuEsfM);
        Pon("CORTANTE!C54", vcrM);
        Rev("CORTANTE", "Punzonamiento a d/2 del borde de la zona maciza", "5.6.3 b) y 6.7.2.6.3.1. Solo nervaduras; criterio conservador", Cociente(vuEsfM, vcrM));

        // El acero concentrado sobre la columna para γf·Msc.
        var blosa = t.C2 + (3 * h);
        var mGf = gf * msc;
        var x0 = 1 - (2 * mGf * 100 / (t.FRFlexion * blosa * dSx * dSx * fpc));
        var asGf = x0 < 0 ? 999 : (1 - Math.Sqrt(x0)) * fpc * blosa * dSx / t.Fy;
        var medio = 0.5 * Math.Max(reqMacizaX, 0);
        var reqCol = Math.Max(asGf, medio);
        var asCol = asMacizaX * Math.Min(1, blosa / bMacizaX);
        Pon("CORTANTE!C59", blosa);
        Pon("CORTANTE!C62", asGf);
        Pon("CORTANTE!C64", reqCol);
        Pon("CORTANTE!C65", asCol);
        Rev("CORTANTE", "Acero concentrado sobre la columna", "6.7.4.2.2.5 y 6.7.2.6.4.2 a)", Cociente(reqCol, asCol));

        // El cortante en las nervaduras al borde de la zona maciza.
        var xm = bm1 / 200;
        var kExt = claroX == "Interior" ? 1 : 1.15;
        var vuN = kExt * wu * s / 100 * Math.Max((t.L1 / 2) - xm - (dSx / 100), 0);
        var rho = asColNegX / (bw * dSx);
        var lsN = Math.Min(Math.Sqrt(2 / (1 + (0.04 * dSx))), 1);
        var vcrN = 1.1 * Math.Min(t.FRCortante * 2 * lsN * t.Lambda * Math.Cbrt(rho) * Math.Sqrt(t.Fc), t.FRCortante * 1.25 * t.Lambda * Math.Sqrt(t.Fc)) * bw * dSx;
        Pon("CORTANTE!C72", vuN);
        Pon("CORTANTE!C75", vcrN);
        Rev("CORTANTE", "Cortante en nervaduras: Vu ≤ VcR", "6.7.8.1.5 y 5.5.3.2.1", Cociente(vuN, vcrN));

        // La carga concentrada sobre el firme.
        var pu = t.FactorCV * t.CargaConcentrada;
        var df = tf / 2;
        var boF = 4 * (10 + df);
        var vuF = pu / (boF * df);
        var vcrF = t.FRCortante * t.Lambda * Math.Min(Math.Sqrt(2 / (1 + (0.04 * df))), 1) * Math.Sqrt(t.Fc) * Math.Min(1, 0.27 * (2 + (40 * df / boF)));
        Pon("CORTANTE!C84", vuF);
        Pon("CORTANTE!C85", vcrF);
        Rev("CORTANTE", "Firme ante carga concentrada", "6.7.2.6.3.3 y 6.7.8.1.6", Cociente(vuF, vcrF));

        if (t.MomentoTransmitido <= 0)
        {
            r.Avisos.Add($"Msc: el estimado del método directo ({mscEst:0} kg-m); escriba el de ETABS o SAP2000 si lo tiene.");
        }

        return r;
    }

    /// <summary>
    /// Las varillas por nervadura y en la zona maciza: de una (y del mínimo de la zona maciza) hacia arriba, en cada sección que
    /// no cumple, hasta 6 por nervadura y 80 en la zona maciza; si con 6 no alcanza, la varilla de ese lecho sube (#5 → #6 → #8). Con «n» del
    /// usuario, esas en todas las nervaduras (y solo se cuentan las de la zona maciza).
    /// </summary>
    public static (TableroNervado Datos, ResultadoDeLosaNervada Resultado) Proponer(TableroNervado d, int? porNervadura = null)
    {
        var n0 = porNervadura is > 0 ? porNervadura.Value : 1;
        var t = d with
        {
            NColumnaNegX = n0, NColumnaPosX = n0, NCentralNegX = n0, NCentralPosX = n0,
            NColumnaNegY = n0, NColumnaPosY = n0, NCentralNegY = n0, NCentralPosY = n0,
            NMacizaX = 4, NMacizaY = 4,
        };
        var r = DisenoDeLosaNervada.Revisar(t);

        if (porNervadura is > 0)
        {
            // Solo la zona maciza.
            for (var k = 0; k < 80; k++)
            {
                var (mx, my) = (Falla(r, "Negativo al paño de la columna (X)") || Falla(r, "Acero concentrado sobre la columna"), Falla(r, "Negativo al paño de la columna (Y)"));

                if (!mx && !my)
                {
                    break;
                }

                t = t with { NMacizaX = mx ? Math.Min(80, t.NMacizaX + 1) : t.NMacizaX, NMacizaY = my ? Math.Min(80, t.NMacizaY + 1) : t.NMacizaY };
                r = DisenoDeLosaNervada.Revisar(t);
            }

            return (t, r);
        }

        // Las varillas por nervadura; si con 6 no alcanza, la varilla de ese lecho sube un número (#5 → #6 → #8) y se vuelve a
        // empezar desde una.
        for (var vuelta = 0; vuelta < 4; vuelta++)
        {
            (t, r) = Contar(t, r);
            var sube = (
                Sx: Falla(r, "Nervadura de franja de columna, negativo (X)") || Falla(r, "Nervadura de franja central, negativo (X)"),
                Ix: Falla(r, "Nervadura de franja de columna, positivo (X)") || Falla(r, "Nervadura de franja central, positivo (X)"),
                Sy: Falla(r, "Nervadura de franja de columna, negativo (Y)") || Falla(r, "Nervadura de franja central, negativo (Y)"),
                Iy: Falla(r, "Nervadura de franja de columna, positivo (Y)") || Falla(r, "Nervadura de franja central, positivo (Y)"));

            if (!(sube.Sx || sube.Ix || sube.Sy || sube.Iy))
            {
                break;
            }

            var antes = t;
            t = t with
            {
                VarillaSuperiorX = sube.Sx ? Siguiente(t.VarillaSuperiorX) : t.VarillaSuperiorX,
                VarillaInferiorX = sube.Ix ? Siguiente(t.VarillaInferiorX) : t.VarillaInferiorX,
                VarillaSuperiorY = sube.Sy ? Siguiente(t.VarillaSuperiorY) : t.VarillaSuperiorY,
                VarillaInferiorY = sube.Iy ? Siguiente(t.VarillaInferiorY) : t.VarillaInferiorY,
            };

            if (t == antes)
            {
                break;
            }

            t = t with
            {
                NColumnaNegX = 1, NColumnaPosX = 1, NCentralNegX = 1, NCentralPosX = 1, NColumnaNegY = 1, NColumnaPosY = 1, NCentralNegY = 1, NCentralPosY = 1,
            };
            r = DisenoDeLosaNervada.Revisar(t);
        }

        return (t, r);
    }

    /// <summary>La varilla que sigue de la hoja TABLAS (#3, #4, #5, #6, #8); la #8 se queda.</summary>
    private static double Siguiente(double n) => Varillas.Select(v => v.N).FirstOrDefault(x => x > n + 1e-9, n);

    /// <summary>Sube de una en una las varillas de cada sección que no cumple (hasta 6 por nervadura y 80 en la zona maciza).</summary>
    private static (TableroNervado, ResultadoDeLosaNervada) Contar(TableroNervado t, ResultadoDeLosaNervada r)
    {
        for (var k = 0; k < 120; k++)
        {
            var cambio = false;
            int Mas(int n, string concepto, int max)
            {
                if (Falla(r, concepto) && n < max)
                {
                    cambio = true;
                    return n + 1;
                }

                return n;
            }

            t = t with
            {
                NColumnaNegX = Mas(t.NColumnaNegX, "Nervadura de franja de columna, negativo (X)", 6),
                NColumnaPosX = Mas(t.NColumnaPosX, "Nervadura de franja de columna, positivo (X)", 6),
                NCentralNegX = Mas(t.NCentralNegX, "Nervadura de franja central, negativo (X)", 6),
                NCentralPosX = Mas(t.NCentralPosX, "Nervadura de franja central, positivo (X)", 6),
                NColumnaNegY = Mas(t.NColumnaNegY, "Nervadura de franja de columna, negativo (Y)", 6),
                NColumnaPosY = Mas(t.NColumnaPosY, "Nervadura de franja de columna, positivo (Y)", 6),
                NCentralNegY = Mas(t.NCentralNegY, "Nervadura de franja central, negativo (Y)", 6),
                NCentralPosY = Mas(t.NCentralPosY, "Nervadura de franja central, positivo (Y)", 6),
                NMacizaX = Falla(r, "Acero concentrado sobre la columna") ? Mas(t.NMacizaX, "Acero concentrado sobre la columna", 80) : Mas(t.NMacizaX, "Negativo al paño de la columna (X)", 80),
                NMacizaY = Mas(t.NMacizaY, "Negativo al paño de la columna (Y)", 80),
            };

            if (!cambio)
            {
                break;
            }

            r = Revisar(t);
        }

        return (t, r);
    }

    private static bool Falla(ResultadoDeLosaNervada r, string concepto) => r.Revisiones.FirstOrDefault(x => x.Concepto == concepto) is { Cumple: false };

    private static double Cociente(double a, double b) => Math.Abs(b) > 1e-12 ? a / b : (Math.Abs(a) > 1e-12 ? 99 : 0);

    /// <summary>
    /// El tipo de tablero del libro con los lados discontinuos del tablero en planta: ninguno, interior; uno, de borde
    /// (el claro extremo va en X: si el lado discontinuo es el sur o el norte, se giran los claros); dos adyacentes, de
    /// esquina. Dos opuestos, tres o cuatro no son del método directo: null.
    /// </summary>
    public static (TipoDeTableroNervado Tipo, bool Girar)? TipoDe(IReadOnlySet<LadoEnPlanta> discontinuos)
    {
        var n = discontinuos.Count;

        if (n == 0)
        {
            return (TipoDeTableroNervado.Interior, false);
        }

        if (n == 1)
        {
            var l = discontinuos.First();
            return (TipoDeTableroNervado.DeBorde, l is LadoEnPlanta.Sur or LadoEnPlanta.Norte);
        }

        if (n == 2)
        {
            var enX = discontinuos.Count(l => l is LadoEnPlanta.Oeste or LadoEnPlanta.Este);
            return enX == 1 ? (TipoDeTableroNervado.DeEsquina, false) : null;
        }

        return null;
    }
}
