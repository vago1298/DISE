using System.Globalization;
using CadLink.Diseno;
using CadLink.Diseno.Cimentacion;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;

namespace CadLink.Pruebas.HojasNtc;

// ============================================================================
//  ZAPATA COMBINADA - NTC 2023.xlsx CONTRA EL MOTOR (RevisionDeZapataCombinada)
//
//  El libro lo escribe tools/hojas_ntc/zapata_combinada.py. Aquí se calcula con LibroCalculo (lo que
//  ve el usuario en la vista de la hoja), se le escriben otros datos por nombre y se compara con
//  CadLink.Diseno.Cimentacion.RevisionDeZapataCombinada armado con los mismos datos (t → kg ×1 000,
//  t·m → kg·cm ×100 000, m → cm ×100, t/m² → kg/cm² ÷10, t/m³ → kg/m³ ×1 000).
//
//  Todo sale igual que el motor hasta el redondeo, salvo los momentos máximos: el motor los busca
//  en estaciones cada 2.5 cm más los paños, y la hoja en los paños y donde el cortante cruza cero (el
//  máximo exacto). La diferencia es (p − w·B)·δ²/2 con δ ≤ 1.25 cm: una parte en diez mil; se
//  compara con 0.5 %.
//
//  Lo que la hoja revisa además del motor (y por eso su estado global puede ser NO CUMPLE con el
//  motor en CUMPLE): las columnas dentro de la zapata, el tercio medio (3.4.2.3.10), la presión de
//  servicio con presión admisible y el anclaje. Si el motor no cumple, la hoja tampoco. Las dos
//  franjas transversales las revisan los dos (antes el motor revisaba solo la de mayor momento).
//
//  El relleno no está sobre las columnas: los dos restan w en toda el área y cada columna entra con
//  Pu − Δ, Δ = γr·(Df − h)·Ac, y el cuerpo libre cierra (V = M = 0 en el extremo derecho). Antes los
//  dos restaban también el relleno sobre las columnas y quedaban V(L) = −γr·(Df − h)·ΣAc y M = V·L/2.
// ============================================================================

internal static partial class Programa
{
    private const string ZbLibro = "ZAPATA COMBINADA - NTC 2023.xlsx";

    /// <summary>Las revisiones de la hoja que el motor no tiene.</summary>
    private static readonly string[] ZbExtras =
        { "zb_rv_geo", "zb_rv_tm", "zb_rv_qs", "zb_rv_ani1", "zb_rv_ani2", "zb_rv_ans", "zb_rv_anf1", "zb_rv_anf2" };

    private static double ZbN(LibroCalculo l, string n) => Num(l, "zb_" + n);

    /// <summary>Iguales con tolerancia relativa a partir de 1 y absoluta por debajo (momentos de casi cero, D/C).</summary>
    private static void ZbCasi(string nombre, double dio, double esperado, double tol) =>
        Check(nombre, Math.Abs(dio - esperado) <= tol * Math.Max(1.0, Math.Abs(esperado)), $"esperaba {esperado} y dio {dio}");

    private static string ZbT(LibroCalculo l, string n) => Txt(l, "zb_" + n);

    /// <summary>Escribe varios datos por nombre (sin el prefijo).</summary>
    private static void ZbDatos(LibroCalculo l, params (string Nombre, object Valor)[] datos)
    {
        foreach (var (n, v) in datos)
        {
            Escribir(l, "zb_" + n, v);
        }
    }

    /// <summary>El estado (columna D) de una revisión de la hoja, por el nombre de su celda C.</summary>
    private static string ZbEstado(LibroCalculo l, string nombre)
    {
        var (h, f, c) = Donde(l, nombre);
        return Convert.ToString(l.Valor(h, f, c + 1), CultureInfo.InvariantCulture) ?? string.Empty;
    }

    /// <summary>La zapata, el armado, el terreno y los criterios del motor con los datos que tiene la hoja ahora.</summary>
    private static ResultadoDeZapataCombinada ZbMotor(LibroCalculo l)
    {
        double N(string n) => ZbN(l, n);
        string T(string n) => ZbT(l, n);
        var lx = N("L") * 100;
        var sismo = T("sis") == "SI";
        var fcp = N("FCp");

        CargaEnCimentacion U(int i) =>
            new("Diseño", N($"P{i}") * 1000, N($"MB{i}") * 1e5, N($"ML{i}") * 1e5, 0, 0) { ConSismo = sismo, FactorDePermanentes = fcp };

        var z = new ZapataCombinada
        {
            Nombre = T("nom"),
            Lx = lx,
            Ly = N("B") * 100,
            Espesor = N("h"),
            Desplante = N("Df") * 100,
            Recubrimiento = N("rec"),
            Concreto = new MaterialConcreto(N("fc")),
            Acero = new MaterialAcero(N("fy")),
            Columnas = new[]
            {
                new ColumnaDeZapataCombinada(T("n1"), ElementoSobreZapata.Rectangular(N("a1"), N("b1")), (N("x1") * 100) - (lx / 2), new[] { U(1) }),
                new ColumnaDeZapataCombinada(T("n2"), ElementoSobreZapata.Rectangular(N("a2"), N("b2")), (N("x2") * 100) - (lx / 2), new[] { U(2) }),
            }
        };
        VarillaCorrugada V(string n) => CatalogoVarillas.Numero(N(n));
        var armado = new ArmadoDeZapataCombinada
        {
            InferiorLongitudinal = new ParrillaDeZapata(V("vi"), N("si")),
            SuperiorLongitudinal = T("ls") == "SI" ? new ParrillaDeZapata(V("vs"), N("ss")) : null,
            InferiorTransversal = new ParrillaDeZapata(V("vt"), N("st")),
            FranjaTransversal = new ParrillaDeZapata(V("vf"), N("sf")),
        };
        var zona = T("zona") switch { "II" => ZonaGeotecnica.II, "III" => ZonaGeotecnica.III, _ => ZonaGeotecnica.I };
        ParametrosDelSuelo Suelo(ComportamientoDelSuelo c) => new()
        {
            Comportamiento = c, CohesionAparente = N("cu") / 10, AnguloDeFriccion = N("phi"), PesoVolumetrico = N("gm") * 1000,
            NivelFreatico = N("zw") * 100
        };
        var terreno = T("tt") switch
        {
            "CAPACIDAD NETA" => TerrenoDeCimentacion.ConCapacidadNeta(N("qe") / 10, zona, N("gm") * 1000),
            "COHESIVO" => TerrenoDeCimentacion.ConParametros(Suelo(ComportamientoDelSuelo.Cohesivo), zona),
            "FRICCIONANTE" => TerrenoDeCimentacion.ConParametros(Suelo(ComportamientoDelSuelo.Friccionante), zona),
            "PRESION ADMISIBLE" => TerrenoDeCimentacion.ConPresionAdmisible(N("qe") / 10),
            _ => TerrenoDeCimentacion.ConResistenciaDeDiseno(N("qe") / 10),
        };
        var cr = new CriteriosDeZapata
        {
            Distribucion = T("dist") == "LINEAL" ? DistribucionDeReaccion.Lineal : DistribucionDeReaccion.AreaEfectiva,
            DespreciarFactorDeTamano = T("nols") == "SI",
            PesoDelConcreto = N("gc") * 1000,
            PesoDelRelleno = N("gr") * 1000,
            Colindancia = T("col") == "SI",
        };
        return RevisionDeZapataCombinada.Revisar(z, armado, terreno, cr);
    }

