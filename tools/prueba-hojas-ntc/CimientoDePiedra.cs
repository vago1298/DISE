using System.Globalization;
using CadLink.Diseno;
using CadLink.Diseno.Cimentacion;
using CadLink.Diseno.Mamposteria;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;

namespace CadLink.Pruebas.HojasNtc;

// ============================================================================
//  CIMIENTO DE PIEDRA - NTC 2023.xlsx CONTRA EL MOTOR (CadLink.Diseno.Mamposteria.RevisionDeCimientos)
//
//  Cada juego de datos se escribe en el libro por sus nombres definidos («cp_t», «cp_CM») y se revisa
//  el mismo cimiento con el motor: CimientoDePiedra(t, B, H, lindero, γ en kg/m³) y
//  CargasDelCimiento(P de servicio en kg/m, FC, r en kg/m², e, claro). La hoja pide CM y CV con sus
//  factores (como ZAPATA CENTRAL) y le pasa al motor su mismo modelo: P = CM + dala + CV y un solo
//  FC = Pu/P, que también multiplica al peso propio. Unidades: la hoja da t/m y t/m²; el motor, kg/m y
//  kg/m² (×1 000). Todo es cuenta cerrada, sin estaciones: tolerancia de una parte en un millón.
// ============================================================================

internal static partial class Programa
{
    private const string LibroCimientoDePiedra = "CIMIENTO DE PIEDRA - NTC 2023.xlsx";

    /// <summary>Los datos del cimiento como los escribe el usuario (cm, t/m, t/m², t/m³).</summary>
    private sealed record DatosCp
    {
        public string Tipo { get; init; } = "CENTRAL";
        public double T { get; init; } = 30;
        public double B { get; init; } = 80;
        public double H { get; init; } = 60;
        public double Gm { get; init; } = 2.2;
        public double Df { get; init; } = 0.80;
        public double Bd { get; init; } = 15;
        public double Hd { get; init; } = 20;
        public double E { get; init; }
        public double CM { get; init; } = 3.00;
        public double CV { get; init; } = 0.80;
        public double Fcm { get; init; } = 1.3;
        public double Fcv { get; init; } = 1.5;
        public string Forma { get; init; } = "r";
        public double R { get; init; } = 10.0;
        public double Qn { get; init; } = 25.0;
        public string Zona { get; init; } = "I";
        public double Gs { get; init; } = 1.6;
        public double Claro { get; init; } = 5.5;
    }

    private static LibroCalculo CpLibro(DatosCp d)
    {
        var l = Calculo(LibroCimientoDePiedra);
        Escribir(l, "cp_tipo", d.Tipo);
        Escribir(l, "cp_t", d.T);
        Escribir(l, "cp_B", d.B);
        Escribir(l, "cp_H", d.H);
        Escribir(l, "cp_gm", d.Gm);
        Escribir(l, "cp_Df", d.Df);
        Escribir(l, "cp_bd", d.Bd);
        Escribir(l, "cp_hd", d.Hd);
        Escribir(l, "cp_e", d.E);
        Escribir(l, "cp_CM", d.CM);
        Escribir(l, "cp_CV", d.CV);
        Escribir(l, "cp_fcm", d.Fcm);
        Escribir(l, "cp_fcv", d.Fcv);
        Escribir(l, "cp_forma", d.Forma);
        Escribir(l, "cp_rdato", d.R);
        Escribir(l, "cp_qn", d.Qn);
        Escribir(l, "cp_zona", d.Zona);
        Escribir(l, "cp_gs", d.Gs);
        Escribir(l, "cp_claro", d.Claro);
        return l;
    }

    /// <summary>La resistencia del terreno r (t/m²) como la daría el motor: el dato, o FR·qn + pv con Terreno.cs.</summary>
    private static double CpResistencia(DatosCp d)
    {
        if (d.Forma != "qn")
        {
            return d.R;
        }

        var zona = d.Zona switch { "II" => ZonaGeotecnica.II, "III" => ZonaGeotecnica.III, _ => ZonaGeotecnica.I };
        var terreno = TerrenoDeCimentacion.ConCapacidadNeta(d.Qn / 10.0, zona, d.Gs * 1000);
        var r = terreno.Resistencia(new CasoDeCapacidad(d.B, 100, d.Df * 100, 0, false), colindancia: d.Tipo == "LINDERO")!;
        return r.R * 10.0;   // kg/cm² → t/m²
    }

