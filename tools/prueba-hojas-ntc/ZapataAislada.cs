using System.Globalization;
using CadLink.Diseno;
using CadLink.Diseno.Cimentacion;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;

namespace CadLink.Pruebas.HojasNtc;

// ============================================================================
//  ZAPATA AISLADA - NTC 2023.xlsx (tools/hojas_ntc/zapata_aislada.py) CONTRA EL MOTOR
//
//  La hoja hace lo de CadLink.Diseno/Cimentacion (RevisionDeZapataAislada.Revisar): las mismas
//  cuentas en kg y cm, con la reacción del área efectiva (9.3.2.4) para el concreto y el método
//  rígido resuelto por casos (núcleo, triángulo, trapecio con fórmula cerrada y pentágono con
//  Newton) donde el motor itera sobre polígonos. Cada caso escribe los datos en la hoja por su
//  nombre (y las combinaciones en sus renglones), arma la misma zapata para el motor y compara.
//
//  Unidades de la hoja: t, t·m, m (B, L, Df), cm y t/m² (terreno); el motor: kg, kg·cm, cm y kg/cm².
//  Datos comunes del ejemplo: f'c = 250 (f''c = 212.5, √250 = 15.8114), fy = 4 200, r = 7.5 cm,
//  #5: db = 1.5875, ab = 1.97933 cm²; #6: db = 1.905, ab = 2.85023 cm².
// ============================================================================

internal static partial class Programa
{
    private const string LibroZA = "ZAPATA AISLADA - NTC 2023.xlsx";

    /// <summary>Una combinación de diseño como se escribe en la hoja (t, t·m).</summary>
    private sealed record CombZA(string Nombre, bool Sismo, double FC, double P, double Mx, double My, double Vx, double Vy, double? PFav = null);

    /// <summary>Una combinación de servicio (t, t·m).</summary>
    private sealed record ServZA(string Nombre, double P, double Mx, double My, double Vx, double Vy);

    /// <summary>Los datos de la hoja, con los del ejemplo por omisión.</summary>
    private sealed class CasoZA
    {
        public string Posicion = "CENTRAL";
        public double X0, Y0;
        public string Forma = "RECTANGULAR";
        public double Cx = 40, Cy = 60, B = 2.60, L = 2.90, H = 60, Df = 1.50, Hf = 0, Rec = 7.5, Gc = 2.4, Gr = 1.6, Wp = 0.25;
        public double Fc = 250, Fcc = 250, Fy = 4200;
        public string Terreno = "r DE DISEÑO";
        public double R = 30, Qn = 60;
        public string Zona = "I";
        public double Gs = 1.6;
        public string Suelo = "FRICCIONANTE";
        public double Cu = 4, Phi = 30, Gsum;
        public bool Naf;
        public double ProfNaf = 3, Qa = 20, E = 1500, Nu = 0.35;
        public bool Colindante;
        public double Mus = 0.45;
        public bool Aislado;
        public int Nbx = 5, Nby = 5;
        public double Sx = 15, Sy = 15;
        public string Capa = "X";
        public bool Sup;
        public int Nbsx = 4, Nbsy = 4;
        public double Ssx = 20, Ssy = 20;
        public int Nesp = 10, Nbesp = 6;
        public bool Rugosa, SinLambda;

        public List<CombZA> Diseno = new()
        {
            new("1.3CM+1.5CV", false, 1.3, 148.0, 2.1, -1.4, 0.6, -0.4),
            new("1.1(CM+CVa)+Sx+0.3Sy", true, 1.1, 118.0, 3.4, 16.5, 4.2, 1.1, 102.0),
            new("1.1(CM+CVa)+Sx-0.3Sy", true, 1.1, 112.0, -1.9, 16.1, 4.0, -1.3, 96.0),
            new("1.1(CM+CVa)-Sx+0.3Sy", true, 1.1, 104.0, 3.0, -17.2, -4.4, 1.0, 88.0),
            new("1.1(CM+CVa)-Sx-0.3Sy", true, 1.1, 98.0, -2.3, -17.6, -4.6, -1.2, 82.0),
            new("1.1(CM+CVa)+0.3Sx+Sy", true, 1.1, 116.0, 11.8, 4.6, 1.3, 3.6, 100.0),
            new("1.1(CM+CVa)-0.3Sx+Sy", true, 1.1, 110.0, 11.4, -5.6, -1.5, 3.5, 94.0),
            new("1.1(CM+CVa)+0.3Sx-Sy", true, 1.1, 106.0, -10.6, 5.0, 1.4, -3.4, 90.0),
            new("1.1(CM+CVa)-0.3Sx-Sy", true, 1.1, 100.0, -11.0, -5.2, -1.6, -3.5, 84.0),
        };

        public List<ServZA> Servicio = new()
        {
            new("CM+CV", 108.0, 1.5, -1.0, 0.4, -0.3),
            new("CM+CVa+Sx/Q'", 104.0, 1.6, 6.4, 1.6, 0.4),
            new("CM+CVa+Sy/Q'", 104.0, 4.8, 1.2, 0.4, 1.4),
        };

        public bool Circular => Forma == "CIRCULAR";

        public double HxCm => Cx / 2;

        public double HyCm => (Circular ? Cx : Cy) / 2;

        /// <summary>La posición de la columna como la calcula la hoja (al ras del borde o con su desplazamiento).</summary>
        public (double Xc, double Yc) Centro()
        {
            var sx = Posicion is "LINDERO +x" or "ESQUINA +x +y" or "ESQUINA +x -y" ? 1 : Posicion is "LINDERO -x" or "ESQUINA -x +y" or "ESQUINA -x -y" ? -1 : 0;
            var sy = Posicion is "LINDERO +y" or "ESQUINA +x +y" or "ESQUINA -x +y" ? 1 : Posicion is "LINDERO -y" or "ESQUINA +x -y" or "ESQUINA -x -y" ? -1 : 0;
            return (sx != 0 ? sx * ((B * 50) - HxCm) : X0, sy != 0 ? sy * ((L * 50) - HyCm) : Y0);
        }
    }

    /// <summary>Escribe un caso en la hoja: los datos por su nombre y las combinaciones en sus renglones.</summary>
    private static void EscribirZA(LibroCalculo l, CasoZA c)
    {
        static string SiNo(bool b) => b ? "SI" : "NO";
        var datos = new (string Nombre, object Valor)[]
        {
            ("za_pos", c.Posicion), ("za_x0", c.X0), ("za_y0", c.Y0), ("za_forma", c.Forma), ("za_cx", c.Cx), ("za_cy", c.Cy),
            ("za_B", c.B), ("za_L", c.L), ("za_h", c.H), ("za_Df", c.Df), ("za_hf", c.Hf), ("za_rec", c.Rec), ("za_gc", c.Gc),
            ("za_gr", c.Gr), ("za_wp", c.Wp), ("za_fc", c.Fc), ("za_fcc", c.Fcc), ("za_fy", c.Fy), ("za_terr", c.Terreno),
            ("za_r", c.R), ("za_qn", c.Qn), ("za_zona", c.Zona), ("za_gs", c.Gs), ("za_suelo", c.Suelo), ("za_cu", c.Cu),
            ("za_phi", c.Phi), ("za_gsum", c.Gsum), ("za_hnaf", SiNo(c.Naf)), ("za_naf", c.ProfNaf), ("za_qa", c.Qa), ("za_Es", c.E),
            ("za_nu", c.Nu), ("za_colin", SiNo(c.Colindante)), ("za_mus", c.Mus), ("za_aislado", SiNo(c.Aislado)),
            ("za_nbx", (double)c.Nbx), ("za_sx", c.Sx), ("za_nby", (double)c.Nby), ("za_sy", c.Sy), ("za_capa", c.Capa),
            ("za_sup", SiNo(c.Sup)), ("za_nbsx", (double)c.Nbsx), ("za_ssx", c.Ssx), ("za_nbsy", (double)c.Nbsy), ("za_ssy", c.Ssy),
            ("za_nesp", (double)c.Nesp), ("za_nbesp", (double)c.Nbesp), ("za_junta", c.Rugosa ? "RUGOSA 6 mm" : "SIN RUGOSIDAD"),
            ("za_nols", SiNo(c.SinLambda)),
        };

        foreach (var (n, v) in datos)
        {
            Escribir(l, n, v);
        }

        var (hd, fd, cd) = Donde(l, "za_cd_nombre");

        for (var i = 0; i < 12; i++)
        {
            var k = i < c.Diseno.Count ? c.Diseno[i] : null;
            var valores = k is null
                ? new[] { "", "", "", "", "", "", "", "", "" }
                : new[]
                {
                    k.Nombre, k.Sismo ? "SI" : "NO", NumZA(k.FC), NumZA(k.P), NumZA(k.Mx), NumZA(k.My), NumZA(k.Vx), NumZA(k.Vy), k.PFav is double pf ? NumZA(pf) : "",
                };

            for (var j = 0; j < valores.Length; j++)
            {
                EscribirCeldaZA(l, hd, fd + i, cd + j, valores[j]);
            }
        }

        var (hs, fs, cs) = Donde(l, "za_cs_nombre");

        for (var i = 0; i < 6; i++)
        {
            var k = i < c.Servicio.Count ? c.Servicio[i] : null;
            var valores = k is null
                ? new[] { "", "", "", "", "", "" }
                : new[] { k.Nombre, NumZA(k.P), NumZA(k.Mx), NumZA(k.My), NumZA(k.Vx), NumZA(k.Vy) };

            for (var j = 0; j < valores.Length; j++)
            {
                EscribirCeldaZA(l, hs, fs + i, cs + j, valores[j]);
            }
        }
    }

    private static string NumZA(double v) => v.ToString("R", CultureInfo.InvariantCulture);