    /// <summary>La revisión de la hoja que corresponde a una del motor (null si la hoja no la tiene).</summary>
    private static string? ZbNombreDe(LibroCalculo l, Revision rv)
    {
        var c = rv.Concepto;

        return c switch
        {
            _ when c.StartsWith("Resistencia del concreto", StringComparison.Ordinal) => "zb_rv_fc",
            _ when c.StartsWith("Recubrimiento libre", StringComparison.Ordinal) => "zb_rv_rec",
            _ when c.StartsWith("Peralte efectivo", StringComparison.Ordinal) => "zb_rv_d",
            _ when c.StartsWith("Equilibrio", StringComparison.Ordinal) => "zb_rv_eq",
            _ when c.StartsWith("Capacidad de carga", StringComparison.Ordinal) => "zb_rv_qa",
            _ when c == "Cortante en dos direcciones de " + ZbT(l, "n1") => "zb_rv_p1",
            _ when c == "Cortante en dos direcciones de " + ZbT(l, "n2") => "zb_rv_p2",
            _ when c.StartsWith("Flexión longitudinal, lecho inferior", StringComparison.Ordinal) => "zb_rv_fi",
            _ when c.StartsWith("Acero mínimo longitudinal inferior", StringComparison.Ordinal) => "zb_rv_ami",
            _ when c.StartsWith("Separación de las varillas longitudinales inferiores", StringComparison.Ordinal) => "zb_rv_si",
            _ when c.StartsWith("Sección controlada por tensión", StringComparison.Ordinal) => "zb_rv_ti",
            _ when c.StartsWith("Flexión longitudinal negativa sin lecho superior", StringComparison.Ordinal) => "zb_rv_cs",
            _ when c.StartsWith("Flexión longitudinal, lecho superior", StringComparison.Ordinal) => "zb_rv_fs",
            _ when c.StartsWith("Acero mínimo longitudinal superior", StringComparison.Ordinal) => "zb_rv_ams",
            _ when c.StartsWith("Separación de las varillas longitudinales superiores", StringComparison.Ordinal) => "zb_rv_ss",
            _ when c.StartsWith("Cortante longitudinal", StringComparison.Ordinal) => "zb_rv_v",
            _ when c.StartsWith("Flexión transversal en la franja bajo " + ZbT(l, "n1") + " ", StringComparison.Ordinal) => "zb_rv_ft1",
            _ when c.StartsWith("Flexión transversal en la franja bajo " + ZbT(l, "n2") + " ", StringComparison.Ordinal) => "zb_rv_ft2",
            _ when c == "Acero mínimo en la franja transversal de " + ZbT(l, "n1") => "zb_rv_af1",
            _ when c == "Acero mínimo en la franja transversal de " + ZbT(l, "n2") => "zb_rv_af2",
            _ when c.StartsWith("Acero transversal fuera de las franjas", StringComparison.Ordinal) => "zb_rv_at",
            _ when c.StartsWith("Separación de las varillas transversales", StringComparison.Ordinal) => "zb_rv_st",
            _ => null,
        };
    }

    /// <summary>La descripción de la hoja con las palabras del motor: «hasta el borde izquierdo (−x)» → «hasta el borde −x».</summary>
    private static string ZbSeccion(string hoja) => hoja switch
    {
        "a d/2 de la columna" => "a d/2 del elemento",
        "hasta el borde izquierdo (−x)" => "hasta el borde −x",
        "hasta el borde derecho (+x)" => "hasta el borde +x",
        _ => hoja.Replace("hasta los bordes", "hasta el borde", StringComparison.Ordinal),
    };

    private static Revision? ZbRev(ResultadoDeZapataCombinada r, string concepto) =>
        r.Revisiones.FirstOrDefault(x => x.Concepto.StartsWith(concepto, StringComparison.Ordinal));

