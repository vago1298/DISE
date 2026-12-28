using System.Globalization;
using CadLink.Diseno;
using CadLink.Diseno.Concreto;
using CadLink.Diseno.Concreto.Losas;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;

namespace CadLink.Pruebas.HojasNtc;

// ============================================================================
//  LOSA EN UNA DIRECCION - NTC 2023.xlsx CONTRA EL MOTOR (CadLink.Diseno.Concreto.Losas)
//
//  Cada juego de datos se escribe en el libro por sus nombres definidos («lu_h», «lu_var_c1») y se
//  arma la misma losa para el motor (LosaEnUnaDireccion con su ArmadoDeLosaEnUnaDireccion). Se
//  comparan los momentos de diseño de cada sección, los MR, el cortante, las flechas y el estado
//  de cada revisión. Unidades: la hoja da t·m/m y t/m; el motor, kg-cm/m y kg/m (×100 000 y ×1 000).
//
//  Tolerancias: 0.5 % en lo que sale del análisis elástico: el motor busca el positivo máximo en 41
//  estaciones por claro e interpola los momentos en los paños entre estaciones, y la hoja usa la
//  fórmula cerrada del máximo de la parábola y el momento exacto en el paño (la diferencia es menor
//  que 0.07 %: el máximo de la parábola entre dos estaciones a L/40 está a lo más (1/80)²·4 = 1/1 600
//  arriba). Una parte en un millón en lo que no depende de estaciones (coeficientes, MR, recubrimiento,
//  espesores mínimos) y 0.1 % en las flechas (salen de los momentos de servicio, que el motor resuelve
//  por rigideces y la hoja con la ecuación de los tres momentos: es el mismo sistema).
// ============================================================================

internal static partial class Programa
{
    private const string LibroLosaUnaDireccion = "LOSA EN UNA DIRECCION - NTC 2023.xlsx";

    private static readonly string[] LuClaros = { "vi", "c1", "c2", "c3", "c4", "c5", "vd" };

    /// <summary>Los datos de una losa como los escribe el usuario en la hoja (m, cm, kg/m², kg/cm²).</summary>
    private sealed record DatosLu
    {
        public int N { get; init; } = 3;
        public double[] L { get; init; } = { 3.00, 3.20, 3.00, 3.00, 3.00 };
        public double Ai { get; init; }
        public double Ad { get; init; } = 1.00;
        public string ExtI { get; init; } = "MONOLÍTICO";
        public string ExtD { get; init; } = "MONOLÍTICO";
        public double B { get; init; } = 25;
        public double H { get; init; } = 12;
        public double R { get; init; } = 2.0;
        public string Exp { get; init; } = "A1";
        public string Met { get; init; } = "ELÁSTICO";
        public double Fc { get; init; } = 250;
        public string Clase { get; init; } = "CLASE 1";
        public string Agr { get; init; } = "CALIZO";
        public double Fy { get; init; } = 4200;
        public double Gc { get; init; } = 2400;
        public double Cma { get; init; } = 180;
        public double Wm { get; init; } = 250;
        public double W { get; init; } = 100;
        public double Fcm { get; init; } = 1.3;
        public double Fcv { get; init; } = 1.5;
        public double Meses { get; init; } = 60;
        public string Dana { get; init; } = "SI";

        /// <summary>El armado por sección: «vi», «c1»…«vd» (inferior) y «a1»…«a6» (superior); varilla 0 = NINGUNA.</summary>
        public Dictionary<string, (int Var, double S)> Armado { get; init; } = new()
        {
            ["vi"] = (3, 25), ["c1"] = (3, 20), ["c2"] = (3, 20), ["c3"] = (3, 20), ["c4"] = (3, 20), ["c5"] = (3, 20), ["vd"] = (3, 25),
            ["a1"] = (3, 25), ["a2"] = (3, 20), ["a3"] = (3, 20), ["a4"] = (3, 20), ["a5"] = (0, 20), ["a6"] = (0, 20)
        };

        public (int Var, double S) Temperatura { get; init; } = (3, 25);

        public DatosLu ConArmado(params (string Seccion, int Var, double S)[] cambios)
        {
            var a = new Dictionary<string, (int, double)>(Armado);

            foreach (var (k, v, s) in cambios)
            {
                a[k] = (v, s);
            }

            return this with { Armado = a };
        }
    }