    private static void EscribirCeldaZA(LibroCalculo l, string hoja, int fila, int col, string texto)
    {
        if (!l.Escribir(hoja, fila, col, texto, out var error))
        {
            throw new InvalidOperationException($"No se pudo escribir «{texto}» en {hoja}!{fila},{col}: {error}");
        }
    }

    /// <summary>El mismo caso para el motor: zapata, armado, combinaciones, terreno y criterios.</summary>
    private static (ZapataAislada Z, ArmadoDeZapata A, List<CargaEnCimentacion> U, TerrenoDeCimentacion T, CriteriosDeZapata C, List<CargaEnCimentacion> S)
        MotorZA(CasoZA c)
    {
        var (xc, yc) = c.Centro();
        var columna = c.Circular ? ElementoSobreZapata.DeDiametro(c.Cx) : ElementoSobreZapata.Rectangular(c.Cx, c.Cy);

        if (Math.Abs(c.Fcc - c.Fc) > 1e-9)
        {
            columna = columna with { Concreto = new MaterialConcreto(c.Fcc) };
        }

        var z = new ZapataAislada
        {
            Nombre = "Z-1", Lx = c.B * 100, Ly = c.L * 100, Espesor = c.H, Desplante = c.Df * 100, Columna = columna,
            PosicionX = xc, PosicionY = yc, BrazoDeLasFuerzas = c.H + c.Hf, Concreto = new MaterialConcreto(c.Fc),
            Acero = new MaterialAcero(c.Fy), Recubrimiento = c.Rec,
        };
        var a = new ArmadoDeZapata
        {
            InferiorX = new ParrillaDeZapata(CatalogoVarillas.Numero(c.Nbx), c.Sx),
            InferiorY = new ParrillaDeZapata(CatalogoVarillas.Numero(c.Nby), c.Sy),
            SuperiorX = c.Sup ? new ParrillaDeZapata(CatalogoVarillas.Numero(c.Nbsx), c.Ssx) : null,
            SuperiorY = c.Sup ? new ParrillaDeZapata(CatalogoVarillas.Numero(c.Nbsy), c.Ssy) : null,
            XEnLaCapaInferior = c.Capa == "X",
            Espigas = c.Nesp > 0 ? new EspigasDeColumna(c.Nesp, CatalogoVarillas.Numero(c.Nbesp)) : null,
        };
        var u = c.Diseno.Select(k => CargaEnCimentacion.EnToneladas(k.Nombre, k.P, k.Mx, k.My, k.Vx, k.Vy) with
        {
            ConSismo = k.Sismo, FactorDePermanentes = k.FC, PFavorable = k.PFav is double pf ? pf * 1000 : null,
        }).ToList();
        var s = c.Servicio.Select(k => CargaEnCimentacion.EnToneladas(k.Nombre, k.P, k.Mx, k.My, k.Vx, k.Vy) with { FactorDePermanentes = 1.0 }).ToList();
        var zona = c.Zona == "III" ? ZonaGeotecnica.III : c.Zona == "II" ? ZonaGeotecnica.II : ZonaGeotecnica.I;
        var t = c.Terreno switch
        {
            "CAPACIDAD NETA" => TerrenoDeCimentacion.ConCapacidadNeta(c.Qn / 10, zona, c.Gs * 1000),
            "PARÁMETROS DEL SUELO" => TerrenoDeCimentacion.ConParametros(new ParametrosDelSuelo
            {
                Comportamiento = c.Suelo == "COHESIVO" ? ComportamientoDelSuelo.Cohesivo : ComportamientoDelSuelo.Friccionante,
                CohesionAparente = c.Cu / 10, AnguloDeFriccion = c.Phi, PesoVolumetrico = c.Gs * 1000, PesoSumergido = c.Gsum * 1000,
                NivelFreatico = c.Naf ? c.ProfNaf * 100 : double.PositiveInfinity,
            }, zona),
            "PRESIÓN ADMISIBLE" => TerrenoDeCimentacion.ConPresionAdmisible(c.Qa / 10, zona: zona),
            _ => TerrenoDeCimentacion.ConResistenciaDeDiseno(c.R / 10, zona: zona),
        };
        var cr = new CriteriosDeZapata
        {
            PesoDelConcreto = c.Gc * 1000, PesoDelRelleno = c.Gr * 1000, CargaSobreElRelleno = c.Wp * 1000,
            FriccionConElSuelo = c.Mus > 0 ? c.Mus : null, ModuloDelSuelo = c.E > 0 ? c.E / 10 : null, PoissonDelSuelo = c.Nu,
            ConstruccionColindante = c.Colindante, FriccionEnLaJunta = c.Rugosa ? 1.0 : 0.6, DespreciarFactorDeTamano = c.SinLambda,
            ElementoAislado = c.Aislado,
        };
        return (z, a, u, t, cr, s);
    }

    private static ResultadoDeZapataAislada RevisarZA(CasoZA c)
    {
        var (z, a, u, t, cr, s) = MotorZA(c);
        return RevisionDeZapataAislada.Revisar(z, a, u, t, cr, s.Count > 0 ? s : null);
    }

    /// <summary>La revisión del motor cuyo concepto empieza así, o null.</summary>
    private static Revision? RevZA(ResultadoDeRevision r, string concepto) =>
        r.Revisiones.FirstOrDefault(x => x.Concepto.StartsWith(concepto, StringComparison.Ordinal));

    /// <summary>La D/C de una revisión de la hoja (su celda C); NaN si dice «—».</summary>
    private static double DcZA(LibroCalculo l, string nombre) => Num(l, nombre);

    /// <summary>Lo que se compara de cada caso, renglón por renglón de la tabla del reporte.</summary>
    private static readonly List<string> ComparacionZA = new();

    /// <summary>La mayor diferencia relativa entre la hoja y el motor de todas las comparaciones.</summary>
    private static double _difMaximaZA;

    private static void CompZA(string caso, string concepto, double hoja, double motor, double tolRel = 1e-6)
    {
        var dif = motor == 0 ? hoja - motor : (hoja - motor) / Math.Abs(motor);

        if (double.IsFinite(dif))
        {
            _difMaximaZA = Math.Max(_difMaximaZA, Math.Abs(dif));
        }

        ComparacionZA.Add(string.Create(CultureInfo.InvariantCulture, $"| {caso} | {concepto} | {hoja:0.####} | {motor:0.####} | {dif:0.0E+0} |"));
        Check($"{caso}: {concepto} = motor ({motor:0.####})",
            double.IsFinite(hoja) && Math.Abs(hoja - motor) <= tolRel * Math.Max(1e-9, Math.Abs(motor)) + 1e-9,
            $"la hoja da {hoja:R} y el motor {motor:R}");
    }