    /// <summary>
    /// Compara la hoja con el motor: presiones, capacidad, diagramas, punzonamiento, flexión, cortante y el
    /// estado de cada revisión que tienen los dos. Devuelve el resultado del motor para más comprobaciones.
    /// </summary>
    private static ResultadoDeZapataCombinada ZbComparar(LibroCalculo l, string caso)
    {
        var r = ZbMotor(l);
        var p = r.Presiones[0];
        CasiRel($"{caso}: ΣQFc = {p.CargaTotal / 1000:0.000} t", ZbN(l, "PT"), p.CargaTotal / 1000, 1e-9);
        Casi($"{caso}: eL = {p.Ex / 100:0.0000} m", ZbN(l, "eL"), p.Ex / 100, 1e-9);
        Casi($"{caso}: eB = {p.Ey / 100:0.0000} m", ZbN(l, "eB"), p.Ey / 100, 1e-9);
        var hay = ZbT(l, "hay") == "SI";
        Igual($"{caso}: hay equilibrio ({p.HayEquilibrio})", hay, p.HayEquilibrio);

        if (p.HayEquilibrio)
        {
            CasiRel($"{caso}: L' = {p.AnchoEfectivoX / 100:0.000} m", ZbN(l, "Lp"), p.AnchoEfectivoX / 100, 1e-9);
            CasiRel($"{caso}: B' = {p.AnchoEfectivoY / 100:0.000} m", ZbN(l, "Bp"), p.AnchoEfectivoY / 100, 1e-9);
            CasiRel($"{caso}: ΣQFc/A' = {p.PresionEfectiva * 10:0.000} t/m²", ZbN(l, "qef"), p.PresionEfectiva * 10, 1e-9);

            if (p.Resistencia is { } res)
            {
                CasiRel($"{caso}: r = {res.R * 10:0.000} t/m² ({res.Ecuacion})", ZbN(l, "r"), res.R * 10, 1e-9);
            }
            else
            {
                Igual($"{caso}: sin r de la NTC (presión admisible), la hoja dice «—»", ZbT(l, "r"), "—");
            }

            // El método rígido (informativo en el motor): exacto en la hoja en el núcleo y fuera de él en una dirección.
            if (Valor(l, "zb_qmax") is double qmax)
            {
                CasiRel($"{caso}: qmáx con el método rígido = {p.PresionMaximaLineal * 10:0.000} t/m²", qmax, p.PresionMaximaLineal * 10, 1e-6);
                Casi($"{caso}: qmín con el método rígido = {p.PresionMinimaLineal * 10:0.000} t/m²", ZbN(l, "qmin"), p.PresionMinimaLineal * 10, 1e-6);
                Casi($"{caso}: parte en contacto = {p.FraccionEnContacto:0.0000}", ZbN(l, "cont"), p.FraccionEnContacto, 1e-6);
            }

            // Diagramas: los máximos y el momento en cada paño (que el motor tiene en sus estaciones).
            ZbCasi($"{caso}: Mu+ = {r.MuPositivo / 1e5:0.000} t·m (motor: estaciones cada 2.5 cm; hoja: el máximo exacto)",
                ZbN(l, "Mpos"), r.MuPositivo / 1e5, 5e-3);
            Check($"{caso}: Mu+ de la hoja ≥ el del motor (el motor muestrea)", ZbN(l, "Mpos") >= (r.MuPositivo / 1e5) - 1e-9);
            ZbCasi($"{caso}: Mu− = {r.MuNegativo / 1e5:0.000} t·m", ZbN(l, "Mneg"), r.MuNegativo / 1e5, 5e-3);
            Check($"{caso}: Mu− de la hoja ≥ el del motor", ZbN(l, "Mneg") >= (r.MuNegativo / 1e5) - 1e-9);

            foreach (var (fila, nombre) in new[] { (25, "paño izquierdo de C-1"), (28, "paño derecho de C-1"), (29, "paño izquierdo de C-2"), (32, "paño derecho de C-2") })
            {
                var x = (Celda(l, "_ESTACIONES", $"D{fila}") is double xd ? xd : double.NaN) * 100 - (ZbN(l, "L") * 50);
                var k = r.Estaciones.FindIndex(e => Math.Abs(e - x) < 1e-6);

                if (k >= 0)
                {
                    var m = Celda(l, "_ESTACIONES", $"P{fila}") is double md ? md : double.NaN;
                    Casi($"{caso}: M en el {nombre} = {r.MomentoMaximo[k] / 1e5:0.0000} t·m, como el motor", m, r.MomentoMaximo[k] / 1e5,
                        1e-6 * Math.Max(1, Math.Abs(m)));
                }
            }

            ZbCasi($"{caso}: MuT de la franja que rige = {r.MuTransversal / 1e5:0.000} t·m", Math.Max(0, Math.Max(ZbN(l, "MT1"), ZbN(l, "MT2"))),
                r.MuTransversal / 1e5, 1e-9);

            for (var i = 0; i < r.Punzonamientos.Count; i++)
            {
                var pz = r.Punzonamientos[i];
                var n = i + 1;
                ZbCasi($"{caso}: punzonamiento de C-{n}: vu = {pz.EsfuerzoMaximo:0.0000} kg/cm² ({pz.Seccion.Descripcion})",
                    ZbN(l, $"vu{n}"), pz.EsfuerzoMaximo, 1e-6);
                Igual($"{caso}: punzonamiento de C-{n}: rige la sección «{pz.Seccion.Descripcion}»", ZbSeccion(ZbT(l, $"sec{n}")), pz.Seccion.Descripcion);
                Igual($"{caso}: punzonamiento de C-{n}: {pz.Seccion.NumeroDeLados} lados, αs = {pz.Seccion.AlfaS}", ZbT(l, $"lad{n}"),
                    $"{pz.Seccion.NumeroDeLados} lados, αs = {pz.Seccion.AlfaS}");
                CasiRel($"{caso}: punzonamiento de C-{n}: vcR = {pz.Resistencia:0.0000} kg/cm² (expresión {pz.Expresion})",
                    ZbN(l, $"vc{n}"), pz.Resistencia, 1e-9);
                ZbCasi($"{caso}: punzonamiento de C-{n}: Vu = {pz.Vu / 1000:0.000} t", ZbN(l, $"Vp{n}"), pz.Vu / 1000, 1e-6);
                CasiRel($"{caso}: punzonamiento de C-{n}: bo = {pz.Seccion.Bo:0.00} cm", ZbN(l, $"bo{n}"), pz.Seccion.Bo, 1e-9);
            }

            if (ZbRev(r, "Cortante longitudinal") is { } v)
            {
                ZbCasi($"{caso}: Vu a d de los paños = {v.Valor / 1000:0.000} t", ZbN(l, "Vud"), v.Valor / 1000, 1e-6);
                CasiRel($"{caso}: VcR = {v.Limite / 1000:0.000} t", ZbN(l, "VcR"), v.Limite / 1000, 1e-9);
            }

            if (ZbRev(r, "Flexión longitudinal, lecho inferior") is { } fi)
            {
                CasiRel($"{caso}: MR del lecho inferior = {fi.Limite / 1e5:0.000} t·m", ZbN(l, "MRi"), fi.Limite / 1e5, 1e-6);
            }

            if (ZbRev(r, "Flexión longitudinal, lecho superior") is { } fs)
            {
                CasiRel($"{caso}: MR del lecho superior = {fs.Limite / 1e5:0.000} t·m", ZbN(l, "MRs"), fs.Limite / 1e5, 1e-6);
            }

            if (ZbRev(r, "Flexión longitudinal negativa sin lecho superior") is { } cs)
            {
                CasiRel($"{caso}: MR del concreto simple = {cs.Limite / 1e5:0.000} t·m", ZbN(l, "MRcs"), cs.Limite / 1e5, 1e-9);
            }

            for (var franja = 1; franja <= 2; franja++)
            {
                if (ZbRev(r, $"Flexión transversal en la franja bajo {ZbT(l, $"n{franja}")} ") is { } ft)
                {
                    CasiRel($"{caso}: MR de la franja de C-{franja} = {ft.Limite / 1e5:0.000} t·m", ZbN(l, $"MRf{franja}"), ft.Limite / 1e5, 1e-6);
                    ZbCasi($"{caso}: MuT de la franja de C-{franja} = {ft.Valor / 1e5:0.000} t·m", ZbN(l, $"MT{franja}"), ft.Valor / 1e5, 1e-6);
                }
            }

            // El cuerpo libre cierra en el extremo derecho, en la hoja (_ESTACIONES, renglón del extremo derecho) y en el motor.
            if (r.Cierres.Count == 1)
            {
                var vL = Convert.ToDouble(Celda(l, "_ESTACIONES", "O24"), CultureInfo.InvariantCulture);
                var mL = Convert.ToDouble(Celda(l, "_ESTACIONES", "P24"), CultureInfo.InvariantCulture);
                var escala = Math.Max(1, ZbN(l, "PT"));
                Check($"{caso}: la hoja cierra en el extremo derecho, V(L) = M(L) = 0", Math.Abs(vL) <= 1e-9 * escala && Math.Abs(mL) <= 1e-9 * escala * ZbN(l, "L"),
                    $"V(L) = {vL} t, M(L) = {mL} t·m");
                Check($"{caso}: el motor cierra en el extremo derecho, V(L) = M(L) = 0",
                    Math.Abs(r.Cierres[0].Cortante) <= 1e-9 * 1000 * escala && Math.Abs(r.Cierres[0].Momento) <= 1e-9 * 1e5 * escala * ZbN(l, "L"),
                    r.Cierres[0].ToString());
            }
        }

        // Cada revisión del motor tiene la suya en la hoja, con el mismo estado y la misma D/C.
        foreach (var rv in r.Revisiones)
        {
            var nombre = ZbNombreDe(l, rv);
            Check($"{caso}: la hoja tiene la revisión «{rv.Concepto}»", nombre is not null);

            if (nombre is null)
            {
                continue;
            }

            Igual($"{caso}: «{rv.Concepto}» {(rv.Cumple ? "CUMPLE" : "NO CUMPLE")} como en el motor (D/C {rv.Indice:0.000})",
                ZbEstado(l, nombre), rv.Cumple ? "CUMPLE" : "NO CUMPLE");

            if (!double.IsInfinity(rv.Indice) && nombre != "zb_rv_eq")
            {
                var tol = nombre is "zb_rv_fi" or "zb_rv_fs" or "zb_rv_cs" ? 5e-3 : 1e-6;
                ZbCasi($"{caso}: D/C de «{rv.Concepto}»", Num(l, nombre), rv.Indice, tol);
            }
        }

        // El estado global: si el motor no cumple, la hoja tampoco; si cumplen las revisiones de más de la hoja,
        // dicen lo mismo.
        var extrasOk = ZbExtras.All(n => ZbEstado(l, n) != "NO CUMPLE");

        if (!r.Cumple)
        {
            Igual($"{caso}: el motor no cumple y la hoja dice NO CUMPLE ({string.Join("; ", r.Fallas.Select(f => f.Concepto))})",
                Txt(l, "zb_estado"), "NO CUMPLE");
        }
        else if (extrasOk)
        {
            Igual($"{caso}: el motor cumple y la hoja dice CUMPLE", Txt(l, "zb_estado"), "CUMPLE");
        }

        return r;
    }