    /// <summary>El libro con esos datos escritos (en memoria).</summary>
    private static LibroCalculo LuLibro(DatosLu d)
    {
        var l = Calculo(LibroLosaUnaDireccion);
        Escribir(l, "lu_n", (double)d.N);

        for (var m = 1; m <= 5; m++)
        {
            Escribir(l, $"lu_L{m}", d.L[m - 1]);
        }

        Escribir(l, "lu_ai", d.Ai);
        Escribir(l, "lu_ad", d.Ad);
        Escribir(l, "lu_ext_i", d.ExtI);
        Escribir(l, "lu_ext_d", d.ExtD);
        Escribir(l, "lu_b", d.B);
        Escribir(l, "lu_h", d.H);
        Escribir(l, "lu_r", d.R);
        Escribir(l, "lu_exp", d.Exp);
        Escribir(l, "lu_met", d.Met);
        Escribir(l, "lu_fc", d.Fc);
        Escribir(l, "lu_clase", d.Clase);
        Escribir(l, "lu_agr", d.Agr);
        Escribir(l, "lu_fy", d.Fy);
        Escribir(l, "lu_gc", d.Gc);
        Escribir(l, "lu_cma", d.Cma);
        Escribir(l, "lu_wm", d.Wm);
        Escribir(l, "lu_w", d.W);
        Escribir(l, "lu_fcm", d.Fcm);
        Escribir(l, "lu_fcv", d.Fcv);
        Escribir(l, "lu_meses", d.Meses);
        Escribir(l, "lu_dana", d.Dana);
        Escribir(l, "lu_nt", (double)d.Temperatura.Var);
        Escribir(l, "lu_st", d.Temperatura.S);

        foreach (var (k, (v, s)) in d.Armado)
        {
            Escribir(l, $"lu_var_{k}", v == 0 ? "NINGUNA" : (object)(double)v);
            Escribir(l, $"lu_s_{k}", s);
        }

        return l;
    }

    /// <summary>
    /// La misma losa para el motor. Los claros del motor van de izquierda a derecha con los volados
    /// (primero y último) y un apoyo por nudo: el borde de un volado es un nudo de ancho 0 y sin
    /// lecho superior.
    /// </summary>
    private static (LosaEnUnaDireccion Losa, ArmadoDeLosaEnUnaDireccion Armado, List<string> Claros, List<string?> Nudos) LuMotor(DatosLu d)
    {
        var claros = new List<ClaroDeFranja>();
        var nombres = new List<string>();
        var nudos = new List<string?>();
        var anchos = new List<double>();

        if (d.Ai > 0)
        {
            claros.Add(new ClaroDeFranja(d.Ai * 100, d.Cma, d.Wm) { EsVoladizo = true, CargaVivaMedia = d.W });
            nombres.Add("vi");
            nudos.Add(null);
            anchos.Add(0);
        }

        for (var m = 1; m <= d.N; m++)
        {
            claros.Add(new ClaroDeFranja(d.L[m - 1] * 100, d.Cma, d.Wm) { CargaVivaMedia = d.W });
            nombres.Add($"c{m}");
        }

        for (var s = 1; s <= d.N + 1; s++)
        {
            nudos.Add($"a{s}");
            anchos.Add(d.B);
        }

        if (d.Ad > 0)
        {
            claros.Add(new ClaroDeFranja(d.Ad * 100, d.Cma, d.Wm) { EsVoladizo = true, CargaVivaMedia = d.W });
            nombres.Add("vd");
            nudos.Add(null);
            anchos.Add(0);
        }

        static ExtremoDeLaFranja Extremo(string t) => t switch
        {
            "ARTICULADO" => ExtremoDeLaFranja.Articulado,
            "EMPOTRADO" => ExtremoDeLaFranja.Empotrado,
            _ => ExtremoDeLaFranja.Monolitico
        };

        // Varilla NINGUNA o separación 0: sin lecho (la hoja lo toma igual).
        MallaDeLosa? Malla(string k) => d.Armado[k].Var == 0 || d.Armado[k].S <= 0 ? null : new MallaDeLosa(CatalogoVarillas.Numero(d.Armado[k].Var), d.Armado[k].S);

        var losa = new LosaEnUnaDireccion
        {
            Espesor = d.H,
            Claros = claros,
            ExtremoIzquierdo = Extremo(d.ExtI),
            ExtremoDerecho = Extremo(d.ExtD),
            AnchosDeApoyo = anchos,
            Concreto = new MaterialConcreto(d.Fc, d.Clase == "CLASE 2" ? ClaseConcreto.Clase2 : ClaseConcreto.Clase1,
                d.Agr == "CALIZO" ? AgregadoGrueso.Calizo : AgregadoGrueso.Basaltico),
            Acero = new MaterialAcero(d.Fy),
            Recubrimiento = d.R,
            Exposicion = d.Exp switch
            {
                "A1" => ExposicionDeLosa.A1, "A2" => ExposicionDeLosa.A2, "B1" => ExposicionDeLosa.B1, "B2" => ExposicionDeLosa.B2,
                "C" => ExposicionDeLosa.C, _ => null
            },
            FactorDeCargaMuerta = d.Fcm,
            FactorDeCargaViva = d.Fcv,
            Metodo = d.Met == "COEFICIENTES" ? MetodoDeAnalisisDeLosa.Coeficientes : MetodoDeAnalisisDeLosa.ElasticoConAlternancia,
            PesoDelConcreto = d.Gc,
            SoportaElementosQueSeDanan = d.Dana == "SI",
            MesesDeCargaSostenida = d.Meses
        };
        var armado = new ArmadoDeLosaEnUnaDireccion
        {
            Inferior = nombres.Select(k => Malla(k)!).ToList(),
            Superior = nudos.Select(k => k is null ? null : Malla(k)).ToList(),
            Temperatura = new MallaDeLosa(CatalogoVarillas.Numero(d.Temperatura.Var), d.Temperatura.S)
        };
        return (losa, armado, nombres, nudos);
    }