    /// <summary>
    /// Compara con el motor todo lo que la hoja revisa: terreno, punzonamiento, flexión, cortante,
    /// franja central, transferencia y el estado global. Las revisiones que el motor no agrega (porque
    /// no aplican) deben salir N/A en la hoja.
    /// </summary>
    private static void CompararZA(string caso, LibroCalculo l, ResultadoDeZapataAislada r)
    {
        // Terreno: la revisión de capacidad del motor es la peor de la carga de la combinación y de la favorable.
        var cap = RevZA(r, "Capacidad de carga");

        if (cap is not null)
        {
            var hoja = new[] { DcZA(l, "za_rv_cap"), DcZA(l, "za_rv_capf") }.Where(double.IsFinite).DefaultIfEmpty(double.NaN).Max();
            CompZA(caso, "capacidad de carga, D/C (3.4.2.1)", hoja, cap.Indice);
        }
        else
        {
            Igual($"{caso}: sin revisión de capacidad en el motor, la hoja dice N/A", Txt(l, "za_rv_cap") == "—" ? "N/A" : "?", "N/A");
        }

        var conR = r.Presiones.Where(p => p.HayEquilibrio && p.Resistencia is not null).ToList();

        if (conR.Count > 0)
        {
            var peor = conR.MaxBy(p => p.PresionEfectiva / p.Resistencia!.R)!;
            CompZA(caso, "ΣQ·FC de la que rige (t)", Num(l, "za_cap_PT"), peor.CargaTotal / 1000);
            CompZA(caso, "ex de la que rige (cm)", Num(l, "za_cap_ex"), peor.Ex);
            CompZA(caso, "ey de la que rige (cm)", Num(l, "za_cap_ey"), peor.Ey);
            CompZA(caso, "ΣQ·FC/A' (t/m²)", Num(l, "za_cap_q"), peor.PresionEfectiva * 10);
            CompZA(caso, "r (t/m²)", Num(l, "za_cap_r"), peor.Resistencia!.R * 10);
        }

        var rigidas = r.Presiones.Where(p => double.IsFinite(p.PresionMaximaLineal)).ToList();

        if (rigidas.Count > 0)
        {
            CompZA(caso, "qmáx del método rígido, diseño (t/m²)", Num(l, "za_rig_qmax"), rigidas.Max(p => p.PresionMaximaLineal) * 10);
        }

        var serv = r.PresionesDeServicio.Where(p => double.IsFinite(p.PresionMaximaLineal)).ToList();

        if (serv.Count > 0)
        {
            CompZA(caso, "qmáx del método rígido, servicio (t/m²)", Num(l, "za_srv_qmax"), serv.Max(p => p.PresionMaximaLineal) * 10);
        }

        if (r.Asentamiento is double delta)
        {
            CompZA(caso, "asentamiento inmediato (cm)", Num(l, "za_delta"), delta);
        }

        foreach (var (nombre, concepto) in new[]
                 {
                     ("za_rv_desl", "Deslizamiento"), ("za_rv_adm", "Presión de contacto de servicio"), ("za_rv_asent", "Asentamiento"),
                     ("za_rv_exc", "Excentricidad de la resultante"),
                 })
        {
            var m = RevZA(r, concepto);

            if (m is not null)
            {
                CompZA(caso, $"{concepto.ToLowerInvariant()}, D/C", DcZA(l, nombre), m.Indice);
            }
        }

        var equilibrio = r.Revisiones.Count(x => x.Concepto.StartsWith("Equilibrio", StringComparison.Ordinal));
        CompZA(caso, "combinaciones sin equilibrio", Num(l, "za_rv_eq"), equilibrio);

        // Punzonamiento.
        if (r.Punzonamiento is { } pz)
        {
            CompZA(caso, "punzonamiento: bo (cm)", Num(l, "za_pz_bo"), pz.Seccion.Bo);
            CompZA(caso, "punzonamiento: Vu (t)", Num(l, "za_pz_V"), pz.Vu / 1000);
            CompZA(caso, "punzonamiento: vu máx (kg/cm²)", Num(l, "za_pz_vmax"), pz.EsfuerzoMaximo);
            CompZA(caso, "punzonamiento: vcR (kg/cm²)", Num(l, "za_pz_vcr"), pz.Resistencia);
            CompZA(caso, "punzonamiento, D/C", DcZA(l, "za_rv_pz"), pz.EsfuerzoMaximo / pz.Resistencia);
            Igual($"{caso}: punzonamiento, la misma combinación", Txt(l, "za_pz_comb"), pz.Combinacion);
        }

        foreach (var dd in new[] { "x", "y" })
        {
            var bl = RevZA(r, $"Acero en blosa por cortante en dos direcciones, varillas en {dd}");

            if (bl is not null)
            {
                CompZA(caso, $"acero en blosa en {dd}, requerido (cm²)", Num(l, "za_blr" + dd), bl.Limite);
                CompZA(caso, $"acero en blosa en {dd}, colocado (cm²)", Num(l, "za_blc" + dd), bl.Valor);
            }
            else
            {
                Igual($"{caso}: sin acero en blosa en {dd} en el motor, la hoja dice N/A", Txt(l, "za_rv_bl" + dd), "—");
            }

            // Flexión.
            var f = dd == "x" ? r.FlexionEnX : r.FlexionEnY;

            if (f is not null)
            {
                CompZA(caso, $"Mu inferior en {dd} (t·m)", Num(l, "za_Mu" + dd), f.MuInferior / 1e5);
                CompZA(caso, $"Mu superior en {dd} (t·m)", Num(l, "za_Ms" + dd), f.MuSuperior / 1e5);
                CompZA(caso, $"As colocado en {dd} (cm²)", Num(l, "za_Asc" + dd), f.AceroColocado);
                CompZA(caso, $"MR en {dd} (t·m)", Num(l, "za_f" + dd + "_MR"), f.MomentoResistente / 1e5);
                CompZA(caso, $"MR del concreto simple en {dd} (t·m)", Num(l, "za_Mcs" + dd), f.MomentoDelConcretoSimple / 1e5);

                if (f.AceroPorFlexion is double asf)
                {
                    CompZA(caso, $"As por flexión en {dd} (cm²)", Num(l, "za_Asr" + dd), asf);
                }

                var et = RevZA(r, $"Sección controlada por tensión, varillas en {dd}");
                CompZA(caso, $"εt en {dd}", Num(l, "za_f" + dd + "_et"), et!.Valor);
                var an = r.Revisiones.FirstOrDefault(x => x.Concepto.StartsWith("Longitud para desarrollar", StringComparison.Ordinal)
                                                         && x.Concepto.EndsWith("parrilla inferior en " + dd, StringComparison.Ordinal));

                if (an is not null)
                {
                    CompZA(caso, $"anclaje de la parrilla en {dd}, D/C", DcZA(l, "za_rv_an" + dd), an.Indice);
                }

                var neg = RevZA(r, $"Momento negativo en la cara, varillas en {dd}");

                if (neg is not null)
                {
                    CompZA(caso, $"momento negativo sin parrilla superior en {dd}, D/C", DcZA(l, "za_rv_ms" + dd), neg.Indice);
                }

                var sup = RevZA(r, $"Flexión en la cara, varillas en {dd} (lecho superior)");

                if (sup is not null)
                {
                    CompZA(caso, $"flexión del lecho superior en {dd}, D/C", DcZA(l, "za_rv_fs" + dd), sup.Indice);
                }
            }

            // Cortante en una dirección.
            var v = dd == "x" ? r.CortanteEnX : r.CortanteEnY;

            if (v is not null)
            {
                CompZA(caso, $"Vu a d de la cara en {dd} (t)", Num(l, "za_Vu" + dd), v.Vu / 1000);
                CompZA(caso, $"VcR en {dd} (t)", Num(l, "za_VcR" + dd), v.VcR / 1000);
            }
            else if (r.Punzonamiento is not null)
            {
                Igual($"{caso}: sin cortante en una dirección en {dd} en el motor, la hoja dice N/A", Txt(l, "za_rv_v" + dd), "—");
            }
        }

        var fr = RevZA(r, "Acero en la franja central");

        if (fr is not null)
        {
            CompZA(caso, "franja central, colocado (cm²)", Num(l, "za_fr_col"), fr.Valor);
            CompZA(caso, "franja central, requerido (cm²)", Num(l, "za_fr_g") * Num(l, "za_fr_tot"), fr.Limite);
        }

        if (r.Aplastamiento is { } ap)
        {
            CompZA(caso, "A2 (cm²)", Num(l, "za_A2"), ap.A2, 1e-6);
            CompZA(caso, "BR (t)", Num(l, "za_BR"), ap.BR / 1000);
        }

        foreach (var (nombre, concepto) in new[]
                 {
                     ("za_rv_apl", "Compresión en la interfaz"), ("za_rv_esp", "Acero que cruza la interfaz"), ("za_rv_fri", "Cortante por fricción"),
                     ("za_rv_ane", "Longitud para anclar las espigas"), ("za_rv_ten", "Tensión en la interfaz"),
                 })
        {
            var m = RevZA(r, concepto);

            if (m is not null)
            {
                CompZA(caso, $"{concepto.ToLowerInvariant()}, D/C", DcZA(l, nombre), m.Indice);
            }
        }

        Igual($"{caso}: estado global igual al del motor", Txt(l, "za_rv_cap") is not null ? EstadoZA(l) : "", r.Cumple ? "CUMPLE" : "NO CUMPLE");
    }

    /// <summary>El estado global de la hoja (la celda C del primer renglón del RESULTADO).</summary>
    private static string EstadoZA(LibroCalculo l)
    {
        var (h, _, _) = Donde(l, "za_nombre");
        return Convert.ToString(l.Valor(h, 7, 3), CultureInfo.InvariantCulture) ?? string.Empty;
    }

    /// <summary>Las revisiones de la hoja que dicen NO CUMPLE (su texto en B).</summary>
    private static List<string> FallasZA(LibroCalculo l)
    {
        var (h, _, _) = Donde(l, "za_nombre");
        var res = new List<string>();

        for (var f = 1; f <= 400; f++)
        {
            if (Equals(l.Valor(h, f, 4), "NO CUMPLE"))
            {
                res.Add(Convert.ToString(l.Valor(h, f, 2), CultureInfo.InvariantCulture) ?? string.Empty);
            }
        }

        return res;
    }

    private static void CasoContraElMotorZA(string titulo, CasoZA c, bool? esperaCumple = null)
    {
        var l = Calculo(LibroZA);
        EscribirZA(l, c);
        var r = RevisarZA(c);
        CompararZA(titulo, l, r);

        if (esperaCumple is bool e)
        {
            Igual($"{titulo}: {(e ? "CUMPLE" : "NO CUMPLE")}", EstadoZA(l), e ? "CUMPLE" : "NO CUMPLE");
        }

        Console.WriteLine($"     hoja, no cumplen: {string.Join("; ", FallasZA(l))}");
        Console.WriteLine($"     motor, no cumplen: {string.Join("; ", r.Fallas.Select(x => x.Concepto))}");
    }

    // ============================================================================