    [Seccion(40, "ZAPATA COMBINADA: el libro nuevo (se calcula, se ve como app, sus hojas y sus nombres)")]
    private static void ZbLibroNuevo()
    {
        RevisarLibroNuevo(ZbLibro);
        var formato = LibroConFormato.Abrir(RutaDeLibro(ZbLibro));
        var visibles = formato.Hojas.Where(h => !h.Oculta).Select(h => h.Nombre).ToList();
        Igual("las hojas visibles son ZAPATA COMBINADA y DIAGRAMAS", string.Join(", ", visibles), "ZAPATA COMBINADA, DIAGRAMAS");
        Check("las auxiliares van ocultas y empiezan con «_»", formato.Hojas.Where(h => h.Oculta).All(h => h.Nombre.StartsWith('_')));

        var l = Calculo(ZbLibro);
        Igual("el ejemplo cumple", Txt(l, "zb_estado"), "CUMPLE");
        Casi("el ejemplo: 0 revisiones no cumplen", Num(l, "zb_nocumplen"), 0);
        // La D/C mayor del ejemplo es la del acero mínimo transversal (0.0018·70/0.1320 = 0.955), como la daría
        // ResultadoDeRevision.Gobierna; f'c y el recubrimiento (que valen 1.00 justos) no cuentan para esto.
        Igual("RESULTADO: la D/C que gobierna", Txt(l, "zb_tx_g"), "Acero transversal fuera de las franjas, ab/s ≥ 0.0018·h: D/C = 0.95");
        Check("RESULTADO: el armado se lee", Txt(l, "zb_tx_a").Contains("14 #6 @ 15.0 cm", StringComparison.Ordinal), Txt(l, "zb_tx_a"));

        // Las gráficas de DIAGRAMAS: cortante y momento, cada una con su parte positiva, la negativa y la resistencia.
        var app = AppDeHoja.Armar(l, formato, "DIAGRAMAS", ZbLibro);
        var graficas = app.Graficas.ToList();
        Igual("DIAGRAMAS lleva dos gráficas", graficas.Count, 2);
        Check("la de cortante: V positivo, V negativo y ±VcR", graficas.Count == 2 && graficas[0].Series.Count == 4
                                                                && graficas[0].Series[0].Nombre == "V positivo");
        Check("la de momento: M positivo, M negativo y los MR", graficas.Count == 2 && graficas[1].Series.Count == 4
                                                                && graficas[1].Series[1].Nombre.StartsWith("M negativo", StringComparison.Ordinal));

        // Los colores: los del tema claro de STRUCTURAL DESIGN en el libro, y su par del tema oscuro en CadLink_Colores.
        var colores = graficas.SelectMany(g => g.Series).Select(s => s.Color.ToUpperInvariant()).Distinct().ToList();
        Check($"las series llevan la paleta clara de STRUCTURAL DESIGN ({string.Join(", ", colores)})",
            colores.All(c => c is "4D63C4" or "B8282E" or "2550C0" or "334155"));
        Check("CadLink_Colores existe (claro y oscuro)", formato.Nombres.ContainsKey("CadLink_Colores"));
        Igual("--sb-mom-pos: 2550C0 en claro, 7C9CF2 en oscuro", $"{Celda(l, "_COLORES", "B6")}/{Celda(l, "_COLORES", "C6")}", "2550C0/7C9CF2");
        Igual("--sb-phi: 334155 en claro, CBD5E1 en oscuro", $"{Celda(l, "_COLORES", "B8")}/{Celda(l, "_COLORES", "C8")}", "334155/CBD5E1");
    }