    private static Revision? LuRev(ResultadoDeRevision r, string comienzo) =>
        r.Revisiones.FirstOrDefault(x => x.Concepto.StartsWith(comienzo, StringComparison.Ordinal));

    /// <summary>
    /// Compara la hoja con el motor para un juego de datos: los momentos de diseño y los MR de cada
    /// sección, el cortante, el recubrimiento, los espesores mínimos y las flechas, y que cada revisión
    /// de la hoja diga lo mismo que las del motor.
    /// </summary>
    private static (LibroCalculo Libro, ResultadoDeLosaEnUnaDireccion Motor) LuComparar(string caso, DatosLu d, double tolAnalisis = 5e-3)
    {
        var l = LuLibro(d);
        var (losa, armado, claros, nudos) = LuMotor(d);
        var r = DisenoDeLosaEnUnaDireccion.Revisar(losa, armado);
        var errores = l.ValoresDeFormulas("LOSA EN UNA DIRECCION").Concat(l.ValoresDeFormulas("SECCIONES")).Concat(l.ValoresDeFormulas("FLECHAS"))
            .Concat(l.ValoresDeFormulas("ANALISIS")).Count(kv => kv.Value is ErrorExcel e && e.Texto != "#N/A");
        Check($"{caso}: ninguna fórmula da error", errores == 0, $"{errores} con error");

        // Momentos y MR de cada sección (el motor nombra sus claros y nudos con su propio índice).
        for (var i = 0; i < claros.Count; i++)
        {
            var s = r.Secciones.First(x => x.Donde == $"claro {i + 1}, positivo");
            var k = claros[i];

            if (s.Mu > 0)
            {
                CasiRel($"{caso}: Mu+ {k} = {s.Mu / 1e5:0.0000} t·m/m", Num(l, $"lu_mu_{k}") * 1e5, s.Mu, tolAnalisis);
            }
            else
            {
                Casi($"{caso}: Mu+ {k} = 0", Num(l, $"lu_mu_{k}"), 0, 1e-12);
            }

            CasiRel($"{caso}: MR inferior {k} = {s.MR / 1e5:0.0000} t·m/m", Num(l, $"lu_mr_{k}") * 1e5, s.MR, 1e-6);
        }

        for (var j = 0; j < nudos.Count; j++)
        {
            if (nudos[j] is not { } a)
            {
                continue;
            }

            var s = r.Secciones.FirstOrDefault(x => x.Donde == $"apoyo {j + 1}, negativo");
            var mu = s?.Mu ?? 0;

            // Un negativo nulo (un extremo articulado) sale en el motor como ruido de 1e-11 kg-cm.
            if (mu > 1)
            {
                CasiRel($"{caso}: Mu− {a} = {mu / 1e5:0.0000} t·m/m", Num(l, $"lu_mu_{a}") * 1e5, mu, tolAnalisis);
            }
            else
            {
                Casi($"{caso}: Mu− {a} = 0", Num(l, $"lu_mu_{a}") * 1e5, mu, 1);
            }

            if (s is { MR: > 0 })
            {
                CasiRel($"{caso}: MR superior {a} = {s.MR / 1e5:0.0000} t·m/m", Num(l, $"lu_mr_{a}") * 1e5, s.MR, 1e-6);
            }
            else if (s is not null)
            {
                Casi($"{caso}: sin lecho superior en {a}, MR = 0", Num(l, $"lu_mr_{a}"), 0, 1e-12);
            }
        }

        // Cortante, recubrimiento y temperatura.
        var v = LuRev(r, "Cortante a d del paño")!;
        CasiRel($"{caso}: Vu = {v.Valor / 1000:0.0000} t/m", Num(l, "lu_vu") * 1000, v.Valor, tolAnalisis);
        CasiRel($"{caso}: VcR = {v.Limite / 1000:0.0000} t/m", Num(l, "lu_vcr") * 1000, v.Limite, 1e-6);
        CasiRel($"{caso}: recubrimiento mínimo = {LuRev(r, "Recubrimiento libre")!.Limite:0.000} cm", Num(l, "lu_rmin"), LuRev(r, "Recubrimiento libre")!.Limite, 1e-9);
        CasiRel($"{caso}: d del lecho inferior = {r.D:0.000} cm", Num(l, "lu_dinf"), r.D, 1e-12);

        // Espesores mínimos y flechas de cada claro.
        for (var i = 0; i < claros.Count; i++)
        {
            var k = claros[i];
            var f = r.Deflexiones[i];
            CasiRel($"{caso}: h mín {k} = {r.EspesoresMinimos[i]:0.00} cm", Num(l, $"lu_hmin_{k}"), r.EspesoresMinimos[i], 1e-9);
            CasiRel($"{caso}: Ie {k} = {f.InerciaEfectiva:0} cm⁴", Num(l, $"lu_ie_{k}"), f.InerciaEfectiva, 1e-3);
            CasiRel($"{caso}: flecha total {k} = {f.Total:0.0000} cm", Num(l, $"lu_ft_{k}"), f.Total, 1e-3);
            CasiRel($"{caso}: flecha límite {k} = {f.Limite:0.000} cm", Num(l, $"lu_flim_{k}"), f.Limite, 1e-9);
        }

        // Las revisiones: la de la hoja falla si alguna de las del motor de ese tipo falla.
        bool Falla(params string[] comienzos) => r.Revisiones.Any(x => comienzos.Any(c => x.Concepto.StartsWith(c, StringComparison.Ordinal)) && !x.Cumple);
        var pares = new (string Nombre, bool MotorFalla)[]
        {
            ("lu_rv_rec_est", Falla("Recubrimiento libre")),
            ("lu_rv_flex_est", Falla("Flexión")),
            ("lu_rv_amin_est", Falla("Acero mínimo")),
            ("lu_rv_sep_est", Falla("Separación,")),
            ("lu_rv_et_est", Falla("Sección controlada por tensión")),
            ("lu_rv_v_est", Falla("Cortante")),
            ("lu_rv_ast_est", Falla("Acero por contracción")),
            ("lu_rv_st_est", Falla("Separación del acero por temperatura")),
            ("lu_rv_fl_est", Falla("Flecha"))
        };

        foreach (var (n, falla) in pares)
        {
            var t = Txt(l, n);
            Check($"{caso}: {n[..^4]} dice {(falla ? "NO CUMPLE" : "CUMPLE o N/A")} como el motor", falla ? t == "NO CUMPLE" : t is "CUMPLE" or "N/A", $"la hoja dice «{t}»");
        }

        // Para el reporte: los valores principales de la hoja y del motor, lado a lado.
        var muMax = r.Secciones.Where(x => x.Donde.EndsWith("positivo", StringComparison.Ordinal)).Max(x => x.Mu) / 1e5;
        var muMin = r.Secciones.Where(x => x.Donde.EndsWith("negativo", StringComparison.Ordinal)).DefaultIfEmpty().Max(x => x?.Mu ?? 0) / 1e5;
        var ft = r.Deflexiones.Max(x => x.Total / x.Limite);
        LuTabla(caso, "M+ máx (t·m/m)", Num(l, "lu_mpos"), muMax);
        LuTabla(caso, "M− máx (t·m/m)", Num(l, "lu_mneg"), muMin);
        LuTabla(caso, "Vu (t/m)", Num(l, "lu_vu"), v.Valor / 1000);
        LuTabla(caso, "VcR (t/m)", Num(l, "lu_vcr"), v.Limite / 1000);
        LuTabla(caso, "Δ/Δlím que gobierna", Num(l, "lu_rv_fl"), ft);
        Console.WriteLine($"  TABLA | {caso} | estado | {Txt(l, "lu_estado")} | {(r.Cumple ? "CUMPLE" : "NO CUMPLE")} | |");

        var hayFlecha = r.Revisiones.Any(x => x.Concepto.StartsWith("Flecha", StringComparison.Ordinal));
        Check($"{caso}: la flecha se revisa {(hayFlecha ? "(rige)" : "(informativa)")} como en el motor", (Txt(l, "lu_rv_fl_est") != "N/A") == hayFlecha,
            Txt(l, "lu_rv_fl_est"));
        Igual($"{caso}: estado global {(r.Cumple ? "CUMPLE" : "NO CUMPLE")}, como el motor", Txt(l, "lu_estado"), r.Cumple ? "CUMPLE" : "NO CUMPLE");
        return (l, r);
    }