    [Seccion(30, "ZAPATA AISLADA: el libro nuevo y su ejemplo contra el motor")]
    private static void ZaEjemplo()
    {
        RevisarLibroNuevo(LibroZA, minimoDeDatos: 20);
        var l = Calculo(LibroZA);
        var c = new CasoZA();
        var r = RevisarZA(c);
        CompararZA("ejemplo", l, r);
        Igual("ejemplo: CUMPLE (como el motor)", EstadoZA(l), "CUMPLE");
        Igual("ejemplo: zapata central", Txt(l, "za_tipo"), "CENTRAL");
        Check("ejemplo: el motor tampoco encuentra fallas", r.Cumple, string.Join("; ", r.Fallas));

        // A mano, la combinación 1.3CM + 1.5CV: zapata 0.0024·60·260·290 = 10 857.6 kg y piso 0.025·(75 400 − 2 400) = 1 825 kg
        // con FC = 1.3, relleno 0.0016·90·73 000 = 10 512 kg con FC = 1 (NTC-Cimentaciones 3.3.1):
        // ΣQ·FC = 148 000 + 1.3·12 682.6 + 10 512 = 174 999.38 kg. My en el fondo = −140 000 + 600·60 = −104 000 kg·cm → ex = −0.59429 cm;
        // Mx = 210 000 − 400·60 = 186 000 → ey = 1.06286 cm; B' = 258.8114, L' = 287.8743 cm (3.4.2.3.7):
        // q = 174 999.38/(258.8114·287.8743) = 2.348823 kg/cm² = 23.4882 t/m² ≤ r = 30 (3.4.2.1).
        CasiRel("a mano: ΣQ·FC de 1.3CM+1.5CV = 174.99938 t", Num(l, "za_cap_PT"), 174.99938, 1e-9);
        CasiRel("a mano: ΣQ·FC/A' = 23.48823 t/m² (3.4.2.1)", Num(l, "za_cap_q"), 23.488225, 1e-6);
        // Flexión en x, cara −x (x = −20): el área efectiva va de −130 a 128.81 y cubre todo el volado de 110 cm, así que
        // Mu = (ΣQ/B' − w·Ly)·110²/2 con w = 1.3·0.0024·60 + 0.0016·90 + 1.3·0.025 = 0.3637 kg/cm² (9.4.7.6):
        // (676.1656 − 105.473)·6 050 = 3 452 690 kg·cm = 34.5269 t·m (la de la cara +x da 33.65 t·m, la reacción no llega al borde +x).
        CasiRel("a mano: Mu en x = 34.52690 t·m (9.4.7.6)", Num(l, "za_Mux"), 34.526902, 1e-6);
        // MR con 20#5 = 39.5865 cm² en 290 cm: a = 39.5865·4 200/(212.5·290) = 2.69797 cm, MR = 0.9·As·fy·(51.70625 − 1.34898)
        // = 75.3531 t·m (5.2.2.1.1.1, controlada por tensión).
        CasiRel("a mano: MR en x = 75.3531 t·m", Num(l, "za_fx_MR"), 0.9 * 39.586522 * 4200 * (51.70625 - (39.586522 * 4200 / (212.5 * 290) / 2)) / 1e5, 1e-6);

        // Los colores de STRUCTURAL DESIGN (index.css y PALETA_ZAPATA_APP): la planta con los del tema claro y
        // _COLORES con el par del oscuro.
        var planta = LibroConFormato.Abrir(RutaDeLibro(LibroZA)).Hoja("ZAPATA AISLADA")!.Graficas.SelectMany(g => g.Series)
            .Select(s => s.Color.ToUpperInvariant()).ToList();
        Igual("colores: zapata, columna, área efectiva, punzonamiento, cortante y resultante (tema claro de STRUCTURAL DESIGN)",
            string.Join(" ", planta), "5B6470 66768C C2410C DC2626 29A9D6 4D63C4");
        Igual("colores: los pares del tema oscuro",
            string.Join(" ", Enumerable.Range(4, 6).Select(k => $"{Celda(l, "_COLORES", $"B{k}")}/{Celda(l, "_COLORES", $"C{k}")}")),
            "5B6470/5B6470 66768C/93A1B8 C2410C/C2410C DC2626/DC2626 29A9D6/38BDF8 4D63C4/7D93EC");

        // La hoja ETABS: lo que CadLinkZapatas.bas (los botones de CadLink que la llenan) conoce de ella. Si
        // zapata_aislada.py la cambia, el módulo tiene que cambiar con ella.
        var formato = LibroConFormato.Abrir(RutaDeLibro(LibroZA));
        Check("zapata, hojas: ZAPATA AISLADA, COMBINACIONES y ETABS se ven; _COMB, _PUNZ, _AUX, _COLORES y _FUERZAS no",
            formato.Hojas.Where(h => !h.Oculta).Select(h => h.Nombre).SequenceEqual(new[] { "ZAPATA AISLADA", "COMBINACIONES", "ETABS" })
            && new[] { "_COMB", "_PUNZ", "_AUX", "_COLORES", "_FUERZAS" }.All(x => formato.Hojas.Any(h => h.Nombre == x && h.Oculta)),
            string.Join(", ", formato.Hojas.Select(h => h.Nombre + (h.Oculta ? " (oculta)" : ""))));
        var enc = new[] { "Zapata", "Columna", "Nudo", "Piso", "X (m)", "Y (m)", "Forma", "cx (cm)", "cy (cm)", "f'c de la columna (kg/cm²)", "Posición", "B (m)", "L (m)",
            "h (cm)", "Varilla en x (#)", "sx (cm)", "Varilla en y (#)", "sy (cm)", "Pu máx (t)" };
        var res = new[] { "Resultado", "Presión (t/m²)", "Capacidad (t/m²)", "D/C terreno", "D/C punzonamiento", "D/C cortante", "D/C flexión", "Revisión que gobierna",
            "Revisiones que no cumplen" };
        var hojaEtabs = formato.Hoja("ETABS")!;
        Check("zapata, ETABS: los encabezados de B15 a T15 y de V15 a AD15 (y de AF15 a AN15, ocultas) son los que conoce CadLinkZapatas",
            enc.Select((t, j) => Equals(Celda(l, "ETABS", LibroConFormato.NombreColumna(2 + j) + "15"), t)).All(x => x)
            && res.Select((t, j) => Equals(Celda(l, "ETABS", LibroConFormato.NombreColumna(22 + j) + "15"), t) && Equals(Celda(l, "ETABS", LibroConFormato.NombreColumna(32 + j) + "15"), t)).All(x => x)
            && Enumerable.Range(32, 9).All(c => hojaEtabs.AnchoColumna(c) < 0.01));
        Check("zapata, ETABS: en AO15, oculta, «Medidas que escribió CadLink» (lo que CadLinkZapatas escribió de B, L, h, sx y sy en cada renglón; «PROPONER LAS ZAPATAS» no toca lo que cambió el usuario)",
            Equals(Celda(l, "ETABS", "AO15"), "Medidas que escribió CadLink") && hojaEtabs.AnchoColumna(41) < 0.01 && l.Valor("ETABS", 16, 41) is null
            && l.Valor("ETABS", 15, 42) is null);
        Check("zapata, ETABS: V16:AD1015 muestran lo de AF16:AN1015 (mil zapatas con fórmula) y el área de impresión llega a la primera (A1:AD16)",
            Enumerable.Range(0, 9).All(j => l.EsFormula("ETABS", 16, 22 + j) && l.EsFormula("ETABS", 1015, 22 + j)) && !l.EsFormula("ETABS", 1016, 22)
            && Equals(l.Valor("ETABS", 16, 22), string.Empty) && formato.Info("ETABS")?.AreaDeImpresion.SingleOrDefault().ToString() == "A1:AD16",
            string.Join(",", formato.Info("ETABS")?.AreaDeImpresion.Select(a => a.ToString()) ?? Array.Empty<string>()));
        Check("zapata, ETABS: la forma, la posición y las varillas de cada renglón se eligen de una lista (las de ZAPATA AISLADA)",
            l.Opciones("ETABS", 16, 8)?.SequenceEqual(new[] { "RECTANGULAR", "CIRCULAR" }) == true && l.Opciones("ETABS", 1015, 12)?.Count == 9
            && l.Opciones("ETABS", 500, 16)?.Contains("5") == true && l.Opciones("ETABS", 16, 18)?.Contains("8") == true && l.Opciones("ETABS", 16, 13) is null);
        Check("zapata, ETABS: las combinaciones del grupo B se usan por omisión (las de la hoja ETABS de MUROS), la de servicio es CM + CVMAX, y las de sismo y su FC traen las del ejemplo",
            Txt(l, "za_etcomb") == "ENVOL X DIN, ENVOL Y DIN, 1.3 CM + 1.5 CVMAX, 1.4 CARGA MAX" && Txt(l, "za_etserv") == "CM + CVMAX"
            && Txt(l, "za_etsis") == "ENVOL X DIN, ENVOL Y DIN" && Txt(l, "za_etfc").StartsWith("1.3 CM + 1.5 CVMAX = 1.3", StringComparison.Ordinal), Txt(l, "za_etcomb"));
        Check("zapata, _FUERZAS: los encabezados de B4 a K4", new[] { "Nudo", "Combinación", "Tipo", "Paso", "F1 (t)", "F2 (t)", "F3 (t)", "M1 (t·m)", "M2 (t·m)", "M3 (t·m)" }
            .Select((t, j) => Equals(Celda(l, "_FUERZAS", LibroConFormato.NombreColumna(2 + j) + "4"), t)).All(x => x));
        Igual("zapata: za_estado es el estado global de la hoja", Txt(l, "za_estado"), EstadoZA(l));
    }