    [Seccion(41, "ZAPATA COMBINADA: el ejemplo del libro contra el motor y a mano")]
    private static void ZbEjemplo()
    {
        var l = Calculo(ZbLibro);
        var r = ZbComparar(l, "ejemplo");
        Check("ejemplo: el motor cumple", r.Cumple, string.Join("; ", r.Fallas));

        // A mano. Zapata 5.10 × 2.00 × 0.70, Df = 1.20: Wz = 2.4·5.10·2.00·0.70 = 17.136 t; relleno
        // 1.6·0.50·(10.20 − 0.16 − 0.2025) = 7.87 t (factor 1, NTC-Cim 3.3.1); ΣQFc = 78 + 96 + 1.3·17.136 + 7.87 = 204.1468 t.
        CasiRel("a mano: ΣQFc = Pu1 + Pu2 + 1.3·Wz + Wr = 204.1468 t", ZbN(l, "PT"), 78 + 96 + (1.3 * 17.136) + 7.87, 1e-9);
        // El relleno no está sobre las columnas: Δ1 = 1.6·0.50·0.16 = 0.128 t y Δ2 = 1.6·0.50·0.2025 = 0.162 t, y cada columna
        // entra con Pu − Δ. ΣML = 2 − 3 + 77.872·(0.9 − 2.55) + 95.838·(3.9 − 2.55) = −0.1075 t·m (antes −0.1, con Pu)
        // → eL = −0.1075/204.1468 = −0.000527 m; ΣMB = 2.5 → eB = 0.012246 m.
        CasiRel("a mano: Δ1 = γr·(Df − h)·Ac1 = 0.128 t", ZbN(l, "hu1"), 1.6 * 0.5 * 0.16, 1e-9);
        CasiRel("a mano: eL = Σ[MuL + (Pu − Δ)(x − L/2)]/ΣQFc = −0.000527 m", ZbN(l, "eL"), (2 - 3 + ((78 - 0.128) * (0.9 - 2.55)) + ((96 - 0.162) * (3.9 - 2.55))) / 204.1468, 1e-9);
        CasiRel("a mano: eB = ΣMB/ΣQFc = 2.5/204.1468 = 0.012246 m", ZbN(l, "eB"), 2.5 / 204.1468, 1e-9);
        // Área efectiva (3.4.2.3.7 y 3.4.2.3.8): L' = 5.10 − 2·0.000527 = 5.098947, B' = 2.00 − 2·0.012246 = 1.975508;
        // q = 204.1468/(5.098947·1.975508) = 20.2667 t/m² < r = 25.
        CasiRel("a mano: ΣQFc/A' = 20.2667 t/m² (NTC-Cim 3.4.2.1)", ZbN(l, "qef"), 204.1468 / ((5.1 - (2 * 0.1075 / 204.1468)) * (2 - (2 * 2.5 / 204.1468))), 1e-9);
        // El paño izquierdo de C-1 está a 0.70 m del extremo; la reacción uniforme en L'·B' da p = q·B' = 40.037 t/m y el peso
        // que se resta es w·B = (1.3·2.4·0.70 + 1.6·0.50)·2.00 = 5.968 t/m: M = (40.037 − 5.968)·0.70²/2 = 8.3469 t·m (9.4.7.6).
        var p = 20.26671403 * 1.97550782;
        Casi("a mano: M en el paño izquierdo de C-1 = (q·B' − w·B)·0.70²/2 = 8.3469 t·m",
            Celda(l, "_ESTACIONES", "P25") is double m25 ? m25 : double.NaN, (p - 5.968) * 0.49 / 2, 1e-4);
        // Cortante en una dirección (5.5.3.2.1): ρ = 14·2.85023/(200·61.5475) = 0.0032417, λs = √(2/(1 + 0.04·61.5475)) = 0.75988;
        // VcR = 0.75·2·0.75988·0.0032417^(1/3)·√250·200·61.5475 = 32.841 t.
        var rho = 14 * Math.PI * 1.905 * 1.905 / 4 / (200 * 61.5475);
        CasiRel("a mano: VcR = 0.75·2λs·ρ^(1/3)·√f'c·B·d = 32.841 t", ZbN(l, "VcR"),
            0.75 * 2 * Math.Sqrt(2 / (1 + (0.04 * 61.5475))) * Math.Cbrt(rho) * Math.Sqrt(250) * 200 * 61.5475 / 1000, 1e-9);
        // Franja de C-2 (45 cm + dT = 59.80 cm → 104.80 cm): MuT = (96/2.00)·0.775²/2 = 14.415 t·m.
        CasiRel("a mano: MuT de C-2 = (Pu/B)·0.775²/2 = 14.415 t·m", ZbN(l, "MT2"), 96 / 2.0 * 0.775 * 0.775 / 2, 1e-9);

        // La tabla de estaciones: el cortante cruza cero entre las columnas y ahí está el momento negativo máximo.
        Check("Mu− está donde el cortante cruza cero", ZbT(l, "tMneg").StartsWith("Cortante nulo", StringComparison.Ordinal), ZbT(l, "tMneg"));
        var xr = ZbN(l, "xMneg");
        var f = Enumerable.Range(4, 47).First(k => Celda(l, "_ESTACIONES", $"D{k}") is double x && Math.Abs(x - xr) < 1e-12);
        Casi("V = 0 en esa estación", Celda(l, "_ESTACIONES", $"O{f}") is double vr ? vr : double.NaN, 0, 1e-9);
        Check("Mu+ en el paño derecho de C-2", ZbT(l, "tMpos") == "Paño derecho de C-2", ZbT(l, "tMpos"));
        Check("Vu a d del paño izquierdo de C-2", ZbT(l, "tVud").StartsWith("A d del paño izquierdo de C-2", StringComparison.Ordinal), ZbT(l, "tVud"));
        var filas = Enumerable.Range(53, 47).Select(k => Celda(l, "DIAGRAMAS", $"B{k}")).OfType<double>().ToList();
        Check($"DIAGRAMAS: las estaciones van ordenadas ({filas.Count})", filas.Zip(filas.Skip(1)).All(t => t.Second >= t.First - 1e-12));
        Check("DIAGRAMAS: tiene los paños, los ejes (dos veces) y los puntos a d",
            new[] { 0.7, 0.9, 1.1, 3.675, 3.9, 4.125, 1.1 + 0.615475, 3.675 - 0.615475 }.All(x => filas.Count(y => Math.Abs(y - x) < 1e-9) >= 1)
            && filas.Count(y => Math.Abs(y - 0.9) < 1e-12) == 2);
    }