    /// <summary>Un renglón de la tabla de comparación del reporte (no es una comprobación).</summary>
    private static void LuTabla(string caso, string magnitud, double hoja, double motor) =>
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"  TABLA | {caso} | {magnitud} | {hoja:0.0000} | {motor:0.0000} | {(Math.Abs(motor) > 1e-9 ? (hoja - motor) / motor * 100 : 0):0.000} % |"));

    [Seccion(60, "Losa en una dirección: el libro nuevo y su ejemplo contra el motor")]
    private static void LuEjemplo()
    {
        RevisarLibroNuevo(LibroLosaUnaDireccion);

        // El ejemplo del libro: oficinas en Oaxaca, losa de 12 cm, tres claros de 3.00, 3.20 y 3.00 m sobre vigas de 25 cm
        // coladas con la losa y un volado de 1.00 m; CM adicional 180, Wm 250, W 100 kg/m²; con muros divisorios.
        var (l, r) = LuComparar("ejemplo", new DatosLu());
        Check("ejemplo: el motor dice que cumple", r.Cumple, string.Join("; ", r.Fallas));
        Igual("ejemplo: con Wm = 250 ≤ 0.75·468 no se alterna la viva (3.3.2.2.3)", Txt(l, "lu_alt"), "NO");
        Igual("ejemplo: el método es el elástico", Txt(l, "lu_usa"), "ELÁSTICO");

        // A mano: wu = (1.3·468 + 1.5·250)/1 000 = 0.9834 t/m. En el apoyo 1 (monolítico, sin volado) rige el mínimo de la tabla
        // 3.3.3.2, wu·Ln²/24 = 0.9834·2.75²/24 = 0.309873 t·m/m. En el paño del volado de 1.00 m (a 0.125 del eje),
        // wu·0.875²/2 = 0.376458 t·m/m.
        CasiRel("ejemplo: wu = 0.9834 t/m", Num(l, "lu_wu"), 0.9834, 1e-12);
        CasiRel("ejemplo: M− apoyo 1 = wu·Ln²/24 = 0.309873 t·m/m (tabla 3.3.3.2)", Num(l, "lu_mu_a1"), 0.9834 * 2.75 * 2.75 / 24, 1e-9);
        CasiRel("ejemplo: M− apoyo 4 = wu·0.875²/2 = 0.376458 t·m/m (volado)", Num(l, "lu_mu_a4"), 0.9834 * 0.875 * 0.875 / 2, 1e-9);
        // #3 @ 20: As = 0.712557·100/20 = 3.562787 cm²/m, d = 12 − 2 − 0.47625 = 9.52375; a = As·fy/(f''c·b) = 0.704174 cm;
        // MR = 0.9·As·fy·(d − a/2) = 123 517.85 kg-cm/m (ec. 5.2.2.1.1.1, controlada por tensión).
        var asf = Math.PI * 0.9525 * 0.9525 / 4 * 100 / 20;
        var a = asf * 4200 / (212.5 * 100);
        CasiRel("ejemplo: MR de #3 @ 20 = 0.9·As·fy·(d − a/2) = 1.2352 t·m/m", Num(l, "lu_mr_c1") * 1e5, 0.9 * asf * 4200 * (9.52375 - a / 2), 1e-9);
        // Recubrimiento mínimo con A1 y f'c 250: 0.75·25 mm = 1.875 cm (4.13.3.2): gobierna con 2.0/… D/C = 0.9375.
        CasiRel("ejemplo: recubrimiento mínimo = 0.75·2.5 = 1.875 cm", Num(l, "lu_rmin"), 1.875, 1e-12);
        Igual("ejemplo: la revisión que gobierna es el recubrimiento", Txt(l, "lu_gob"), "recubrimiento");

        // Lo informativo del desarrollo (14.4), con las funciones del motor.
        var c = new MaterialConcreto(250);
        var v3 = CatalogoVarillas.Numero(3);
        CasiRel("ejemplo: Ld del #3 inferior (tabla 14.4.2.4) = Desarrollo.Tension", Num(l, "lu_ldi"), Desarrollo.Tension(v3, c, new MaterialAcero()), 1e-9);
        CasiRel("ejemplo: Ldh del #3 superior (14.4.3.1) = Desarrollo.Gancho", Num(l, "lu_ldh"), Desarrollo.Gancho(v3, c, new MaterialAcero()), 1e-9);

        // La gráfica: la envolvente de la hoja _DIAGRAMA llega a los momentos de los apoyos.
        var f = LuLibroConFormato(LibroLosaUnaDireccion).Hoja("LOSA EN UNA DIRECCION")!;
        Check("ejemplo: la gráfica de la envolvente tiene sus cuatro series", f.Graficas.Count == 1 && f.Graficas[0].Series.Count == 4);

        // Los colores de STRUCTURAL DESIGN: la gráfica con los del tema claro y _COLORES con el par del oscuro.
        var colores = f.Graficas.Count == 1 ? f.Graficas[0].Series.Select(s => s.Color.ToUpperInvariant()).ToList() : new List<string>();
        Igual("colores: Mu máx 4D63C4, Mu mín B8282E, MR 334155 (tema claro de STRUCTURAL DESIGN)", string.Join(" ", colores), "4D63C4 B8282E 334155 334155");
        Igual("colores: los pares del tema oscuro (--sb-mpos-stroke, --sb-mneg-stroke, --sb-phi)",
            string.Join(" ", Enumerable.Range(4, 3).Select(k => $"{Celda(l, "_COLORES", $"B{k}")}/{Celda(l, "_COLORES", $"C{k}")}")),
            "4D63C4/7D93EC B8282E/F06A6E 334155/CBD5E1");
    }

    [Seccion(61, "Losa en una dirección: coeficientes de la tabla 3.3.3.2 (la prueba 71 del motor)")]
    private static void LuCoeficientes()
    {
        // Los datos de tools/prueba-diseno/Losas.cs (sección 71): tres claros de 400 sobre vigas de 25 cm, h = 17, CM adicional
        // 150, Wm 250, W 100, monolítica con sus vigas de borde, por coeficientes. #3 @ 15 abajo; arriba #3 @ 20 en los
        // extremos y #4 @ 20 en los interiores; temperatura #3 @ 20. Sin muros divisorios.
        var d = new DatosLu
        {
            N = 3, L = new[] { 4.0, 4.0, 4.0, 4.0, 4.0 }, Ad = 0, H = 17, Exp = "SOLO 4.13.2.2", Met = "COEFICIENTES", Cma = 150, Dana = "NO",
            Temperatura = (3, 20)
        }.ConArmado(("c1", 3, 15), ("c2", 3, 15), ("c3", 3, 15), ("a1", 3, 20), ("a2", 4, 20), ("a3", 4, 20), ("a4", 3, 20));
        var (l, r) = LuComparar("coeficientes", d);
        Igual("coeficientes: se cumplen las condiciones de 3.3.3.1", Txt(l, "lu_cond"), "SI");
        Igual("coeficientes: método usado", Txt(l, "lu_usa"), "COEFICIENTES");
        // A mano (Losas.cs): pp = 408, wu = (1.3·558 + 1.5·250)/100 = 11.004 kg/cm, Ln = 375: extremos wuLn²/14 = 110 531.25;
        // interior wuLn²/16 = 96 714.84; negativo interior wuLn²/10 = 154 743.75; exterior con viga de borde wuLn²/24 = 64 476.56;
        // Vu = 1.15·wu·Ln/2 − wu·d = 2 214.665 kg/m con d = 14.365 (tabla 3.3.3.4).
        CasiRel("coeficientes: M+ extremo = wuLn²/14 = 110 531.25 kg-cm/m", Num(l, "lu_mu_c1") * 1e5, 110_531.25, 1e-9);
        CasiRel("coeficientes: M+ interior = wuLn²/16 = 96 714.84", Num(l, "lu_mu_c2") * 1e5, 96_714.84375, 1e-9);
        CasiRel("coeficientes: M− interior = wuLn²/10 = 154 743.75", Num(l, "lu_mu_a2") * 1e5, 154_743.75, 1e-9);
        CasiRel("coeficientes: M− exterior = wuLn²/24 = 64 476.56", Num(l, "lu_mu_a1") * 1e5, 64_476.5625, 1e-9);
        CasiRel("coeficientes: Vu = 1.15·wu·Ln/2 − wu·d = 2 214.665 kg/m", Num(l, "lu_vu") * 1000, 2_214.665, 1e-6);
        Igual("coeficientes: con h = 17 ≥ L/24 = 16.67 la flecha es informativa", Txt(l, "lu_rv_fl_est"), "N/A");
        Check("coeficientes: el motor dice que cumple", r.Cumple, string.Join("; ", r.Fallas));

        // Claros de 300, 400 y 300 (difieren más de 20 %): no aplica 3.3.3.1 e) y se usa el análisis elástico.
        var (l2, _) = LuComparar("coeficientes con claros dispares", d with { L = new[] { 3.0, 4.0, 3.0, 4.0, 4.0 } });
        Igual("coeficientes con claros dispares: método usado", Txt(l2, "lu_usa"), "ELÁSTICO");
        Check("coeficientes con claros dispares: dice por qué", Txt(l2, "lu_cond").Contains("20 %", StringComparison.Ordinal), Txt(l2, "lu_cond"));
    }

    [Seccion(62, "Losa en una dirección: alternancia de la viva, extremos empotrados y volado izquierdo")]
    private static void LuAlternancia()
    {
        // La prueba 70 del motor (LosAlternancia) hecha con la hoja: tres claros de 400 articulados, sin ancho de apoyo (momentos
        // en el eje), h = 12.5 con γc = 2 400 → peso propio 300 = la muerta; Wm = 500 > 0.75·300: se alterna. Factores 1.0:
        // wD = 3 y wL = 5 kg/cm por metro. A mano: con 0.75 de la viva solo en el claro central, MB = MC = −0.1·3·L² −
        // 0.05·3.75·L² = −78 000 y M al centro = 6.75·400²/8 − 78 000 = 57 000 kg-cm; el claro extremo con toda la carga:
        // MB = −0.1·8·L² = −128 000 y M(160) = 8·160·240/2 − 320·160 = 102 400.
        var d = new DatosLu
        {
            N = 3, L = new[] { 4.0, 4.0, 4.0, 4.0, 4.0 }, Ad = 0, ExtI = "ARTICULADO", ExtD = "ARTICULADO", B = 0, H = 12.5, Cma = 0, Wm = 500,
            W = 200, Fcm = 1.0, Fcv = 1.0, Dana = "NO", Exp = "A2"
        }.ConArmado(("c1", 4, 15), ("c2", 3, 20), ("c3", 4, 15), ("a1", 0, 20), ("a2", 4, 12.5), ("a3", 4, 12.5), ("a4", 0, 20));
        var (l, _) = LuComparar("alternancia", d);
        Igual("alternancia: se alterna la viva (3.3.2.2.5)", Txt(l, "lu_alt"), "SI");
        CasiRel("alternancia: M+ del claro central = 57 000 kg-cm/m (0.75·viva solo en él)", Num(l, "lu_mu_c2") * 1e5, 57_000, 1e-9);
        CasiRel("alternancia: M+ del claro extremo = 102 400 kg-cm/m (carga total)", Num(l, "lu_mu_c1") * 1e5, 102_400, 1e-9);
        CasiRel("alternancia: M− en el primer apoyo interior = 128 000 kg-cm/m", Num(l, "lu_mu_a2") * 1e5, 128_000, 1e-9);
        Casi("alternancia: sin lecho superior en un extremo articulado no hay revisión (Mu = 0)", Num(l, "lu_mu_a1"), 0, 1e-12);

        // Empotrada en los dos extremos, con un volado izquierdo de 1.20 m y otra ductilidad de los datos: grupo A (1.5 y 1.7),
        // f'c 300, cuatro claros, exposición B1.
        var e = new DatosLu
        {
            N = 4, L = new[] { 3.5, 3.8, 3.8, 3.5, 3.0 }, Ai = 1.20, Ad = 0, ExtI = "EMPOTRADO", ExtD = "EMPOTRADO", H = 14, Fc = 300,
            Fcm = 1.5, Fcv = 1.7, Wm = 350, W = 150, Exp = "B1", R = 2.5
        }.ConArmado(("vi", 3, 20), ("c1", 4, 20), ("c2", 4, 20), ("c3", 4, 20), ("c4", 4, 20), ("a1", 4, 15), ("a2", 4, 15), ("a3", 4, 15),
            ("a4", 4, 15), ("a5", 4, 15));
        var (le, re) = LuComparar("empotrada con volado izquierdo", e);
        Igual("empotrada con volado izquierdo: Wm = 350 ≤ 0.75·(180 + 336) = 387, no se alterna", Txt(le, "lu_alt"), "NO");
        Check("empotrada con volado izquierdo: el apoyo 5 (empotrado) lleva negativo", Num(le, "lu_mu_a5") > 0, Num(le, "lu_mu_a5").ToString(CultureInfo.InvariantCulture));
        _ = re;

        // Viva de bodega (Wm = 700) con dos claros desiguales, el izquierdo monolítico y el derecho articulado, y volado derecho:
        // se alterna con el volado.
        var b = new DatosLu
        {
            N = 2, L = new[] { 4.2, 3.6, 3.0, 3.0, 3.0 }, Ad = 1.5, ExtI = "MONOLÍTICO", ExtD = "ARTICULADO", H = 15, Wm = 700, W = 350,
            Cma = 120, Dana = "NO"
        }.ConArmado(("c1", 4, 15), ("c2", 4, 20), ("vd", 3, 20), ("a1", 3, 20), ("a2", 4, 12.5), ("a3", 4, 15));
        var (lb, _) = LuComparar("bodega con volado derecho", b);
        Igual("bodega con volado derecho: se alterna", Txt(lb, "lu_alt"), "SI");
    }

    [Seccion(63, "Losa en una dirección: casos que NO cumplen (la hoja dice NO CUMPLE donde el motor falla)")]
    private static void LuNoCumple()
    {
        var baseCoef = new DatosLu
        {
            N = 3, L = new[] { 4.0, 4.0, 4.0, 4.0, 4.0 }, Ad = 0, H = 17, Exp = "SOLO 4.13.2.2", Met = "COEFICIENTES", Cma = 150, Dana = "NO",
            Temperatura = (3, 20)
        }.ConArmado(("c1", 3, 15), ("c2", 3, 15), ("c3", 3, 15), ("a1", 3, 20), ("a2", 4, 20), ("a3", 4, 20), ("a4", 3, 20));

        // #3 @ 30 abajo: 2.375 cm²/m < 0.0018·100·17 = 3.06 (6.6.6.1.1), aunque su MR sí da el momento (Losas.cs, sección 71).
        var (lp, rp) = LuComparar("#3 @ 30 abajo", baseCoef.ConArmado(("c1", 3, 30), ("c2", 3, 30), ("c3", 3, 30)));
        Check("#3 @ 30 abajo: el motor falla el acero mínimo", !rp.Cumple);
        Igual("#3 @ 30 abajo: la hoja dice NO CUMPLE en el acero mínimo", Txt(lp, "lu_rv_amin_est"), "NO CUMPLE");
        Igual("#3 @ 30 abajo: y la flexión cumple", Txt(lp, "lu_rv_flex_est"), "CUMPLE");
        Igual("#3 @ 30 abajo: el estado de la sección del claro 1", Txt(lp, "lu_est_c1"), "NO CUMPLE");

        // h = 12 (< L/24): la flecha se calcula, rige y no cumple (Losas.cs, sección 71).
        var (ld, rd) = LuComparar("h = 12", baseCoef with { H = 12 });
        Check("h = 12: el motor falla la flecha", rd.Fallas.Any(f => f.Concepto.StartsWith("Flecha", StringComparison.Ordinal)));
        Igual("h = 12: la hoja dice NO CUMPLE en las flechas", Txt(ld, "lu_rv_fl_est"), "NO CUMPLE");

        // Sin lecho superior en un apoyo interior con momento negativo: falta acero (Mu/MR = 99).
        var (ls, rs) = LuComparar("sin acero superior", new DatosLu().ConArmado(("a2", 0, 20)));
        Check("sin acero superior: el motor falla «falta acero superior»", rs.Fallas.Any(f => f.Concepto.Contains("falta acero superior", StringComparison.Ordinal)));
        Igual("sin acero superior: la hoja dice NO CUMPLE en la flexión", Txt(ls, "lu_rv_flex_est"), "NO CUMPLE");
        Casi("sin acero superior: Mu/MR = 99 en el apoyo 2", Num(ls, "lu_dc_a2"), 99, 1e-12);

        // Exposición C con f'c 250 (la tabla no tiene valor: se toma 70 mm) → 0.75·7 = 5.25 cm > 2: el recubrimiento no cumple.
        var (lr, _) = LuComparar("exposición C", new DatosLu { Exp = "C" });
        CasiRel("exposición C: recubrimiento mínimo = 5.25 cm", Num(lr, "lu_rmin"), 5.25, 1e-12);
        Igual("exposición C: NO CUMPLE el recubrimiento", Txt(lr, "lu_rv_rec_est"), "NO CUMPLE");

        // Separación de 40 cm en un claro (> 3h = 36) y temperatura a 50 (> 45).
        var (lsep, _) = LuComparar("separaciones grandes", new DatosLu { Temperatura = (3, 50) }.ConArmado(("c2", 4, 40)));
        Igual("separaciones grandes: NO CUMPLE la separación (6.6.7.1.2)", Txt(lsep, "lu_rv_sep_est"), "NO CUMPLE");
        Igual("separaciones grandes: NO CUMPLE la de temperatura (6.6.7.5.2.1)", Txt(lsep, "lu_rv_st_est"), "NO CUMPLE");
    }

    [Seccion(64, "Losa en una dirección: casos raros (un claro, sin viva, Clase 2, fy ≠ 4 200, separación 0) sin errores")]
    private static void LuRaros()
    {
        // Un claro simplemente apoyado, sin ancho de apoyo: M+ = wu·L²/8 a mano y sin negativos.
        var d = new DatosLu { N = 1, L = new[] { 3.5, 3.0, 3.0, 3.0, 3.0 }, Ad = 0, ExtI = "ARTICULADO", ExtD = "ARTICULADO", B = 0, Dana = "NO" }
            .ConArmado(("c1", 3, 15), ("a1", 0, 20), ("a2", 0, 20));
        var (l, _) = LuComparar("un claro", d);
        CasiRel("un claro: M+ = wu·L²/8 = 0.9834·3.5²/8", Num(l, "lu_mu_c1"), 0.9834 * 3.5 * 3.5 / 8, 1e-9);
        Casi("un claro: sin negativo en los apoyos", Num(l, "lu_mneg"), 0, 1e-12);

        // Sin carga viva (Wm = W = 0): no se alterna y la flecha diferida sale solo con la muerta.
        var (l0, _) = LuComparar("sin carga viva", new DatosLu { Wm = 0, W = 0 });
        Igual("sin carga viva: no se alterna", Txt(l0, "lu_alt"), "NO");

        // Concreto Clase 2 con agregado basáltico y acero de fy = 5 000: Ec = 8 000√f'c, ξ × 2 y el factor 0.4 + fy/7 000.
        var (l2, _) = LuComparar("Clase 2 y fy = 5 000", new DatosLu { Clase = "CLASE 2", Agr = "BASÁLTICO", Fy = 5000, H = 14, Meses = 12 });
        CasiRel("Clase 2 con 12 meses: ξ = 2·1.4 = 2.8 (tabla 13.4.4.1 y 13.4.4.2)", Num(l2, "lu_xi"), 2.8, 1e-12);
        CasiRel("Clase 2: Ec = 8 000√250", Num(l2, "lu_Ec"), 8000 * Math.Sqrt(250), 1e-12);
        CasiRel("fy = 5 000: factor del espesor mínimo 0.4 + 5 000/7 000", Num(l2, "lu_ffy"), 0.4 + 5000.0 / 7000, 1e-12);
        CasiRel("fy = 5 000: εty = fy/Es = 0.0025", Num(l2, "lu_ety"), 0.0025, 1e-12);

        // Separación 0 en un apoyo extremo (el usuario la borra): la hoja lo toma como sin acero, sin #¡DIV/0!.
        var (l0s, r0s) = LuComparar("separación 0 en el apoyo 1", new DatosLu().ConArmado(("a1", 3, 0)));
        Casi("separación 0: As del apoyo 1 = 0", Num(l0s, "lu_as_a1"), 0, 1e-12);
        Check("separación 0: el motor dice que falta acero superior en el apoyo 1", r0s.Fallas.Any(f => f.Concepto.Contains("falta acero", StringComparison.Ordinal)));

        // Cinco claros con volados en los dos lados (todos los lugares de la hoja ocupados).
        var (l5, _) = LuComparar("cinco claros y dos volados", new DatosLu
        {
            N = 5, L = new[] { 3.0, 3.3, 3.1, 3.3, 3.0 }, Ai = 0.8, Ad = 1.1, H = 13, Wm = 400, W = 180
        }.ConArmado(("a5", 3, 20), ("a6", 3, 20)));
        Check("cinco claros y dos volados: el texto del armado cuenta los seis apoyos",
            Txt(l5, "lu_tx_arm").Split(" / ").Length >= 9, Txt(l5, "lu_tx_arm"));
    }

    /// <summary>El libro con su formato (las gráficas), de la carpeta de las hojas.</summary>
    private static LibroConFormato LuLibroConFormato(string archivo) =>
        LibroConFormato.Abrir(RutaDeLibro(archivo));
}