    [Seccion(31, "ZAPATA AISLADA: de lindero (la del motor, NO cumple sola) y otra con sismo en las dos direcciones")]
    private static void ZaLindero()
    {
        // El caso de la prueba 63 del motor: 150 × 250 × 50, Df = 100, columna de 40 × 40 al ras del borde +x (xc = 55),
        // P = 60 t, r = 2.5 kg/cm² = 25 t/m², elemento aislado. A mano (prueba 63): ΣQFc = 60 000 + 1.3·4 500 + 0.0016·50·35 900
        // = 68 722 kg; el relleno no está sobre la columna (Δ = 0.0016·50·1 600 = 128 kg en x = 55): ex = 59 872·55/68 722
        // = 47.9171 cm > Lx/6 = 25; B' = 54.166 cm; q = 68 722/(54.166·250) = 5.0749 kg/cm² = 50.749 t/m² > 25: NO CUMPLE;
        // método rígido: contacto 3(75 − 47.917) = 81.25 cm (54 %), qmáx = 6.7666 kg/cm².
        var c = new CasoZA
        {
            Posicion = "LINDERO +x", Cx = 40, Cy = 40, B = 1.5, L = 2.5, H = 50, Df = 1.0, Wp = 0, R = 25, E = 0, Mus = 0, Aislado = true,
            Nesp = 0,
        };
        c.Diseno.Clear();
        c.Servicio.Clear();
        c.Diseno.Add(new CombZA("1.3CM+1.5CV", false, 1.3, 60, 0, 0, 0, 0));
        var l = Calculo(LibroZA);
        EscribirZA(l, c);
        var r = RevisarZA(c);
        CompararZA("lindero del motor", l, r);
        Igual("lindero del motor: tipo LINDERO", Txt(l, "za_tipo"), "LINDERO");
        CasiRel("lindero del motor: a mano, ΣQ·FC/A' = 50.749 t/m²", Num(l, "za_cap_q"), 50.749395, 1e-6);
        CasiRel("lindero del motor: a mano, 54 % en contacto", Num(l, "za_fracmin"), 0.54165769, 1e-6);
        CasiRel("lindero del motor: a mano, qmáx rígido = 67.666 t/m²", Num(l, "za_rig_qmax"), 67.665859, 1e-6);
        Igual("lindero del motor: NO CUMPLE la capacidad de carga", Txt(l, "za_rv_cap") is { Length: > 0 } && Num(l, "za_rv_cap") > 1 ? "NO CUMPLE" : "?", "NO CUMPLE");
        Check("lindero del motor: NO CUMPLE el tercio medio (elemento aislado)", FallasZA(l).Any(f => f.Contains("tercio medio", StringComparison.Ordinal)));
        Igual("lindero del motor: NO CUMPLE en conjunto", EstadoZA(l), "NO CUMPLE");
        Check("lindero del motor: el motor tampoco", !r.Cumple);

        // De lindero con sismo: 1.70 × 2.80 × 60 con la columna de 40 × 60 al ras del borde −x, r = 30 t/m² y sismo en las dos
        // direcciones. La excentricidad de la carga de la columna deja un área efectiva chica: no cumple la capacidad de carga
        // (sin trabe de liga), igual que en el motor, y su punzonamiento es el de borde (tres lados, αs = 30).
        var c2 = new CasoZA { Posicion = "LINDERO -x", B = 1.70, L = 2.80, H = 60, R = 30 };
        c2.Diseno.Clear();
        c2.Diseno.AddRange(new[]
        {
            new CombZA("1.3CM+1.5CV", false, 1.3, 70, 1.0, 0.5, 0.2, 0.1),
            new CombZA("1.1(CM+CVa)+Sx+0.3Sy", true, 1.1, 58, 2.1, 6.5, 2.2, 0.6, 50),
            new CombZA("1.1(CM+CVa)-Sx-0.3Sy", true, 1.1, 50, -1.5, -6.8, -2.3, -0.6, 44),
            new CombZA("1.1(CM+CVa)+0.3Sx+Sy", true, 1.1, 56, 7.2, 2.0, 0.7, 2.1, 49),
            new CombZA("1.1(CM+CVa)-0.3Sx-Sy", true, 1.1, 52, -7.0, -2.1, -0.7, -2.2, 45),
        });
        c2.Servicio.Clear();
        c2.Servicio.Add(new ServZA("CM+CV", 52, 0.8, 0.4, 0.1, 0.1));
        CasoContraElMotorZA("lindero con sismo", c2);
    }

    [Seccion(32, "ZAPATA AISLADA: de esquina y central con momentos en las dos direcciones (método rígido con levantamiento)")]
    private static void ZaEsquinaYBiaxial()
    {
        // De esquina: 1.80 × 1.80 × 50, columna de 40 × 40 al ras de +x y +y. Con P sola la resultante queda en la diagonal y
        // el contacto es un triángulo (caso 2 de la hoja): catetos 4s y 4t, qmáx = 6·q0/(16·s·t).
        var c = new CasoZA { Posicion = "ESQUINA +x +y", Cx = 40, Cy = 40, B = 1.8, L = 1.8, H = 50, R = 30 };
        c.Diseno.Clear();
        c.Diseno.AddRange(new[]
        {
            new CombZA("1.3CM+1.5CV", false, 1.3, 32, 0.5, 0.5, 0, 0),
            new CombZA("1.1(CM+CVa)+Sx+0.3Sy", true, 1.1, 26, 0.9, 2.5, 0.8, 0.3, 23),
        });
        c.Servicio.Clear();
        c.Servicio.Add(new ServZA("CM+CV", 24, 0.3, 0.3, 0, 0));
        CasoContraElMotorZA("esquina", c);

        // Central con momentos grandes en las dos direcciones: parte de la zapata se levanta (pentágono o trapecio).
        var c2 = new CasoZA { B = 2.2, L = 2.4, H = 55, R = 35 };
        c2.Diseno.Clear();
        c2.Diseno.AddRange(new[]
        {
            new CombZA("1.3CM+1.5CV", false, 1.3, 90, 4, 3, 1, 1),
            new CombZA("1.1(CM+CVa)+Sx+0.3Sy", true, 1.1, 70, 9, 24, 6, 2, 60),
            new CombZA("1.1(CM+CVa)+0.3Sx+Sy", true, 1.1, 68, 26, 8, 2, 6, 58),
            new CombZA("1.1(CM+CVa)-Sx-0.3Sy", true, 1.1, 60, -10, -26, -6, -2, 52),
        });
        c2.Servicio.Clear();
        c2.Servicio.AddRange(new[] { new ServZA("CM+CV", 66, 3, 2, 0.5, 0.5), new ServZA("CM+CVa+S", 62, 14, 15, 3, 3) });
        CasoContraElMotorZA("central biaxial", c2);

        // De esquina con la resultante a 0.1 de los dos bordes (2.0 × 2.0, P = 40 t, Mx = My = 8 t·m: ex/B = ey/L = 0.405). El
        // método rígido del motor no convergía con la resultante tan cerca del borde y la zapata salía «sin equilibrio» (y sin
        // revisión de capacidad); la hoja daba la presión. Ahora los dos dan lo mismo y hay equilibrio.
        var c3 = new CasoZA { Posicion = "ESQUINA +x +y", Cx = 40, Cy = 40, B = 2.0, L = 2.0, H = 50, Df = 1.0, Wp = 0, R = 60, E = 0, Mus = 0 };
        c3.Diseno.Clear();
        c3.Diseno.Add(new CombZA("1.1(CM+CVa)+Sx+Sy", true, 1.3, 40, 8, 8, 0, 0));
        c3.Servicio.Clear();
        c3.Servicio.Add(new ServZA("CM+CV+S", 40, 8, 8, 0, 0));
        CasoContraElMotorZA("esquina con la resultante junto a la esquina", c3);
        var r3 = RevisarZA(c3);
        Check("esquina junto a la esquina: el motor tiene equilibrio en diseño y en servicio (antes no)",
            r3.Presiones.All(p => p.HayEquilibrio) && r3.PresionesDeServicio.All(p => p.HayEquilibrio && double.IsFinite(p.PresionMaximaLineal)));
        Check("esquina junto a la esquina: sin la revisión de equilibrio que no cumple", RevZA(r3, "Equilibrio") is null);
    }

    [Seccion(33, "ZAPATA AISLADA: casos que NO cumplen (punzonamiento y capacidad de carga) donde el motor dice que fallan")]
    private static void ZaNoCumple()
    {
        // Punzonamiento: la del ejemplo con h = 35 cm (d ≈ 26 cm).
        var c = new CasoZA { H = 35 };
        var l = Calculo(LibroZA);
        EscribirZA(l, c);
        var r = RevisarZA(c);
        CompararZA("punzonamiento", l, r);
        Check("punzonamiento: el motor dice que no cumple", !RevZA(r, "Cortante en dos direcciones")!.Cumple);
        Check("punzonamiento: la hoja dice NO CUMPLE", FallasZA(l).Any(f => f.Contains("punzonamiento", StringComparison.Ordinal)), string.Join("; ", FallasZA(l)));
        Igual("punzonamiento: NO CUMPLE en conjunto", EstadoZA(l), "NO CUMPLE");

        // Capacidad de carga: la del ejemplo con r = 18 t/m².
        var c2 = new CasoZA { R = 18 };
        var l2 = Calculo(LibroZA);
        EscribirZA(l2, c2);
        var r2 = RevisarZA(c2);
        CompararZA("capacidad", l2, r2);
        Check("capacidad: el motor dice que no cumple", !RevZA(r2, "Capacidad de carga")!.Cumple);
        Check("capacidad: la hoja dice NO CUMPLE", FallasZA(l2).Any(f => f.Contains("Capacidad de carga", StringComparison.Ordinal)));

        // Sin equilibrio: una combinación con la resultante fuera de la zapata (My enorme).
        var c3 = new CasoZA();
        c3.Diseno.Add(new CombZA("volteo", true, 1.1, 20, 0, 80, 0, 0));
        var l3 = Calculo(LibroZA);
        EscribirZA(l3, c3);
        var r3 = RevisarZA(c3);
        CompararZA("sin equilibrio", l3, r3);
        Check("sin equilibrio: la hoja cuenta la combinación sin equilibrio", Num(l3, "za_rv_eq") >= 1);
    }