    [Seccion(42, "ZAPATA COMBINADA: el caso a mano de tools/prueba-diseno (500 × 150 × 60, NO cumple por cortante longitudinal)")]
    private static void ZbCasoDelMotor()
    {
        // tools/prueba-diseno/Cimentacion.cs, sección 64: 500 × 150 × 60, Df = 100; columnas de 40 × 40 en x = ±150 cm (a 1.00 y
        // 4.00 m del extremo) con Pu = 80 t cada una; r = 3.0 kg/cm²; #6 @ 15 arriba y abajo, #5 @ 15 transversal.
        var l = Calculo(ZbLibro);
        ZbDatos(l, ("L", 5.0), ("B", 1.5), ("h", 60.0), ("Df", 1.0), ("a1", 40.0), ("b1", 40.0), ("x1", 1.0), ("a2", 40.0), ("b2", 40.0),
            ("x2", 4.0), ("P1", 80.0), ("ML1", 0.0), ("MB1", 0.0), ("P2", 80.0), ("ML2", 0.0), ("MB2", 0.0), ("P1s", 60.0), ("ML1s", 0.0),
            ("MB1s", 0.0), ("P2s", 60.0), ("ML2s", 0.0), ("MB2s", 0.0), ("qe", 30.0), ("vi", 6.0), ("si", 15.0), ("vs", 6.0), ("ss", 15.0),
            ("vt", 5.0), ("st", 15.0), ("vf", 5.0), ("sf", 15.0));
        var r = ZbComparar(l, "caso del motor");

        // Los números a mano de la prueba del motor.
        CasiRel("a mano: ΣQFc = 160 + 1.3·0.0024·60·75 000/1000 + 0.0016·40·71 800/1000 = 178.6352 t", ZbN(l, "PT"), 178.6352, 1e-9);
        CasiRel("a mano: q = 23.8180 t/m² ≤ 30", ZbN(l, "qef"), 23.818027, 1e-6);
        CasiRel("a mano: M+ en la cara exterior = 319.5904·80²/2 = 10.22689 t·m", ZbN(l, "Mpos"), 10.2268928, 1e-6);
        // Las columnas con Pu − Δ, Δ = 0.0016·40·1 600 = 102.4 kg (antes w restaba el relleno también sobre ellas).
        CasiRel("a mano: M− al centro = 319.5904·250²/2 − 79 897.6·150 = 19.9744 t·m", ZbN(l, "Mneg"), 19.9744, 1e-5);
        CasiRel("a mano: MR del lecho superior (10#6, d = 51.5475) = 53.51348 t·m", ZbN(l, "MRs"), 53.5134798, 1e-6);
        CasiRel("a mano: Vu a d de la cara interior = 319.5904·171.5475 − 79 897.6 = 25.0727 t", ZbN(l, "Vud"), 25.072665, 1e-6);
        CasiRel("a mano: VcR = 22.8950 t", ZbN(l, "VcR"), 22.894963, 1e-6);
        CasiRel("a mano: Vu de punzonamiento de C-1 = 80 − 0.1024 − 2.13060·0.822184 = 62.3801 t", ZbN(l, "Vp1"), 62.380121, 1e-6);
        CasiRel("a mano: vcR = 0.75·λs·√f'c = 9.6392 kg/cm²", ZbN(l, "vc1"), 9.6392190, 1e-6);
        CasiRel("a mano: MuT = (80/1.5)·0.55²/2 = 8.0667 t·m", ZbN(l, "MT1"), 8.0666667, 1e-6);
        CasiRel("a mano: MR de la franja (6#5 en 89.8 cm) = 21.76965 t·m", ZbN(l, "MRf1"), 21.7696491, 1e-6);
        Igual("NO cumple el cortante longitudinal", ZbEstado(l, "zb_rv_v"), "NO CUMPLE");
        Igual("y la hoja dice NO CUMPLE", Txt(l, "zb_estado"), "NO CUMPLE");
        Check("el motor: solo falla el cortante longitudinal", r.Fallas.All(x => x.Concepto.StartsWith("Cortante longitudinal", StringComparison.Ordinal)));

        // Sin lecho superior: el concreto simple, 0.60·1.33·√250·150·55²/6 = 9.54198 t·m < 20.128: NO CUMPLE (12.5.2.1).
        Escribir(l, "zb_ls", "NO");
        var sin = ZbComparar(l, "sin lecho superior");
        CasiRel("a mano: MR del concreto simple = 9.54198 t·m", ZbN(l, "MRcs"), 9.5419752, 1e-6);
        Igual("sin lecho superior NO cumple el concreto simple", ZbEstado(l, "zb_rv_cs"), "NO CUMPLE");
        Igual("y no aplica la revisión del lecho superior", ZbEstado(l, "zb_rv_fs"), "N/A");
        Check("el motor tampoco", sin.Fallas.Any(x => x.Concepto.StartsWith("Flexión longitudinal negativa sin lecho superior", StringComparison.Ordinal)));
    }