    /// <summary>Compara la hoja con el motor para un juego de datos y devuelve los dos.</summary>
    private static (LibroCalculo Libro, ResultadoDeRevision Motor) CpComparar(string caso, DatosCp d)
    {
        var l = CpLibro(d);
        var errores = l.ValoresDeFormulas("CIMIENTO DE PIEDRA").Count(kv => kv.Value is ErrorExcel e && e.Texto != "#N/A");
        Check($"{caso}: ninguna fórmula da error", errores == 0, $"{errores} con error");

        // El modelo del motor: la carga de servicio y un solo factor de carga.
        var wd = 2.4 * d.Bd * d.Hd / 10000;
        var p = d.CM + wd + d.CV;
        var pu = (d.Fcm * (d.CM + wd)) + (d.Fcv * d.CV);
        var fc = p > 0 ? pu / p : d.Fcm;
        var r = CpResistencia(d);
        var c = new CimientoDePiedra(d.T, d.B, d.H, d.Tipo == "LINDERO", d.Gm * 1000);
        var m = RevisionDeCimientos.Revisar(c, new CargasDelCimiento(p * 1000, fc, r * 1000, d.E, d.Claro));

        CasiRel($"{caso}: r del terreno = {r:0.000} t/m²", Num(l, "cp_r"), r, 1e-9);
        CasiRel($"{caso}: Pu = {pu:0.000} t/m", Num(l, "cp_Pu"), pu, 1e-9);
        CasiRel($"{caso}: FC = Pu/P = {fc:0.0000}", Num(l, "cp_FC"), fc, 1e-9);

        var esc = m.Revisiones.First(x => x.Concepto.StartsWith("Pendiente", StringComparison.Ordinal));
        var pr = m.Revisiones.First(x => x.Concepto.StartsWith("Carga vertical", StringComparison.Ordinal));
        var q = m.Revisiones.First(x => x.Concepto.StartsWith("Presión de diseño", StringComparison.Ordinal));
        var tor = m.Revisiones.FirstOrDefault(x => x.Concepto.StartsWith("Claro entre", StringComparison.Ordinal));

        if (double.IsPositiveInfinity(esc.Valor))
        {
            Casi($"{caso}: escarpio vertical (la hoja pone 99)", Num(l, "cp_pend"), 99, 1e-12);
        }
        else
        {
            CasiRel($"{caso}: pendiente del escarpio = {esc.Valor:0.000}", Num(l, "cp_pend"), esc.Valor, 1e-9);
        }

        CasiRel($"{caso}: peso propio = {c.PesoPorMetro / 1000:0.0000} t/m", Num(l, "cp_W"), c.PesoPorMetro / 1000, 1e-9);
        CasiRel($"{caso}: Pu del motor = {pr.Valor / 1000:0.000} t/m", Num(l, "cp_Pu") * 1000, pr.Valor, 1e-9);

        if (pr.Limite > 0)
        {
            CasiRel($"{caso}: PR = {pr.Limite / 1000:0.000} t/m (ec. 9.3.2.1)", Num(l, "cp_PR") * 1000, pr.Limite, 1e-9);
        }
        else
        {
            Casi($"{caso}: PR = 0", Num(l, "cp_PR"), 0, 1e-12);
        }

        CasiRel($"{caso}: presión de diseño = {q.Valor / 1000:0.000} t/m²", Num(l, "cp_q") * 1000, q.Valor, 1e-9);

        if (tor is not null)
        {
            CasiRel($"{caso}: claro máximo de la tabla 9.4.3 = {tor.Limite:0.0} m", Num(l, "cp_cmax") + 1e-12, tor.Limite + 1e-12, 1e-9);
        }

        var pares = new (string Nombre, Revision? Rev)[] { ("cp_rv_esc_est", esc), ("cp_rv_pr_est", pr), ("cp_rv_q_est", q), ("cp_rv_tor_est", tor) };

        foreach (var (n, rev) in pares)
        {
            var t = Txt(l, n);
            var esperado = rev is null ? "N/A" : rev.Cumple ? "CUMPLE" : "NO CUMPLE";
            Igual($"{caso}: {n[..^4]} dice {esperado} como el motor", t, esperado);
        }

        Igual($"{caso}: estado global {(m.Cumple ? "CUMPLE" : "NO CUMPLE")}, como el motor", Txt(l, "cp_estado"), m.Cumple ? "CUMPLE" : "NO CUMPLE");
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"  TABLA | {caso} | q (t/m²) | {Num(l, "cp_q"):0.0000} | {q.Valor / 1000:0.0000} | {(Num(l, "cp_q") * 1000 - q.Valor) / q.Valor * 100:0.000} % |"));
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"  TABLA | {caso} | PR (t/m) | {Num(l, "cp_PR"):0.0000} | {pr.Limite / 1000:0.0000} | {(pr.Limite > 0 ? (Num(l, "cp_PR") * 1000 - pr.Limite) / pr.Limite * 100 : 0):0.000} % |"));
        Console.WriteLine($"  TABLA | {caso} | estado | {Txt(l, "cp_estado")} | {(m.Cumple ? "CUMPLE" : "NO CUMPLE")} | |");
        return (l, m);
    }

    [Seccion(70, "Cimiento de piedra: el libro nuevo y su ejemplo contra el motor")]
    private static void CpEjemplo()
    {
        RevisarLibroNuevo(LibroCimientoDePiedra);

        // El ejemplo del libro: muro de carga de una casa de dos niveles en Oaxaca sobre cimiento central de piedra braza de
        // 30 × 80 × 60 cm, dala de 15 × 20, CM = 3.0 y CV = 0.8 t/m, r = 10 t/m².
        var (l, m) = CpComparar("ejemplo", new DatosCp());
        Check("ejemplo: el motor dice que cumple", m.Cumple, string.Join(" | ", m.Fallas));
        // A mano: dala 2.4·0.15·0.20 = 0.072 t/m; P = 3.872; Pu = 1.3·3.072 + 1.5·0.8 = 5.1936 t/m; FC = 1.34132;
        // W = 0.33·2.2 = 0.726 t/m; q = (5.1936 + 1.34132·0.726)/0.80 = 7.709 t/m² ≤ 10 (NTC-Cimentaciones 3.4.2.1).
        CasiRel("ejemplo: Pu = 5.1936 t/m", Num(l, "cp_Pu"), 5.1936, 1e-12);
        CasiRel("ejemplo: q = (Pu + FC·W)/B = 7.7091 t/m²", Num(l, "cp_q"), (5.1936 + (5.1936 / 3.872 * 0.726)) / 0.8, 1e-12);

        // La prueba 56 del motor (tools/prueba-diseno/Mamposteria.cs) con la hoja: sin dala aparte, P = 4.0 t/m y FC = 1.3
        // (FCM = FCV = 1.3): PR = 20·(30·100) = 60 000 kg (ec. 9.3.2.1) y presión (5 200 + 1.3·726)/0.80 = 7 679.75 kg/m².
        var (l56, _) = CpComparar("prueba 56 del motor", new DatosCp { Bd = 0, Hd = 0, CM = 4.0, CV = 0, Fcm = 1.3, Fcv = 1.3 });
        CasiRel("prueba 56: PR = 60 t/m", Num(l56, "cp_PR"), 60, 1e-12);
        CasiRel("prueba 56: presión de diseño = 7 679.75 kg/m²", Num(l56, "cp_q") * 1000, 7_679.75, 1e-12);
        Casi("prueba 56: pendiente del escarpio = 60/25 = 2.4", Num(l56, "cp_pend"), 2.4, 1e-12);

        // El corte: cuatro series y el cimiento cerrado (vuelve al primer punto).
        var f = LibroConFormato.Abrir(RutaDeLibro(LibroCimientoDePiedra)).Hoja("CIMIENTO DE PIEDRA")!;
        Check("ejemplo: la gráfica del corte tiene cuatro series", f.Graficas.Count == 1 && f.Graficas[0].Series.Count == 4);
        Casi("ejemplo: el corte cierra el cimiento", Convert.ToDouble(Celda(l, "_CORTE", "A8"), CultureInfo.InvariantCulture), -40, 1e-12);

        // Los colores de STRUCTURAL DESIGN: el corte con los del tema claro y _COLORES con el par del oscuro.
        var colores = f.Graficas.Count == 1 ? f.Graficas[0].Series.Select(s => s.Color.ToUpperInvariant()).ToList() : new List<string>();
        Igual("colores: piedra 8A8886, dala 5B6675, muro 9E5B1C, terreno 9C7B45 (tema claro de STRUCTURAL DESIGN)", string.Join(" ", colores),
            "8A8886 5B6675 9E5B1C 9C7B45");
        Igual("colores: los pares del tema oscuro (--sb-piedra, --sb-wall-conc-stroke, --sb-wall-alb-stroke, --sb-terreno)",
            string.Join(" ", Enumerable.Range(4, 4).Select(k => $"{Celda(l, "_COLORES", $"B{k}")}/{Celda(l, "_COLORES", $"C{k}")}")),
            "8A8886/6F7175 5B6675/94A3B8 9E5B1C/D9A066 9C7B45/B89660");
    }

    [Seccion(71, "Cimiento de piedra: de lindero, con la tabla 9.4.3 (la prueba 56 del motor)")]
    private static void CpLindero()
    {
        // Lindero de corona 30, base 60 y altura 60 (escarpio 60/30 = 2): 2 700 cm² → 594 kg/m. Con 1 500 kg/m de servicio la
        // presión de contacto es (1 500 + 594)/0.6 = 3 490 kg/m² → claro máximo 6 m (tabla 9.4.3). Claro de 5.5 m cumple, 7 m no.
        var d = new DatosCp { Tipo = "LINDERO", B = 60, Bd = 0, Hd = 0, CM = 1.5, CV = 0, Fcm = 1.3, Fcv = 1.3 };
        var (l, m) = CpComparar("lindero con claro de 5.5 m", d);
        CasiRel("lindero: presión de contacto = (1.5 + 0.594)/0.6 = 3.49 t/m²", Num(l, "cp_qs"), (1.5 + 0.594) / 0.6, 1e-12);
        Casi("lindero: claro máximo de la tabla 9.4.3 = 6 m", Num(l, "cp_cmax"), 6, 1e-12);
        Check("lindero con 5.5 m: cumple", m.Cumple, string.Join(" | ", m.Fallas));
        var (l7, m7) = CpComparar("lindero con claro de 7 m", d with { Claro = 7 });
        Check("lindero con 7 m: el motor dice que no cumple", !m7.Cumple);
        Igual("lindero con 7 m: la hoja dice NO CUMPLE en la torsión", Txt(l7, "cp_rv_tor_est"), "NO CUMPLE");

        // Lindero sin claro: el motor solo avisa (no hay revisión) y la hoja dice N/A con su aviso.
        var (l0, m0) = CpComparar("lindero sin claro", d with { Claro = 0 });
        Check("lindero sin claro: el motor avisa la torsión", m0.Avisos.Any(a => a.Contains("torsión", StringComparison.Ordinal)));
        Check("lindero sin claro: la hoja avisa la torsión", Txt(l0, "cp_av_tor").Contains("torsión", StringComparison.Ordinal), Txt(l0, "cp_av_tor"));
    }

    [Seccion(72, "Cimiento de piedra: resistencia del terreno con qn (Terreno.cs: r = FR·qn + pv)")]
    private static void CpTerreno()
    {
        // qn = 25 t/m² en la zona I: FR = 0.35 (3.3.3), pv = 1.6·0.8 = 1.28 t/m² → r = 0.35·25 + 1.28 = 10.03 t/m².
        var (l, _) = CpComparar("qn en la zona I", new DatosCp { Forma = "qn" });
        CasiRel("qn en la zona I: r = 0.35·25 + 1.6·0.8 = 10.03 t/m²", Num(l, "cp_r"), 0.35 * 25 + 1.6 * 0.8, 1e-12);
        // Zona II, central: FR = 0.65; de lindero (colindancia con Df < 5 m): 0.35.
        var (l2, _) = CpComparar("qn en la zona II, central", new DatosCp { Forma = "qn", Zona = "II", Qn = 15 });
        Casi("qn en la zona II, central: FR = 0.65", Num(l2, "cp_fr"), 0.65, 1e-12);
        var (l3, _) = CpComparar("qn en la zona II, lindero", new DatosCp { Forma = "qn", Zona = "II", Qn = 15, Tipo = "LINDERO", B = 60 });
        Casi("qn en la zona II, lindero: FR = 0.35", Num(l3, "cp_fr"), 0.35, 1e-12);
    }

    [Seccion(73, "Cimiento de piedra: casos que NO cumplen (la hoja dice NO CUMPLE donde el motor falla)")]
    private static void CpNoCumple()
    {
        // Escarpio de 45/35 = 1.29 < 1.5 (corona 30, base 100, altura 45): NO cumple 9.4.1.
        var (le, me) = CpComparar("escarpio de 1.29", new DatosCp { B = 100, H = 45 });
        Check("escarpio de 1.29: el motor no cumple", !me.Cumple);
        Igual("escarpio de 1.29: la hoja dice NO CUMPLE en el escarpio", Txt(le, "cp_rv_esc_est"), "NO CUMPLE");

        // r = 7 t/m² con el ejemplo: q = 7.71 > 7.
        var (lr, _) = CpComparar("terreno de 7 t/m²", new DatosCp { R = 7 });
        Igual("terreno de 7 t/m²: NO CUMPLE la capacidad de carga", Txt(lr, "cp_rv_q_est"), "NO CUMPLE");

        // Lindero con carga grande: la presión de contacto pasa de 5 t/m², la tabla 9.4.3 no da claro.
        var (lt, mt) = CpComparar("lindero con más de 5 t/m²", new DatosCp { Tipo = "LINDERO", B = 60, CM = 3.5, CV = 1.0, Claro = 3 });
        Check("lindero con más de 5 t/m²: el motor no cumple 9.4.3", !mt.Cumple);
        Casi("lindero con más de 5 t/m²: claro máximo 0", Num(lt, "cp_cmax"), 0, 1e-12);
        Igual("lindero con más de 5 t/m²: la hoja dice NO CUMPLE", Txt(lt, "cp_rv_tor_est"), "NO CUMPLE");
    }

    [Seccion(74, "Cimiento de piedra: casos raros (cara vertical, carga en el borde, muy esbelto, sin viva) sin errores")]
    private static void CpRaros()
    {
        // Sección rectangular (B = t): el escarpio es vertical; el motor da +∞ (cumple) y la hoja 99.
        CpComparar("sección rectangular", new DatosCp { B = 30 });
        // Excentricidad e = t/2: 1 − 2e/t = 0 → PR = 0 y no cumple (ni en el motor).
        var (le, _) = CpComparar("carga en el borde de la corona", new DatosCp { E = 15 });
        Igual("carga en el borde: NO CUMPLE la compresión", Txt(le, "cp_rv_pr_est"), "NO CUMPLE");
        // Altura de 11 veces el espesor medio: el factor es 0 (como el motor) y avisa la esbeltez.
        var (ls, ms) = CpComparar("muy esbelto", new DatosCp { T = 20, B = 20, H = 230 });
        Check("muy esbelto: el motor avisa la esbeltez", ms.Avisos.Any(a => a.Contains("esbeltez", StringComparison.Ordinal)));
        Check("muy esbelto: la hoja avisa la esbeltez", Txt(ls, "cp_av_esb").Contains("esbeltez", StringComparison.Ordinal));
        // De 5 a 10 veces: 0.8 de la resistencia.
        var (l8, _) = CpComparar("esbeltez entre 5 y 10", new DatosCp { T = 20, B = 30, H = 150 });
        Casi("esbeltez entre 5 y 10: factor 0.8", Num(l8, "cp_fesb"), 0.8, 1e-12);
        // Sin carga viva y sin dala.
        CpComparar("sin carga viva", new DatosCp { CV = 0, Bd = 0, Hd = 0 });
    }
}