    [Seccion(34, "ZAPATA AISLADA: el terreno con capacidad neta, con parámetros del suelo (cohesivo y friccionante) y como presión admisible")]
    private static void ZaTerreno()
    {
        // Capacidad neta qn = 60 t/m² en la zona II: central → FR = 0.65; r = 0.65·6.0 + 0.0016·150 = 4.14 kg/cm² (3.3.3, 3.3.4).
        var neta = new CasoZA { Terreno = "CAPACIDAD NETA", Qn = 60, Zona = "II" };
        var l = Calculo(LibroZA);
        EscribirZA(l, neta);
        CompararZA("capacidad neta", l, RevisarZA(neta));
        CasiRel("capacidad neta: a mano, r = 0.65·60 + 1.6·1.5 = 41.4 t/m²", Num(l, "za_cap_r"), 41.4, 1e-9);

        // De lindero en la zona II con Df < 5 m: FR = 0.35 (3.3.3.a).
        var netaL = new CasoZA { Terreno = "CAPACIDAD NETA", Qn = 90, Zona = "II", Posicion = "LINDERO +y", B = 2.4, L = 2.0 };
        CasoContraElMotorZA("capacidad neta de lindero", netaL);

        // Cohesivo (ec. 3.4.2.3.2), zona II: r = cu·Nc·FR + pv con Nc = 5.14(1 + 0.25Df/B' + 0.25B'/L')(1 − tan δ)² por combinación.
        var coh = new CasoZA { Terreno = "PARÁMETROS DEL SUELO", Suelo = "COHESIVO", Cu = 9, Zona = "II", Gs = 1.7 };
        CasoContraElMotorZA("cohesivo", coh);

        // Friccionante (ec. 3.4.2.3.3) con el nivel freático a 2.0 m (abajo del desplante: γ entre γ' y γm, 3.4.2.3.5) y arriba (1.0 m).
        var fri = new CasoZA { Terreno = "PARÁMETROS DEL SUELO", Suelo = "FRICCIONANTE", Phi = 28, Gs = 1.75, Naf = true, ProfNaf = 2.0 };
        CasoContraElMotorZA("friccionante con agua abajo", fri);
        var fri2 = new CasoZA { Terreno = "PARÁMETROS DEL SUELO", Suelo = "FRICCIONANTE", Phi = 32, Gs = 1.8, Gsum = 0.95, Naf = true, ProfNaf = 1.0 };
        CasoContraElMotorZA("friccionante con agua arriba", fri2);

        // Presión admisible: no hay revisión de falla (N/A) y la presión de servicio se compara con qa.
        // r del estudio en la zona II: el asentamiento con el límite de la zona II (30 cm, tabla 3.1.1.2.2.3). Antes el motor
        // fijaba la zona I con r dada (límite de 5 cm) y solo coincidía con la hoja en la zona I. Con E = 500 t/m², δ ≈ 8.7 cm.
        var rII = new CasoZA { Zona = "II", E = 500 };
        CasoContraElMotorZA("r de diseño en la zona II", rII);
        var rrII = RevisarZA(rII);
        Check("r de diseño en la zona II: el límite es 30 cm y cumple", RevZA(rrII, "Asentamiento") is { Cumple: true } a && Math.Abs(a.Limite - 30) < 1e-12);

        var adm = new CasoZA { Terreno = "PRESIÓN ADMISIBLE", Qa = 19 };
        var la = Calculo(LibroZA);
        EscribirZA(la, adm);
        var ra = RevisarZA(adm);
        CompararZA("presión admisible", la, ra);
        Igual("presión admisible: la capacidad de carga dice «—» (N/A)", Txt(la, "za_rv_cap"), "—");
        Check("presión admisible: NO cumple qmáx = 19.63 > 19 t/m² (servicio)", Num(la, "za_rv_adm") > 1 && !RevZA(ra, "Presión de contacto de servicio")!.Cumple);
    }

    [Seccion(35, "ZAPATA AISLADA: columna circular, parrilla superior, capa de abajo en y, λs despreciado, junta rugosa y elemento aislado")]
    private static void ZaOpciones()
    {
        // Circular D = 50: secciones de flexión a 0.4D = 20 cm del centro; punzonamiento con el cuadrado de igual área (lado 44.31 cm).
        var circ = new CasoZA { Forma = "CIRCULAR", Cx = 50, Capa = "Y", SinLambda = true, Rugosa = true, Fcc = 300 };
        CasoContraElMotorZA("circular", circ);

        // Circular al ras del borde +x: del lado del borde no hay volado ni sección crítica (como con una rectangular). Antes la
        // sección a 0.4D dejaba un «volado» de 0.1D bajo la propia columna y el anclaje no cumplía (los dos, hoja y motor).
        var circL = new CasoZA { Posicion = "LINDERO +x", Forma = "CIRCULAR", Cx = 50, B = 2.2, L = 2.6, R = 40, E = 0, Mus = 0 };
        circL.Diseno.Clear();
        circL.Diseno.Add(new CombZA("1.1(CM+CVa)+Sx", true, 1.1, 90, 0, -60, 0, 0));
        circL.Servicio.Clear();
        CasoContraElMotorZA("circular al ras del borde", circL);
        var lcl = Calculo(LibroZA);
        EscribirZA(lcl, circL);
        Casi("circular al ras: el volado para el anclaje en x es el del lado −x, 110 + (85 − 20) = 175 cm", Num(lcl, "za_volx"), 175, 1e-9);
        Check("circular al ras: el anclaje en x cumple en el motor", RevisarZA(circL).Revisiones.Where(x => x.Concepto.Contains("parrilla inferior en x", StringComparison.Ordinal)).All(x => x.Cumple));

        // Columna de lindero con momento que levanta el volado: el área efectiva no llega al lado libre y el momento negativo
        // pasa de lo que resiste el concreto simple: sin parrilla superior NO cumple; con ella, se revisa la parrilla.
        var neg = new CasoZA { Posicion = "LINDERO +x", B = 2.4, L = 2.0, H = 40, R = 60, Cx = 40, Cy = 40, Mus = 0, E = 0, Nbx = 5, Sx = 15 };
        neg.Diseno.Clear();
        neg.Diseno.Add(new CombZA("1.1(CM+CVa)+Sx", true, 1.1, 30, 0, 9, 3, 0));
        neg.Servicio.Clear();
        var l = Calculo(LibroZA);
        EscribirZA(l, neg);
        var r = RevisarZA(neg);
        CompararZA("momento negativo", l, r);
        Console.WriteLine($"     Mu− en x = {Num(l, "za_Msx"):0.###} t·m contra {Num(l, "za_Mcsx"):0.###} del concreto simple");
        var conSup = new CasoZA { Posicion = "LINDERO +x", B = 2.4, L = 2.0, H = 40, R = 60, Cx = 40, Cy = 40, Mus = 0, E = 0, Sup = true, Nbsx = 4, Ssx = 20, Nbsy = 4, Ssy = 20 };
        conSup.Diseno.Clear();
        conSup.Diseno.Add(new CombZA("1.1(CM+CVa)+Sx", true, 1.1, 30, 0, 9, 3, 0));
        conSup.Servicio.Clear();
        CasoContraElMotorZA("con parrilla superior", conSup);

        // Central con la columna desplazada del centro (x0 = 20, y0 = −15 cm): la carga suma P·xc y P·yc a los momentos del fondo;
        // con construcción colindante el asentamiento máximo de la zona I es 2.5 cm (tabla 3.1.1.2.2.3).
        var desp = new CasoZA { X0 = 20, Y0 = -15, Colindante = true };
        var ld = Calculo(LibroZA);
        EscribirZA(ld, desp);
        CompararZA("columna desplazada", ld, RevisarZA(desp));
        Casi("columna desplazada: δmáx = 2.5 cm con construcción colindante", Num(ld, "za_dmax"), 2.5, 1e-12);

        // Elemento aislado (pedestal) con fricción: el tercio medio y el deslizamiento son revisiones.
        var ais = new CasoZA { Aislado = true, Mus = 0.35 };
        CasoContraElMotorZA("elemento aislado", ais);

        // Zapata chica y gruesa: el volado no llega a d (sin cortante en una dirección) y el punzonamiento se lleva a los bordes.
        var chica = new CasoZA { B = 1.3, L = 1.3, H = 70, Cx = 40, Cy = 40, R = 120, Nbx = 5, Nby = 5, Sx = 15, Sy = 15 };
        chica.Diseno.Clear();
        chica.Diseno.AddRange(new[] { new CombZA("1.3CM+1.5CV", false, 1.3, 120, 2, 3, 0.5, 0.5), new CombZA("1.1(CM+CVa)+Sx", true, 1.1, 95, 2, 14, 4, 0.5) });
        chica.Servicio.Clear();
        var lc = Calculo(LibroZA);
        EscribirZA(lc, chica);
        var rc = RevisarZA(chica);
        CompararZA("chica y gruesa", lc, rc);
        Console.WriteLine($"     sección de punzonamiento que rige: hoja «{Txt(lc, "za_pz_sec")}», motor «{rc.Punzonamiento?.Seccion.Descripcion}»");
        Igual("chica y gruesa: la misma sección crítica", Txt(lc, "za_pz_sec"), rc.Punzonamiento?.Seccion.Descripcion);
    }

    [Seccion(36, "ZAPATA AISLADA: la propuesta del motor (DisenoDeZapataAislada.Proponer) revisada en la hoja, y la que pide «PROPONER LAS ZAPATAS»")]
    private static void ZaProponer()
    {
        // Proponer dimensiona y arma la zapata del ejemplo; la hoja, con esas medidas y ese armado, tiene que dar lo mismo que
        // la revisión de la propuesta y decir que cumple.
        var c = new CasoZA();
        var (_, _, u, t, cr, s) = MotorZA(c);
        var datos = new DatosDeZapataAislada
        {
            Columna = ElementoSobreZapata.Rectangular(40, 60), Desplante = 150, Concreto = new MaterialConcreto(250),
            Espigas = new EspigasDeColumna(10, CatalogoVarillas.Numero(6)),
        };
        var prop = DisenoDeZapataAislada.Proponer(datos, u, t, cr, s);
        var z = prop.Zapata;
        var a = prop.Armado;
        Console.WriteLine($"     propuesta: {z.Lx} × {z.Ly} × {z.Espesor}, {a.InferiorX} en x, {a.InferiorY} en y, abajo {(a.XEnLaCapaInferior ? "x" : "y")}");
        c.B = z.Lx / 100;
        c.L = z.Ly / 100;
        c.H = z.Espesor;
        c.Nbx = (int)a.InferiorX.Varilla.Octavos;
        c.Sx = a.InferiorX.Separacion;
        c.Nby = (int)a.InferiorY.Varilla.Octavos;
        c.Sy = a.InferiorY.Separacion;
        c.Capa = a.XEnLaCapaInferior ? "X" : "Y";
        c.Sup = a.DobleParrilla;

        if (a.SuperiorX is { } sxp && a.SuperiorY is { } syp)
        {
            c.Nbsx = (int)sxp.Varilla.Octavos;
            c.Ssx = sxp.Separacion;
            c.Nbsy = (int)syp.Varilla.Octavos;
            c.Ssy = syp.Separacion;
        }

        var l = Calculo(LibroZA);
        EscribirZA(l, c);
        CompararZA("propuesta", l, prop.Revision);
        Check("propuesta: el motor la da por buena", prop.Revision.Cumple, string.Join("; ", prop.Revision.Fallas));
        // La franja central (9.4.7.8) se arregla con el armado: el espesor es el que pide el cortante en una dirección (60 cm).
        // Antes Proponer lo subía hasta 115 cm (240 × 260 × 115) porque contaba la franja con la fracción a1/a2 de las varillas.
        Igual("propuesta: h = 60 cm (antes 115 por la franja central)", z.Espesor, 60.0);
        Check("propuesta: ningún paso sube h por la franja central", prop.Pasos.All(p => !p.Contains("franja central", StringComparison.Ordinal)), string.Join(" | ", prop.Pasos));
        Igual("propuesta: la hoja dice CUMPLE", EstadoZA(l), "CUMPLE");

        // Con 10 cm menos por lado ya no cumple (la propuesta es la mínima en pasos de 5 cm): la hoja también lo ve.
        c.B -= 0.10;
        c.L -= 0.10;
        var l2 = Calculo(LibroZA);
        EscribirZA(l2, c);
        var r2 = RevisarZA(c);
        Igual("propuesta − 10 cm: la hoja dice lo mismo que el motor", EstadoZA(l2), r2.Cumple ? "CUMPLE" : "NO CUMPLE");

        ZaProponerDeLaHojaEtabs();
    }