    [Seccion(43, "ZAPATA COMBINADA: cargas distintas con momentos, reacción LINEAL, suelo friccionante con agua y sismo")]
    private static void ZbLinealFriccionante()
    {
        var l = Calculo(ZbLibro);
        ZbDatos(l, ("L", 5.6), ("B", 2.2), ("h", 75.0), ("Df", 1.5), ("a1", 50.0), ("b1", 40.0), ("x1", 0.8), ("a2", 40.0), ("b2", 40.0),
            ("x2", 4.6), ("P1", 65.0), ("ML1", 6.0), ("MB1", 3.0), ("P2", 110.0), ("ML2", -4.0), ("MB2", -2.0), ("FCp", 1.1), ("sis", "SI"),
            ("tt", "FRICCIONANTE"), ("phi", 32.0), ("gm", 1.7), ("zw", 2.0), ("dist", "LINEAL"));
        var r = ZbComparar(l, "lineal friccionante");
        Check("reacción lineal con toda la zapata en contacto", Num(l, "zb_modo") == 2, Num(l, "zb_modo").ToString(CultureInfo.InvariantCulture));
        Casi("con sismo, FR = 0.65 en punzonamiento", ZbN(l, "FRv"), 0.65, 1e-12);
        // El agua a 0.50 m bajo el desplante, menos que B' = 2.2 m: γ = γ' + (Z/B)(γm − γ') (3.4.2.3.5).
        Check("γ bajo el desplante entre γ' y γm", ZbN(l, "gb") > 0.7 && ZbN(l, "gb") < 1.7, ZbN(l, "gb").ToString(CultureInfo.InvariantCulture));
        Check("el FR de la zona I es 0.35", Math.Abs(ZbN(l, "FRt") - 0.35) < 1e-12);

        // Con la misma zapata en UNIFORME, otra vez contra el motor.
        Escribir(l, "zb_dist", "UNIFORME");
        ZbComparar(l, "uniforme friccionante");
    }

    [Seccion(44, "ZAPATA COMBINADA: columna de lindero, capacidad neta en zona II de colindancia")]
    private static void ZbLindero()
    {
        // C-1 de lindero: su cara izquierda en el extremo (x1 = c/2). La sección crítica a d/2 pierde un lado (αs = 30).
        var l = Calculo(ZbLibro);
        ZbDatos(l, ("L", 5.4), ("B", 2.0), ("h", 70.0), ("Df", 1.0), ("a1", 40.0), ("b1", 40.0), ("x1", 0.2), ("a2", 40.0), ("b2", 40.0),
            ("x2", 4.2), ("P1", 60.0), ("ML1", 1.5), ("MB1", 0.0), ("P2", 100.0), ("ML2", -2.0), ("MB2", 0.0), ("tt", "CAPACIDAD NETA"),
            ("qe", 50.0), ("zona", "II"), ("col", "SI"), ("gm", 1.6));
        var r = ZbComparar(l, "lindero");
        Check("lindero: el motor ve tres lados en C-1 (αs = 30)", r.Punzonamientos[0].Seccion.AlfaS == 30);
        Igual("lindero: la hoja también", ZbT(l, "lad1"), "3 lados, αs = 30");
        // r = FR·qn + γ·Df = 0.35·50 + 1.6·1.0 = 19.1 t/m² (3.3.3 a: colindancia en zona II con Df < 5 m).
        CasiRel("lindero: r = 0.35·50 + 1.6 = 19.1 t/m²", ZbN(l, "r"), 19.1, 1e-12);
        Igual("lindero: sin volado izquierdo no hay anclaje que revisar ahí", ZbEstado(l, "zb_rv_ani1"), "N/A");

        // Lindero con la carga mayor en la columna de lindero: la resultante se va hacia el extremo izquierdo y sale del tercio medio.
        ZbDatos(l, ("P1", 120.0), ("P2", 60.0));
        ZbComparar(l, "lindero cargado");
        Igual("lindero cargado: NO cumple el tercio medio (la hoja lo revisa; el motor no)", ZbEstado(l, "zb_rv_tm"), "NO CUMPLE");
    }