    /// <summary>
    /// La propuesta que pide «PROPONER LAS ZAPATAS» de la hoja ETABS (CadLink.Memorias, PropuestaDeZapataAislada.Proponer): lee la hoja
    /// por sus nombres y fija lo que la hoja tiene para todas sus zapatas (la capa de abajo, la parrilla superior, las espigas) y la
    /// varilla del renglón. Tiene que ser la de DisenoDeZapataAislada.Proponer con los mismos datos armados aquí (como MotorZA), y la
    /// hoja con ella tiene que decir CUMPLE y dar lo mismo que la revisión de la propuesta. Sin la P con FC = 0.9: la hoja ETABS no la
    /// escribe.
    /// </summary>
    private static void ZaProponerDeLaHojaEtabs()
    {
        static CasoZA SinFavorable(CasoZA c)
        {
            c.Diseno = c.Diseno.Select(k => k with { PFav = null }).ToList();
            return c;
        }

        // De lindero o de esquina con el momento hacia adentro (lleva la resultante al centro): las que el motor sí resuelve.
        static CasoZA HaciaAdentro(CasoZA c, double mx, double my)
        {
            c.Diseno = new List<CombZA> { new("1.3CM+1.5CV", false, 1.3, 90.0, mx, my, 0, 0) };
            c.Servicio = new List<ServZA> { new("CM+CV", 66.0, mx / 1.35, my / 1.35, 0, 0) };
            return c;
        }

        var casos = new (string Titulo, CasoZA Caso)[]
        {
            ("el ejemplo", SinFavorable(new CasoZA())),
            ("circular", SinFavorable(new CasoZA { Forma = "CIRCULAR", Cx = 50 })),
            ("capa de abajo en y, #6", SinFavorable(new CasoZA { Capa = "Y", Nbx = 6, Nby = 6 })),
            ("con la parrilla superior de la hoja", SinFavorable(new CasoZA { Sup = true })),
            ("columna de f'c = 300", SinFavorable(new CasoZA { Fcc = 300 })),
            ("capacidad neta", SinFavorable(new CasoZA { Terreno = "CAPACIDAD NETA" })),
            ("parámetros del suelo", SinFavorable(new CasoZA { Terreno = "PARÁMETROS DEL SUELO" })),
            ("presión admisible", SinFavorable(new CasoZA { Terreno = "PRESIÓN ADMISIBLE" })),
            ("de lindero +x, el momento hacia adentro", HaciaAdentro(new CasoZA { Posicion = "LINDERO +x" }, 0, -40)),
            ("de esquina -x -y, los momentos hacia adentro", HaciaAdentro(new CasoZA { Posicion = "ESQUINA -x -y" }, 65, 65)),
        };

        foreach (var (titulo, c) in casos)
        {
            var l = Calculo(LibroZA);
            EscribirZA(l, c);
            var p = PropuestaDeZapataAislada.Proponer(n => Valor(l, n), DemandasZA(c), ServicioZA(c));
            var (_, _, u, t, cr, s) = MotorZA(c);
            var directa = DisenoDeZapataAislada.Proponer(DatosParaProponerZA(c), u, t, cr, s.Count > 0 ? s : null);
            var varillaDelCaso = c.Nbx;

            // Si con la varilla del renglón no hay zapata que cumpla, la que sigue en la lista de la hoja (las dos direcciones).
            while (!directa.Revision.Cumple && c.Nbx < 12)
            {
                (c.Nbx, c.Nby) = (new[] { 3, 4, 5, 6, 8, 10, 12 }.First(n => n > c.Nbx), new[] { 3, 4, 5, 6, 8, 10, 12 }.First(n => n > c.Nby));
                directa = DisenoDeZapataAislada.Proponer(DatosParaProponerZA(c), u, t, cr, s.Count > 0 ? s : null);
            }

            var (z, a) = (directa.Zapata, directa.Armado);
            Console.WriteLine($"     {titulo}: {z.Lx:0} × {z.Ly:0} × {z.Espesor:0}, {a.InferiorX} en x y {a.InferiorY} en y{(a.DobleParrilla ? $", arriba {a.SuperiorX}" : "")}"
                              + (c.Nbx != varillaDelCaso ? $" (con #{varillaDelCaso} no cumplía: va #{c.Nbx}; «{p.Aviso}»)" : ""));
            Check($"PROPONER, {titulo}: dice si fue con una varilla mayor que la del renglón", (c.Nbx != varillaDelCaso) == (p.Aviso.Length > 0), p.Aviso);
            Check($"PROPONER, {titulo}: la propuesta de la hoja es la de Proponer con los mismos datos",
                p.SePropuso && p.Propuesta is { } q && q.Zapata.Lx == z.Lx && q.Zapata.Ly == z.Ly && q.Zapata.Espesor == z.Espesor && q.Armado == a,
                p.SePropuso ? $"{p.Propuesta!.Zapata.Lx} × {p.Propuesta.Zapata.Ly} × {p.Propuesta.Zapata.Espesor}" : p.Motivo);
            Check($"PROPONER, {titulo}: con la capa de abajo, la parrilla superior y la varilla de la hoja", a.XEnLaCapaInferior == (c.Capa == "X") && a.DobleParrilla == c.Sup
                && a.InferiorX.Varilla.Octavos == c.Nbx && a.InferiorY.Varilla.Octavos == c.Nby && directa.Revision.Cumple, string.Join("; ", directa.Revision.Fallas));

            // La hoja con la propuesta: CUMPLE y lo mismo que la revisión de la propuesta.
            (c.B, c.L, c.H) = (z.Lx / 100, z.Ly / 100, z.Espesor);
            (c.Sx, c.Sy) = (a.InferiorX.Separacion, a.InferiorY.Separacion);
            var l2 = Calculo(LibroZA);
            EscribirZA(l2, c);
            CompararZA("PROPONER, " + titulo, l2, directa.Revision);
            Igual($"PROPONER, {titulo}: la hoja dice CUMPLE", EstadoZA(l2), "CUMPLE");
        }

        // Lo que no se propone, y por qué.
        string Motivo(CasoZA c)
        {
            var l = Calculo(LibroZA);
            EscribirZA(l, c);
            var p = PropuestaDeZapataAislada.Proponer(n => Valor(l, n), DemandasZA(c), ServicioZA(c));
            return p.SePropuso ? "(se propuso)" : p.Motivo;
        }

        var x0 = Motivo(SinFavorable(new CasoZA { X0 = 10 }));
        Check("PROPONER no propone con la columna desplazada del centro (x0 = 10 cm): Proponer la pone al centro",
            x0.StartsWith("la hoja ZAPATA AISLADA tiene la columna desplazada del centro (x0 = 10 cm)", StringComparison.Ordinal), x0);
        var y0 = Motivo(SinFavorable(new CasoZA { Posicion = "LINDERO +x", Y0 = -5 }));
        Check("ni de lindero en x con y0 = −5 cm (en y va al centro)", y0.Contains("(y0 = -5 cm)", StringComparison.Ordinal), y0);
        var sinEsp = Motivo(SinFavorable(new CasoZA { Nesp = 0 }));
        Check("ni sin espigas (la hoja nunca cumpliría 6.10.3.4.1)", sinEsp.StartsWith("la hoja ZAPATA AISLADA no tiene espigas", StringComparison.Ordinal), sinEsp);
        var lindero = Motivo(SinFavorable(new CasoZA { Posicion = "LINDERO +x" }));
        Check("ni la de lindero del ejemplo con sismo: pide más de 1.5 veces el área de la centrada (lleva trabe de liga)",
            lindero.Contains("de lindero, con 1.5 veces el área de la centrada", StringComparison.Ordinal) && lindero.Contains("trabe de liga", StringComparison.Ordinal), lindero);
        var terreno = Motivo(SinFavorable(new CasoZA { Terreno = "OTRO" }));
        Check("ni con un dato que no entiende (el terreno «OTRO»), y lo dice", terreno.StartsWith("datos de la hoja que el motor no entiende", StringComparison.Ordinal)
            && terreno.Contains("«OTRO»", StringComparison.Ordinal), terreno);
    }

    /// <summary>Las demandas de diseño de un caso como las pasa la macro (t y t·m, sin la P con FC = 0.9).</summary>
    private static List<DemandaDeZapata> DemandasZA(CasoZA c) =>
        c.Diseno.Select(k => new DemandaDeZapata(k.Nombre, k.Sismo, k.FC, k.P, k.Mx, k.My, k.Vx, k.Vy)).ToList();

    private static List<DemandaDeZapata> ServicioZA(CasoZA c) =>
        c.Servicio.Select(k => new DemandaDeZapata(k.Nombre, false, 1.0, k.P, k.Mx, k.My, k.Vx, k.Vy)).ToList();

    /// <summary>Lo que se le da a Proponer de un caso, armado aquí: los datos de MotorZA y lo que fija la hoja para todas sus zapatas.</summary>
    private static DatosDeZapataAislada DatosParaProponerZA(CasoZA c)
    {
        var columna = c.Circular ? ElementoSobreZapata.DeDiametro(c.Cx) : ElementoSobreZapata.Rectangular(c.Cx, c.Cy);

        if (Math.Abs(c.Fcc - c.Fc) > 1e-9)
        {
            columna = columna with { Concreto = new MaterialConcreto(c.Fcc) };
        }

        var sx = c.Posicion is "LINDERO +x" or "ESQUINA +x +y" or "ESQUINA +x -y" ? 1 : c.Posicion is "LINDERO -x" or "ESQUINA -x +y" or "ESQUINA -x -y" ? -1 : 0;
        var sy = c.Posicion is "LINDERO +y" or "ESQUINA +x +y" or "ESQUINA -x +y" ? 1 : c.Posicion is "LINDERO -y" or "ESQUINA +x -y" or "ESQUINA -x -y" ? -1 : 0;
        return new DatosDeZapataAislada
        {
            Nombre = "Z-1", Columna = columna, Desplante = c.Df * 100, AlturaDeLasFuerzas = c.Hf, Concreto = new MaterialConcreto(c.Fc), Acero = new MaterialAcero(c.Fy),
            Recubrimiento = c.Rec, LinderoX = sx, LinderoY = sy, Espigas = c.Nesp > 0 ? new EspigasDeColumna(c.Nesp, CatalogoVarillas.Numero(c.Nbesp)) : null,
            VarillaEnX = CatalogoVarillas.Numero(c.Nbx), VarillaEnY = CatalogoVarillas.Numero(c.Nby), XEnLaCapaInferior = c.Capa == "X", ParrillaSuperiorFija = true,
            SuperiorX = c.Sup ? new ParrillaDeZapata(CatalogoVarillas.Numero(c.Nbsx), c.Ssx) : null,
            SuperiorY = c.Sup ? new ParrillaDeZapata(CatalogoVarillas.Numero(c.Nbsy), c.Ssy) : null,
        };
    }

    [Seccion(37, "ZAPATA AISLADA: el método rígido de la hoja (por casos) contra PresionDeContacto.Lineal")]
    private static void ZaMetodoRigido()
    {
        // Una sola combinación de servicio con P = 100 t y la resultante en (ex, ey): la hoja da qmáx, qmín y la fracción en
        // contacto con sus cinco casos; el motor itera sobre polígonos. Se recorre una malla de excentricidades. Antes el
        // motor no convergía en 15 de los 90 casos (la resultante a menos de ~15 % del borde: su tolerancia era relativa a
        // la presión media P/A y no a la de la iteración) y decía «sin equilibrio»; ahora converge en todos y da lo de la hoja.
        var c = new CasoZA { B = 2.4, L = 3.0, H = 60, Hf = 0, Wp = 0, Gc = 0.000001, Gr = 0.000001 };
        c.Diseno.Clear();
        var l = Calculo(LibroZA);
        var casos = 0;
        var noConverge = 0;
        var peor = 0.0;

        foreach (var e1 in new[] { 0.0, 0.05, 0.1, 0.15, 0.2, 0.25, 0.3, 0.35, 0.4, 0.45 })
        {
            foreach (var e2 in new[] { 0.0, 0.04, 0.08, 0.12, 0.18, 0.24, 0.3, 0.38, 0.44 })
            {
                // My = P·ex (t·m): ex = e1·Lx.
                c.Servicio.Clear();
                c.Servicio.Add(new ServZA("S", 100, 100 * e2 * c.L, 100 * e1 * c.B, 0, 0));
                EscribirZA(l, c);
                var pt = Num(l, "za_srv_q0") / 10 * c.B * c.L * 1e4;
                var ex = 100_000 * e1 * c.B * 100 / pt;
                var ey = 100_000 * e2 * c.L * 100 / pt;
                var m = PresionDeContacto.Lineal(c.B * 100, c.L * 100, pt, ex, ey);

                if (!m.HayEquilibrio)
                {
                    noConverge++;
                    Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                        $"     el motor no converge con ex/B = {ex / (c.B * 100):0.###}, ey/L = {ey / (c.L * 100):0.###}; la hoja da qmáx = {Num(l, "za_srv_qmax"):0.###} t/m²"));
                    continue;
                }

                casos++;
                var dq = Math.Abs((Num(l, "za_srv_qmax") / 10) - m.Maxima) / m.Maxima;
                peor = Math.Max(peor, dq);
                CasiRel(string.Create(CultureInfo.InvariantCulture, $"rígido ex/B = {e1:0.00}, ey/L = {e2:0.00}: qmáx"), Num(l, "za_srv_qmax") / 10, m.Maxima, 1e-6);
            }
        }

        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"     {casos} casos con el motor, diferencia máxima {peor * 100:0.######} %; {noConverge} en que el motor no converge"));
        Igual("rígido: el motor converge en los 90 casos (con ex/B = 0.45 o ey/L = 0.44 también)", noConverge, 0);
        Check("rígido: hoja y motor iguales a 1e-10 en los 90 casos", casos == 90 && peor <= 1e-10, $"{casos} casos, diferencia {peor:0.0E+0}");

        // A mano, el triángulo: e1 = e2 = 0.35 → s = t = 0.15, catetos 0.6B y 0.6L, qmáx = 6q0/(16·0.15²) = 16.667·q0.
        c.Servicio.Clear();
        c.Servicio.Add(new ServZA("S", 100, 100 * 0.35 * c.L, 100 * 0.35 * c.B, 0, 0));
        EscribirZA(l, c);
        var q0 = Num(l, "za_srv_q0");
        CasiRel("a mano: triángulo con e = 0.35 de los lados, qmáx = 16.667·q0", Num(l, "za_srv_qmax"), 6 * q0 / (16 * 0.15 * 0.15), 1e-6);
    }

    [Seccion(38, "ZAPATA AISLADA: casos raros (sin combinaciones, carga nula, tensión, sin servicio) sin errores en la hoja")]
    private static void ZaRaros()
    {
        void SinErrores(string titulo, LibroCalculo l)
        {
            foreach (var hoja in new[] { "ZAPATA AISLADA", "COMBINACIONES" })
            {
                var errores = l.ValoresDeFormulas(hoja).Where(kv => kv.Value is ErrorExcel e && e.Texto != "#N/A").Select(kv => $"{kv.Key.Fila},{kv.Key.Columna}").ToList();
                Check($"{titulo}: {hoja} sin errores", errores.Count == 0, string.Join(" ", errores.Take(10)));
            }
        }

        // Sin ninguna combinación: todo N/A, nada da error.
        var vacio = new CasoZA();
        vacio.Diseno.Clear();
        vacio.Servicio.Clear();
        var l = Calculo(LibroZA);
        EscribirZA(l, vacio);
        SinErrores("sin combinaciones", l);
        Igual("sin combinaciones: punzonamiento N/A", Txt(l, "za_rv_pz"), "—");
        Check("sin combinaciones: el motor no revisa el concreto", !RevisarZA(vacio).Revisiones.Any(x => x.Concepto.StartsWith("Flexión", StringComparison.Ordinal)));

        // Carga nula: sin equilibrio (no hay carga que comprima) y el concreto no se revisa.
        var nula = new CasoZA();
        nula.Diseno.Clear();
        nula.Diseno.Add(new CombZA("nula", false, 1.3, 0, 0, 0, 0, 0));
        var ln = Calculo(LibroZA);
        EscribirZA(ln, nula);
        SinErrores("carga nula", ln);
        CompararZA("carga nula", ln, RevisarZA(nula));

        // Tensión en una combinación (columna de fachada con sismo): la interfaz revisa la tensión con las espigas.
        var ten = new CasoZA();
        ten.Diseno.Add(new CombZA("0.9CM-S", true, 0.9, -8, 0, 2, 0.5, 0));
        var lt = Calculo(LibroZA);
        EscribirZA(lt, ten);
        SinErrores("con tensión", lt);
        var rt = RevisarZA(ten);
        CompararZA("con tensión", lt, rt);
        Check("con tensión: la hoja revisa la tensión en la interfaz", Num(lt, "za_rv_ten") > 0 && RevZA(rt, "Tensión en la interfaz") is not null);

        // Sin servicio y sin módulo del suelo: asentamiento y servicio N/A.
        var sinS = new CasoZA { E = 0 };
        sinS.Servicio.Clear();
        var ls = Calculo(LibroZA);
        EscribirZA(ls, sinS);
        SinErrores("sin servicio", ls);
        Igual("sin servicio: asentamiento N/A", Txt(ls, "za_rv_asent"), "—");
        CompararZA("sin servicio", ls, RevisarZA(sinS));
    }

    [Seccion(39, "ZAPATA AISLADA: la tabla de la comparación para el reporte")]
    private static void ZaTabla()
    {
        Console.WriteLine("| Caso | Concepto | Hoja | Motor | Diferencia relativa |");
        Console.WriteLine("|---|---|---|---|---|");

        foreach (var t in ComparacionZA)
        {
            Console.WriteLine(t);
        }

        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"     {ComparacionZA.Count} valores comparados; diferencia relativa máxima {_difMaximaZA:0.0E+0}"));
        Check($"ZAPATA AISLADA: {ComparacionZA.Count} valores comparados con el motor", ComparacionZA.Count > 300);
        Check("ZAPATA AISLADA: la mayor diferencia con el motor es de menos de una parte en un millón", _difMaximaZA < 1e-6);
    }
}