    [Seccion(45, "ZAPATA COMBINADA: suelo cohesivo con el agua arriba del desplante y presión admisible")]
    private static void ZbCohesivoYAdmisible()
    {
        var l = Calculo(ZbLibro);
        ZbDatos(l, ("tt", "COHESIVO"), ("cu", 6.0), ("zw", 0.8), ("zona", "II"));
        ZbComparar(l, "cohesivo");
        // Nc = 5.14(1 + 0.25·Df/B' + 0.25·B'/L') y r = cu·Nc·0.65 + pv con pv = 1.6·0.8 + (0.6 + 1)·0.4 = 1.92 t/m².
        CasiRel("cohesivo: pv = γm·Zw + (γ' + γw)(Df − Zw) = 1.92 t/m²", ZbN(l, "pv"), (1.6 * 0.8) + (1.6 * 0.4), 1e-12);
        CasiRel("cohesivo: FR = 0.65 (zona II, no colindante)", ZbN(l, "FRt"), 0.65, 1e-12);

        // Presión admisible: no es de la NTC. El motor no revisa el terreno; la hoja compara la presión de servicio (método rígido)
        // con qadm, como el motor en la zapata aislada.
        ZbDatos(l, ("tt", "PRESION ADMISIBLE"), ("qe", 14.0));
        ZbComparar(l, "admisible");
        Igual("admisible: la capacidad de carga no aplica", ZbEstado(l, "zb_rv_qa"), "N/A");
        var qs = PresionDeContacto.Lineal(ZbN(l, "L") * 100, ZbN(l, "B") * 100, ZbN(l, "PTs") * 1000, ZbN(l, "eLs") * 100, ZbN(l, "eBs") * 100);
        CasiRel($"admisible: qmáx de servicio = {qs.Maxima * 10:0.000} t/m² (PresionDeContacto.Lineal)", ZbN(l, "qmaxs"), qs.Maxima * 10, 1e-9);
        Igual("admisible: 15.24 > 14: NO cumple la presión de servicio", ZbEstado(l, "zb_rv_qs"), "NO CUMPLE");
        Igual("admisible: la hoja dice NO CUMPLE", Txt(l, "zb_estado"), "NO CUMPLE");
        Escribir(l, "zb_qe", 16.0);
        Igual("admisible con 16 t/m²: cumple", ZbEstado(l, "zb_rv_qs"), "CUMPLE");
    }

    [Seccion(46, "ZAPATA COMBINADA: casos raros sin errores (sin carga, tensión, resultante fuera, triangular, biaxial)")]
    private static void ZbCasosRaros()
    {
        void SinErrores(LibroCalculo l, string caso)
        {
            foreach (var hoja in new[] { "ZAPATA COMBINADA", "DIAGRAMAS" })
            {
                var errores = l.ValoresDeFormulas(hoja).Where(kv => kv.Value is ErrorExcel e && e.Texto != "#N/A").ToList();
                Check($"{caso}: {hoja} sin errores", errores.Count == 0,
                    string.Join(", ", errores.Take(5).Select(kv => $"{LibroConFormato.NombreColumna(kv.Key.Columna)}{kv.Key.Fila} {((ErrorExcel)kv.Value!).Texto}")));
            }
        }

        // Una columna sin carga.
        var l = Calculo(ZbLibro);
        ZbDatos(l, ("P2", 0.0), ("ML2", 0.0), ("MB2", 0.0), ("P2s", 0.0), ("ML2s", 0.0), ("MB2s", 0.0));
        SinErrores(l, "C-2 sin carga");
        ZbComparar(l, "C-2 sin carga");

        // Una columna a tensión (levantamiento).
        l = Calculo(ZbLibro);
        ZbDatos(l, ("P1", -15.0), ("ML1", 0.0), ("MB1", 0.0));
        SinErrores(l, "C-1 a tensión");
        ZbComparar(l, "C-1 a tensión");

        // Sin cargas: solo el peso propio y el relleno.
        l = Calculo(ZbLibro);
        ZbDatos(l, ("P1", 0.0), ("ML1", 0.0), ("MB1", 0.0), ("P2", 0.0), ("ML2", 0.0), ("MB2", 0.0));
        SinErrores(l, "sin cargas");
        ZbComparar(l, "sin cargas");

        // La resultante fuera de la zapata: no hay equilibrio.
        l = Calculo(ZbLibro);
        Escribir(l, "zb_ML1", 600.0);
        SinErrores(l, "resultante fuera");
        var r = ZbComparar(l, "resultante fuera");
        Igual("resultante fuera: NO cumple el equilibrio", ZbEstado(l, "zb_rv_eq"), "NO CUMPLE");
        Check("resultante fuera: el motor tampoco", r.Fallas.Any(x => x.Concepto.StartsWith("Equilibrio", StringComparison.Ordinal)));

        // LINEAL con la resultante fuera del núcleo en L (triangular), sin momento en B: exacto en la hoja.
        l = Calculo(ZbLibro);
        ZbDatos(l, ("dist", "LINEAL"), ("ML1", 0.0), ("ML2", 0.0), ("MB1", 0.0), ("MB2", 0.0), ("P1", 30.0), ("P2", 140.0), ("x2", 4.4));
        SinErrores(l, "triangular en L");
        Check("triangular en L: la hoja usa la triangular", Num(l, "zb_modo") == 3, Num(l, "zb_modo").ToString(CultureInfo.InvariantCulture));
        ZbComparar(l, "triangular en L");

        // LINEAL con la resultante fuera del núcleo en las dos direcciones: el motor itera y la hoja usa el área efectiva y lo dice.
        l = Calculo(ZbLibro);
        ZbDatos(l, ("dist", "LINEAL"), ("P1", 30.0), ("P2", 140.0), ("x2", 4.4), ("MB1", 20.0), ("MB2", 20.0));
        SinErrores(l, "biaxial fuera del núcleo");
        Check("biaxial: la hoja usa el área efectiva y lo dice", Num(l, "zb_modo") == 1, Num(l, "zb_modo").ToString(CultureInfo.InvariantCulture));
        Check("biaxial: el método rígido lo resuelve el motor", Txt(l, "zb_qmax") == "—");
    }
}
