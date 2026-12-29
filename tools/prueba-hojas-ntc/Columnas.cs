using System.Globalization;
using CadLink.Diseno;
using CadLink.Diseno.Concreto.Columnas;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;

namespace CadLink.Pruebas.HojasNtc;

// ============================================================================
//  EL LIBRO «COLUMNAS DE CONCRETO - NTC 2023» CONTRA EL MOTOR (CadLink.Diseno, Concreto/Columnas)
//
//  Cada juego de datos se escribe en el libro por nombre (como lo haría el usuario en la vista de
//  la hoja), se lee lo que calcula CadLink y se arma la misma columna en el motor
//  (ArmadosDeColumna.Rectangular, RefuerzoTransversal y ColumnaDeConcreto con el criterio de
//  Bresler) para comparar: la sección, P0, PR,máx, el punto balanceado, la flexión pura, cada
//  punto de los diagramas (nominal, de diseño y probable) contra MomentoUniaxial, la esbeltez de
//  cada combinación y cada eje, la D/C de cada combinación y su demanda que gobierna, el cortante
//  (Ve, VR, Vc, FR), el confinamiento (so, s, lo, hx, soporte lateral) y cada revisión del motor
//  contra el renglón de la hoja con su mismo concepto.
//
//  Tolerancias: 1e-9 relativo donde la hoja hace la misma cuenta que el motor (sección, esbeltez,
//  cortante, confinamiento). Los diagramas: los 49 puntos de la hoja son vértices de la poligonal
//  del motor (47 de sus 75 εt), así que su D/C coincide con la del motor salvo cuando el rayo de la
//  demanda o su carga caen en un tramo del motor que la hoja no tiene (entre dos de sus muestras):
//  ahí la hoja une con una recta dos vértices más separados, casi siempre un poco adentro (la D/C
//  sale un poco mayor) y, donde la curva no es convexa, un poco afuera. En los ejemplos difieren
//  menos de 0.15 % (se pide 0.5 %). Los Mpr y Mn a la Pu son exactos (bisección del eje neutro en
//  ln c, 24 pasos, como SeccionArmada.EstadoConCarga): 1e-6.
// ============================================================================

internal static partial class Programa
{
    private const string LibroColumnas = "COLUMNAS DE CONCRETO - NTC 2023.xlsx";

    /// <summary>El valor del renglón i (desde 0) de un nombre que es una columna de una tabla.</summary>
    private static object? ColumnasEn(LibroCalculo l, string nombre, int i)
    {
        var (h, f, c) = Donde(l, nombre);
        return l.Valor(h, f + i, c);
    }

    private static double ColumnasNum(LibroCalculo l, string nombre, int i) => ColumnasEn(l, nombre, i) is double d ? d : double.NaN;

    private static string ColumnasTxt(LibroCalculo l, string nombre, int i) =>
        Convert.ToString(ColumnasEn(l, nombre, i), CultureInfo.InvariantCulture) ?? string.Empty;

    /// <summary>El estado de una revisión de la hoja (la celda a la derecha de su relación): CUMPLE, NO CUMPLE o N/A.</summary>
    private static string ColumnasEstado(LibroCalculo l, string nombre)
    {
        var (h, f, c) = Donde(l, nombre);
        return Convert.ToString(l.Valor(h, f, c + 1), CultureInfo.InvariantCulture) ?? string.Empty;
    }

    private static VarillaCorrugada ColumnasVarilla(LibroCalculo l, string nombre) =>
        CatalogoVarillas.Por(Txt(l, nombre)) ?? throw new InvalidOperationException($"{nombre}: «{Txt(l, nombre)}» no es una varilla");

    private static bool ColumnasSi(LibroCalculo l, string nombre) => Txt(l, nombre) == "SI";

    /// <summary>La columna del motor con los datos del libro (los que el usuario escribió).</summary>
    private static ColumnaDeConcreto ColumnasDelLibro(LibroCalculo l, out RefuerzoTransversal t)
    {
        var concreto = new MaterialConcreto(Num(l, "co_fc"), ClaseConcreto.Clase1,
            Txt(l, "co_agr") == "BASALTICO" ? AgregadoGrueso.Basaltico : AgregadoGrueso.Calizo);
        var acero = new MaterialAcero(Num(l, "co_fy"));
        var estribo = ColumnasVarilla(l, "co_ve");
        var armado = ArmadosDeColumna.Rectangular(Num(l, "co_b"), Num(l, "co_h"), ColumnasVarilla(l, "co_vesq"), (int)Num(l, "co_nx"),
            ColumnasVarilla(l, "co_vx"), (int)Num(l, "co_ny"), ColumnasVarilla(l, "co_vy"), concreto, acero, Num(l, "co_rec"), estribo);
        var combinaciones = new List<CombinacionDeColumna>();

        for (var i = 0; i < 24; i++)
        {
            var nombre = ColumnasTxt(l, "co_kn", i);

            if (nombre.Length == 0)
            {
                continue;
            }

            double N(string k) => ColumnasEn(l, k, i) is double d ? d : 0.0;
            combinaciones.Add(new CombinacionDeColumna
            {
                Nombre = nombre,
                ConSismo = ColumnasTxt(l, "co_ks", i) == "SI",
                Pu = 1000 * N("co_kp"),
                MuxInferior = 1e5 * N("co_kmxi"), MuxSuperior = 1e5 * N("co_kmxs"),
                MuyInferior = 1e5 * N("co_kmyi"), MuySuperior = 1e5 * N("co_kmys"),
                MuxInferiorLateral = 1e5 * N("co_klxi"), MuxSuperiorLateral = 1e5 * N("co_klxs"),
                MuyInferiorLateral = 1e5 * N("co_klyi"), MuySuperiorLateral = 1e5 * N("co_klys"),
                Vux = 1000 * N("co_kvx"), Vuy = 1000 * N("co_kvy"),
                BetaDns = ColumnasEn(l, "co_kbd", i) is double b ? b : 0.6
            });
        }

        DatosDeEsbeltez Esbeltez(string e) => new()
        {
            Restringida = ColumnasSi(l, "co_res" + e),
            FactorK = Num(l, "co_k" + e),
            Fas = Num(l, "co_fas" + e) > 0 ? Num(l, "co_fas" + e) : null,
            SegundoOrden = ColumnasSi(l, "co_so2"),
            CargasEntreApoyos = ColumnasSi(l, "co_cea"),
            BetaDs = Num(l, "co_bds")
        };

        t = new RefuerzoTransversal
        {
            Estribo = estribo, Grapa = ColumnasVarilla(l, "co_vg"),
            GrapasParalelasAX = (int)Num(l, "co_gx"), GrapasParalelasAY = (int)Num(l, "co_gy"),
            SeparacionConfinada = Num(l, "co_so"), SeparacionCentral = Num(l, "co_s"), LongitudConfinada = Num(l, "co_lo"),
            SeparacionEnNudo = Num(l, "co_snu"), SeparacionEnTraslape = Num(l, "co_stra")
        };

        return new ColumnaDeConcreto
        {
            Armado = armado,
            Ductilidad = Txt(l, "co_duc") switch { "ALTA" => Ductilidad.Alta, "MEDIA" => Ductilidad.Media, _ => Ductilidad.Baja },
            AlturaLibre = 100 * Num(l, "co_alt"),
            PlantaBaja = ColumnasSi(l, "co_pb"),
            Grupo = Txt(l, "co_grupo") switch { "A" => GrupoDeEstructura.A, "B1" => GrupoDeEstructura.B1, _ => GrupoDeEstructura.B2 },
            TercioInferior = ColumnasSi(l, "co_ter"),
            SistemaDual = ColumnasSi(l, "co_dual"),
            ApoyaElementosDiscontinuos = ColumnasSi(l, "co_disc"),
            TamanoAgregado = Num(l, "co_tma"),
            EsbeltezEnX = Esbeltez("x"),
            EsbeltezEnY = Esbeltez("y"),
            Combinaciones = combinaciones,
            CortanteMaximoPorVigasX = Num(l, "co_vvx") > 0 ? 1000 * Num(l, "co_vvx") : null,
            CortanteMaximoPorVigasY = Num(l, "co_vvy") > 0 ? 1000 * Num(l, "co_vvy") : null,
            NudoConfinadoPorVigas = ColumnasSi(l, "co_nuc"),
            Criterio = CriterioBiaxial.Bresler
        };
    }

    /// <summary>El renglón de la hoja de cada revisión del motor, por su concepto.</summary>
    private static readonly (string Concepto, string Nombre, bool SoloEstado)[] ColumnasMapa =
    {
        ("Dimensión transversal mínima", "co_rv_dmin", false),
        ("Dimensión mayor entre la menor", "co_rv_lados", false),
        ("Menor dimensión entre la perpendicular", "co_rv_perp", false),
        ("Área bruta contra la carga axial", "co_rv_ag", false),
        ("Altura libre entre la menor dimensión", "co_rv_hb", false),
        ("fy del refuerzo longitudinal", "co_rv_fy", false),
        ("Cuantía mínima de refuerzo longitudinal", "co_rv_rmin", false),
        ("Cuantía máxima de refuerzo longitudinal", "co_rv_rmax", false),
        ("Número de barras longitudinales", "co_rv_nbar", false),
        ("Separación libre entre barras longitudinales", "co_rv_slib", false),
        ("Separación entre centros de barras longitudinales", "co_rv_scc", false),
        ("1.25Ld de la barra más gruesa contra H/2", "co_rv_ld125", false),
        ("Ld de la barra más gruesa contra 2H/3", "co_rv_ld23", false),
        ("Esbeltez H'/r para el método de amplificación (Mx)", "co_rv_esbx", false),
        ("Esbeltez H'/r para el método de amplificación (My)", "co_rv_esby", false),
        ("Número de la varilla del estribo", "co_rv_est", false),
        ("Varilla de las grapas contra la del estribo", "co_rv_grapa", false),
        ("Longitud de la zona confinada", "co_rv_lo", false),
        ("Separación del refuerzo transversal en lo", "co_rv_so", false),
        ("Separación de estribos cerrados", "co_rv_so", false),
        ("Separación del refuerzo transversal fuera de lo", "co_rv_s", false),
        ("Barras alternas sin soporte lateral seguidas", "co_rv_alt", true),
        ("Distancia libre de una barra sin soporte a una soportada", "co_rv_lib", false),
        ("Separación hx entre barras con soporte lateral", "co_rv_hx", false),
        ("Barras del perímetro sin soporte lateral", "co_rv_sop", true),
        ("Ash de las ramas paralelas a x en lo", "co_rv_ashlx", false),
        ("Ash de las ramas paralelas a y en lo", "co_rv_ashly", false),
        ("Separación del refuerzo transversal en el nudo", "co_rv_snudo", false),
        ("Ash de las ramas paralelas a x en el nudo", "co_rv_ashnx", false),
        ("Ash de las ramas paralelas a y en el nudo", "co_rv_ashny", false),
        ("Cortante en x, zona confinada (lo)", "co_rv_vlox", false),
        ("Cortante en x, fuera de lo", "co_rv_vfux", false),
        ("Dimensiones de la sección por cortante en x", "co_rv_vdimx", false),
        ("Refuerzo mínimo por cortante en x", "co_rv_avmx", false),
        ("Separación por cortante en x", "co_rv_svmx", false),
        ("Cortante en y, zona confinada (lo)", "co_rv_vloy", false),
        ("Cortante en y, fuera de lo", "co_rv_vfuy", false),
        ("Dimensiones de la sección por cortante en y", "co_rv_vdimy", false),
        ("Refuerzo mínimo por cortante en y", "co_rv_avmy", false),
        ("Separación por cortante en y", "co_rv_svmy", false),
        ("Traslape dentro de la mitad central", "co_rv_tras", false),
        ("Separación del refuerzo transversal en el traslape", "co_rv_stras", false),
    };

    /// <summary>
    /// Compara el libro (con los datos que tenga escritos) contra el motor y devuelve el resultado del
    /// motor. «tolDc»: la tolerancia relativa de las D/C de flexocompresión.
    /// </summary>
    private static ResultadoDeColumna ColumnasComparar(LibroCalculo l, string caso, double tolDc = 5e-3)
    {
        var col = ColumnasDelLibro(l, out var t);
        var r = RevisionDeColumnas.Revisar(col, t);
        var s = col.Armado.Seccion;
        var sup = r.Superficie;
        var pre = caso + ": ";

        // --- la sección
        CasiRel(pre + "Ast", Num(l, "co_Ast"), s.Ast, 1e-9);
        Igual(pre + "número de barras", (int)Num(l, "co_nbar"), col.Armado.NumeroDeBarras);
        Igual(pre + "descripción del armado", Txt(l, "co_txtarm2"), col.Armado.Descripcion);
        CasiRel(pre + "P0 (3.6.1)", 1000 * Num(l, "co_P0"), s.P0, 1e-9);
        CasiRel(pre + "PR0 = 0.65·P0", 1000 * Num(l, "co_PR0"), sup.PR0, 1e-9);
        CasiRel(pre + "tensión pura de diseño", 1000 * Num(l, "co_PRt"), sup.PRTension, 1e-9);
        CasiRel(pre + "PR,máx (5.3.2.1)", 1000 * Num(l, "co_PRmax"), sup.PRMaxima, 1e-6);
        CasiRel(pre + "punto balanceado de Mx: Pn", 1000 * Num(l, "co_Pbx"), s.PnBalanceada(Math.PI / 2), 1e-9);
        CasiRel(pre + "punto balanceado de My: Pn", 1000 * Num(l, "co_Pby"), s.PnBalanceada(0), 1e-9);
        var cb = 0.003 * s.ProfundidadDelAceroExtremo(Math.PI / 2) / (0.003 + s.Acero.Ety);
        CasiRel(pre + "punto balanceado de Mx: Mn", 1e5 * Num(l, "co_Mbx"), s.Estado(Math.PI / 2, cb).Mx, 1e-9);
        CasiRel(pre + "flexión pura de Mx, de diseño", 1e5 * Num(l, "co_MR0x"), sup.MomentoUniaxial(0, EjeDeFlexion.X, 1, TipoDeResistencia.Diseno), 1e-6);
        CasiRel(pre + "flexión pura de My, de diseño", 1e5 * Num(l, "co_MR0y"), sup.MomentoUniaxial(0, EjeDeFlexion.Y, 1, TipoDeResistencia.Diseno), 1e-6);
        CasiRel(pre + "flexión pura de Mx, nominal", 1e5 * Num(l, "co_Mn0x"), sup.MomentoUniaxial(0, EjeDeFlexion.X, 1, TipoDeResistencia.Nominal), 1e-6);
        CasiRel(pre + "flexión pura de My, nominal", 1e5 * Num(l, "co_Mn0y"), sup.MomentoUniaxial(0, EjeDeFlexion.Y, 1, TipoDeResistencia.Nominal), 1e-6);

        // --- cada punto de los diagramas contra el motor: el estado de la sección con la misma c (SeccionArmada.Estado,
        // nominal y con 1.25fy) y los de diseño sobre la poligonal del motor (SuperficieDeInteraccion.MomentoUniaxial, el corte)
        foreach (var (e, eje, theta) in new[] { ("x", EjeDeFlexion.X, Math.PI / 2), ("y", EjeDeFlexion.Y, 0.0) })
        {
            double peorD = 0, peorN = 0, peorP = 0;
            string dondeD = "", dondeN = "", dondeP = "";

            for (var i = 0; i < 49; i++)
            {
                var c = i == 0 ? double.PositiveInfinity : i == 48 ? 0 : ColumnasNum(l, "co_dc" + e, i);
                var en = s.Estado(theta, c);
                var ep = s.Estado(theta, c, SeccionArmada.FactorProbable);
                var dn = Math.Max(Math.Abs(1000 * ColumnasNum(l, "co_dpn" + e, i) - en.P) / Math.Max(1, Math.Abs(en.P)),
                    Math.Abs(1e5 * ColumnasNum(l, "co_dmn" + e, i) - (eje == EjeDeFlexion.X ? en.Mx : en.My)) / Math.Max(1e5, Math.Abs(eje == EjeDeFlexion.X ? en.Mx : en.My)));
                var dp = Math.Max(Math.Abs(1000 * ColumnasNum(l, "co_dpp" + e, i) - ep.P) / Math.Max(1, Math.Abs(ep.P)),
                    Math.Abs(1e5 * ColumnasNum(l, "co_dmp" + e, i) - (eje == EjeDeFlexion.X ? ep.Mx : ep.My)) / Math.Max(1e5, Math.Abs(eje == EjeDeFlexion.X ? ep.Mx : ep.My)));

                if (dn > peorN)
                {
                    (peorN, dondeN) = (dn, $"punto {i + 1}");
                }

                if (dp > peorP)
                {
                    (peorP, dondeP) = (dp, $"punto {i + 1}");
                }

                if (i is > 0 and < 48 && double.IsFinite(en.Et))
                {
                    Casi($"{pre}P–M{e}, punto {i + 1}: FR de la tabla 3.8.2.2", ColumnasNum(l, "co_dfr" + e, i), s.FactorDeResistencia(en), 1e-12);
                }

                var pr = ColumnasNum(l, "co_dpr" + e, i);
                var mr = ColumnasNum(l, "co_dmr" + e, i);

                if (pr < 0.999 * Num(l, "co_PRmax") && pr > 0.999 * Num(l, "co_PRt"))
                {
                    var m = sup.MomentoUniaxial(1000 * pr, eje, 1, TipoDeResistencia.Diseno);
                    var d = Math.Abs(1e5 * mr - m) / Math.Max(1, m);

                    if (d > peorD)
                    {
                        (peorD, dondeD) = (d, $"punto {i + 1}: hoja {mr:0.0000}, motor {m / 1e5:0.0000}");
                    }
                }
            }

            Check($"{pre}P–M{e}: cada punto nominal es el estado del motor con su c (≤ 1e-9)", peorN <= 1e-9, dondeN + $" {peorN:E2}");
            Check($"{pre}P–M{e}: cada punto probable (1.25fy) es el del motor con su c (≤ 1e-9)", peorP <= 1e-9, dondeP + $" {peorP:E2}");
            Check($"{pre}P–M{e}: los puntos de diseño están sobre la poligonal del motor (≤ 1e-6)", peorD <= 1e-6, dondeD);
            var dg = sup.Diagrama(eje, TipoDeResistencia.Diseno, 20);
            CasiRel($"{pre}el diagrama de diseño P–M{e} arranca en PR,máx", 1000 * ColumnasNum(l, "co_dpr" + e, 0), dg[0].P, 1e-6);
            CasiRel($"{pre}y termina en la tensión de diseño", 1000 * ColumnasNum(l, "co_dpr" + e, 48), dg[^1].P, 1e-5);
        }

        // --- el Mpr y el Mn exactos a la Pu de cada combinación (la bisección de _MPR) contra MomentoUniaxial del motor
        for (var i = 0; i < 24; i++)
        {
            if (ColumnasTxt(l, "co_kn", i).Length == 0)
            {
                continue;
            }

            var pu = 1000 * ColumnasNum(l, "co_kp", i);

            foreach (var (clave, eje, tipo) in new[] { ("mprx", EjeDeFlexion.X, TipoDeResistencia.Probable), ("mpry", EjeDeFlexion.Y, TipoDeResistencia.Probable),
                                                       ("mnx", EjeDeFlexion.X, TipoDeResistencia.Nominal), ("mny", EjeDeFlexion.Y, TipoDeResistencia.Nominal) })
            {
                var m = sup.MomentoUniaxial(pu, eje, 1, tipo);
                var c = s.EstadoConCarga(eje == EjeDeFlexion.X ? Math.PI / 2 : 0, pu, tipo == TipoDeResistencia.Probable ? SeccionArmada.FactorProbable : 1);
                // Cerca de un salto de P(c) (cuando el bloque alcanza una capa) puede haber dos estados con la misma P: el
                // de la hoja es el de su bisección, que es la de SeccionArmada.EstadoConCarga.
                var dm = c is null ? 0 : Math.Max(0, eje == EjeDeFlexion.X ? c.Mx : c.My);
                CasiRel($"{pre}{ColumnasTxt(l, "co_kn", i)}: {clave} exacto a la Pu", 1e5 * ColumnasNum(l, "co_M" + clave, i), dm, 1e-6);

                if (Math.Abs(m - dm) > 1e-6 * Math.Max(1, m))
                {
                    Console.WriteLine($"      (nota: MomentoUniaxial da {m / 1e5:0.0000} y EstadoConCarga {dm / 1e5:0.0000} t·m: dos estados con la misma P)");
                }
            }
        }

        // --- la esbeltez de cada combinación (EsbeltezDeColumnas.Amplificar)
        var k = 0;

        for (var i = 0; i < 24; i++)
        {
            if (ColumnasTxt(l, "co_kn", i).Length == 0)
            {
                continue;
            }

            foreach (var e in new[] { "x", "y" })
            {
                var es = r.Esbeltez[(2 * k) + (e == "x" ? 0 : 1)];
                var n = ColumnasTxt(l, "co_kn", i);
                Check($"{pre}{n}, {e}: ¿a lo largo?", (ColumnasNum(l, $"co_elar{e}", i) == 1) == es.RevisarALoLargo, es.Nota);
                CasiRel($"{pre}{n}, {e}: momento inferior de diseño", 1e5 * ColumnasNum(l, $"co_emid{e}", i), es.MomentoInferior, 1e-9);
                CasiRel($"{pre}{n}, {e}: momento superior de diseño", 1e5 * ColumnasNum(l, $"co_emsd{e}", i), es.MomentoSuperior, 1e-9);

                if (es.RevisarALoLargo && es.Estable)
                {
                    CasiRel($"{pre}{n}, {e}: Cm", ColumnasNum(l, $"co_ecm{e}", i), es.Cm, 1e-9);
                    CasiRel($"{pre}{n}, {e}: Pc", 1000 * ColumnasNum(l, $"co_epc{e}", i), es.Pc, 1e-9);
                    CasiRel($"{pre}{n}, {e}: Fab", ColumnasNum(l, $"co_efab{e}", i), es.Fab, 1e-9);
                    CasiRel($"{pre}{n}, {e}: Mc", 1e5 * ColumnasNum(l, $"co_emc{e}", i), es.Mc, 1e-9);
                    CasiRel($"{pre}{n}, {e}: Mc sin la mínima", 1e5 * ColumnasNum(l, $"co_emcs{e}", i), es.McSinMinimo, 1e-9);
                }

                if (!es.Restringida && double.IsPositiveInfinity(es.Fas))
                {
                    // Fas infinito con la columna sola: la hoja lo marca (fasinf = 1) y deja Fas = 1 en sus cuentas.
                    Check($"{pre}{n}, {e}: Fas infinito, la hoja lo marca inestable", ColumnasNum(l, $"co_efasinf{e}", i) == 1);
                    CasiRel($"{pre}{n}, {e}: Pc de la columna sola", 1000 * Num(l, $"co_pcs{e}"), es.Pc, 1e-9);
                }
                else if (!es.Restringida)
                {
                    CasiRel($"{pre}{n}, {e}: Fas", ColumnasNum(l, $"co_efas{e}", i), es.Fas, 1e-9);
                }
            }

            k++;
        }

        // --- la flexocompresión de cada combinación: la D/C de la demanda que gobierna (Bresler) y cuál es
        k = 0;
        var peorDc = 0.0;
        var dondeDc = string.Empty;

        for (var i = 0; i < 24; i++)
        {
            var nombre = ColumnasTxt(l, "co_kn", i);

            if (nombre.Length == 0)
            {
                continue;
            }

            var demandas = r.Demandas.Where(d => d.Combinacion == nombre).ToList();

            if (ColumnasNum(l, "co_kp", i) <= 0)
            {
                // Con Pu ≤ 0 el motor usa la relación radial contra la superficie y la hoja la suma lineal
                // Mux/MRx + Muy/MRy a esa carga (del lado de la seguridad): se revisan aparte.
                continue;
            }

            var gob = demandas.Aggregate((a, b) => b.Relacion > a.Relacion ? b : a);
            var dcHoja = ColumnasNum(l, "co_rdc_", i);
            var dif = Math.Abs(dcHoja - gob.Relacion) / Math.Max(1e-3, gob.Relacion);

            if (dif > peorDc)
            {
                (peorDc, dondeDc) = (dif, $"{nombre}: hoja {dcHoja:0.000000}, motor {gob.Relacion:0.000000} ({gob.Ubicacion})");
            }

            if (gob.Relacion < 50)
            {
                Igual($"{pre}{nombre}: la demanda que gobierna", ColumnasTxt(l, "co_rub_", i), gob.Ubicacion);
                CasiRel($"{pre}{nombre}: Mux de diseño", 1e5 * ColumnasNum(l, "co_rmx_", i), gob.Mux, 1e-9);
                CasiRel($"{pre}{nombre}: Muy de diseño", 1e5 * ColumnasNum(l, "co_rmy_", i), gob.Muy, 1e-9);

                // Bresler de esa demanda (SuperficieDeInteraccion.Bresler): PRx, PRy y PR de la ec. 5.4.1.2.a.
                if (sup.Bresler(gob.Pu, gob.Mux, gob.Muy) is { } br)
                {
                    CasiRel($"{pre}{nombre}: PRx de Bresler", 1000 * ColumnasNum(l, "co_rprx_", i), br.PRx, tolDc);
                    CasiRel($"{pre}{nombre}: PRy de Bresler", 1000 * ColumnasNum(l, "co_rpry_", i), br.PRy, tolDc);
                    CasiRel($"{pre}{nombre}: PR de Bresler (ec. 5.4.1.2.a)", 1000 * ColumnasNum(l, "co_rpr_", i), br.PR, tolDc);
                    Igual($"{pre}{nombre}: la ecuación de Bresler", ColumnasTxt(l, "co_rec_", i), br.Ecuacion.StartsWith("5.4.1.2.b", StringComparison.Ordinal) ? "5.4.1.2.b" : "5.4.1.2.a");
                }
            }

            Check($"{pre}{nombre}: cumple o no como el motor", (dcHoja <= 1) == (gob.Relacion <= 1), $"hoja {dcHoja:0.0000}, motor {gob.Relacion:0.0000}");
            k++;
        }

        Check($"{pre}D/C de flexocompresión de cada combinación contra el motor (≤ {tolDc:P2})", peorDc <= tolDc, dondeDc);
        Console.WriteLine($"      (la mayor diferencia de D/C con el motor: {peorDc:P4}{(dondeDc.Length > 0 ? "; " + dondeDc : "")})");

        // --- el cortante (CortanteDeColumnas)
        foreach (var (e, c) in new[] { ("x", r.CortanteX!), ("y", r.CortanteY!) })
        {
            CasiRel($"{pre}cortante en {e}: Ve", 1000 * Num(l, "co_Ve" + e), c.Ve, 1e-6);
            CasiRel($"{pre}cortante en {e}: Mpr máximo", 1e5 * Num(l, "co_Mprm" + (e == "x" ? "y" : "x")), c.MprPositivo, 1e-6);
            var gi = (int)Num(l, "co_gv" + e);
            var gnom = ColumnasTxt(l, "co_kn", gi - 1);
            Igual($"{pre}cortante en {e}: la combinación que gobierna", gnom.Length > 0 ? gnom : "sin combinaciones", c.Combinacion);
            CasiRel($"{pre}cortante en {e}: fuerza de diseño", 1000 * Num(l, "co_vd" + e), c.VDiseno, 1e-6);
            CasiRel($"{pre}cortante en {e}: Vc en lo", 1000 * Num(l, "co_vcl" + e), c.VcEnLo, 1e-9);
            CasiRel($"{pre}cortante en {e}: Vc fuera de lo", 1000 * Num(l, "co_vcf" + e), c.VcFuera, 1e-9);
            CasiRel($"{pre}cortante en {e}: FR", Num(l, "co_frv" + e), c.FR, 1e-12);
            CasiRel($"{pre}cortante en {e}: VR en lo", 1000 * Num(l, "co_vrl" + e), c.VREnLo, 1e-6);
            CasiRel($"{pre}cortante en {e}: VR fuera de lo", 1000 * Num(l, "co_vrfu" + e), c.VRFuera, 1e-6);
        }

        // --- el confinamiento (RevisionDeColumnas.Limites, ArregloTransversal)
        CasiRel(pre + "so máxima", Num(l, "co_somax"), r.SeparacionConfinadaMaxima, 1e-9);
        CasiRel(pre + "separación máxima fuera de lo", Num(l, "co_scmax"), r.SeparacionCentralMaxima, 1e-9);
        Casi(pre + "lo requerida", Num(l, "co_loreq"), r.LongitudConfinadaRequerida, 1e-9);
        CasiRel(pre + "separación máxima en el nudo", Num(l, "co_snmax"), r.SeparacionEnNudoMaxima, 1e-9);
        Casi(pre + "hx", Num(l, "co_hx"), r.Arreglo.Hx, 1e-9);
        Casi(pre + "libre máxima a una soportada", Num(l, "co_libmax"), r.Arreglo.LibreMaxima, 1e-9);
        Igual(pre + "barras alternas soportadas", Txt(l, "co_alter") == "SI", r.Arreglo.AlternasSoportadas);
        Igual(pre + "barras con soporte lateral, nl", (int)Num(l, "co_nl"), r.Arreglo.Nl);
        CasiRel(pre + "Pu máxima con sismo", 1000 * Num(l, "co_Pumax"), r.PuMaxima, 1e-9);

        // --- cada revisión del motor contra su renglón; las de la hoja que el motor no hizo dicen N/A
        var usados = new HashSet<string>();

        foreach (var rev in r.Revisiones)
        {
            if (rev.Concepto.StartsWith("Flexocompresión: ", StringComparison.Ordinal))
            {
                continue;
            }

            if (rev.Concepto.StartsWith("Estabilidad de la columna", StringComparison.Ordinal))
            {
                Igual($"{pre}{rev.Concepto}: la hoja dice NO CUMPLE", ColumnasEstado(l, "co_rv_estab"), rev.Cumple ? "CUMPLE" : "NO CUMPLE");
                usados.Add("co_rv_estab");
                continue;
            }

            var m = ColumnasMapa.FirstOrDefault(x => rev.Concepto.StartsWith(x.Concepto, StringComparison.Ordinal));

            if (m.Nombre is null)
            {
                Check($"{pre}la revisión del motor «{rev.Concepto}» está en la hoja", false);
                continue;
            }

            usados.Add(m.Nombre);
            var estado = ColumnasEstado(l, m.Nombre);
            Igual($"{pre}{rev.Concepto}: {(rev.Cumple ? "cumple" : "NO CUMPLE")} como el motor", estado, rev.Cumple ? "CUMPLE" : "NO CUMPLE");

            if (!m.SoloEstado && double.IsFinite(rev.Indice))
            {
                CasiRel($"{pre}{rev.Concepto}: D/C", Num(l, m.Nombre), rev.Indice, 1e-6);
            }
        }

        foreach (var m in ColumnasMapa.Select(x => x.Nombre).Distinct().Where(x => !usados.Contains(x)))
        {
            Igual($"{pre}{m}: el motor no la revisa y la hoja dice N/A", ColumnasEstado(l, m), "N/A");
        }

        if (!usados.Contains("co_rv_estab"))
        {
            Check($"{pre}sin combinaciones inestables la hoja no reprueba la estabilidad", ColumnasEstado(l, "co_rv_estab") != "NO CUMPLE");
        }

        var cumpleHoja = Txt(l, "co_estado") == "CUMPLE";
        Igual($"{pre}estado global como el motor", cumpleHoja, r.Cumple);

        // Para el reporte: los resultados principales, hoja contra motor.
        void T(string que, double hoja, double motor) =>
            Console.WriteLine($"      [tabla] {caso} | {que} | {hoja:0.####} | {motor:0.####} | {(Math.Abs(motor) > 1e-12 ? (hoja - motor) / motor * 100 : 0):0.000} %");
        T("P0 (t)", Num(l, "co_P0"), s.P0 / 1000);
        T("PR,máx (t)", Num(l, "co_PRmax"), sup.PRMaxima / 1000);
        T("Pb de Mx (t)", Num(l, "co_Pbx"), s.PnBalanceada(Math.PI / 2) / 1000);
        T("MR con P = 0, Mx (t·m)", Num(l, "co_MR0x"), sup.MomentoUniaxial(0, EjeDeFlexion.X, 1, TipoDeResistencia.Diseno) / 1e5);
        T("Mn con P = 0, My (t·m)", Num(l, "co_Mn0y"), sup.MomentoUniaxial(0, EjeDeFlexion.Y, 1, TipoDeResistencia.Nominal) / 1e5);
        T("D/C máxima de flexocompresión", Num(l, "co_dcmax"), r.Demandas.Count == 0 ? 0 : r.Demandas.Where(d => d.Pu > 0 || true).Max(d => d.Relacion));
        T("Ve en x (t)", Num(l, "co_Vex"), r.CortanteX!.Ve / 1000);
        T("VR en lo, y (t)", Num(l, "co_vrly"), r.CortanteY!.VREnLo / 1000);
        T("so máxima (cm)", Num(l, "co_somax"), r.SeparacionConfinadaMaxima);
        T("hx (cm)", Num(l, "co_hx"), r.Arreglo.Hx);
        return r;
    }

    /// <summary>Borra las combinaciones de la hoja (todas sus celdas de datos).</summary>
    private static void ColumnasSinCombinaciones(LibroCalculo l)
    {
        foreach (var k in new[] { "co_kn", "co_ks", "co_kp", "co_kmxi", "co_kmxs", "co_kmyi", "co_kmys", "co_kvx", "co_kvy", "co_kbd", "co_klxi", "co_klxs", "co_klyi", "co_klys" })
        {
            var (h, f, c) = Donde(l, k);

            for (var i = 0; i < 24; i++)
            {
                l.Escribir(h, f + i, c, string.Empty, out _);
            }
        }
    }

    /// <summary>Escribe una combinación en el renglón i (t y t·m): nombre, sismo, Pu, Mux inf/sup, Muy inf/sup, Vux, Vuy y las partes laterales.</summary>
    private static void ColumnasCombinacion(LibroCalculo l, int i, string nombre, bool sismo, double pu, double mxi, double mxs, double myi, double mys,
        double vx, double vy, double bd = 0.6, double lxi = 0, double lxs = 0, double lyi = 0, double lys = 0)
    {
        void W(string k, object v)
        {
            var (h, f, c) = Donde(l, k);
            var texto = v is double d ? d.ToString("R", CultureInfo.InvariantCulture) : Convert.ToString(v, CultureInfo.InvariantCulture) ?? string.Empty;

            if (!l.Escribir(h, f + i, c, texto, out var error))
            {
                throw new InvalidOperationException($"{k}[{i}]: {error}");
            }
        }

        W("co_kn", nombre);
        W("co_ks", sismo ? "SI" : "NO");
        W("co_kp", pu);
        W("co_kmxi", mxi);
        W("co_kmxs", mxs);
        W("co_kmyi", myi);
        W("co_kmys", mys);
        W("co_kvx", vx);
        W("co_kvy", vy);
        W("co_kbd", bd);
        W("co_klxi", lxi);
        W("co_klxs", lxs);
        W("co_klyi", lyi);
        W("co_klys", lys);
    }

    [Seccion(10, "Columnas de concreto: el libro nuevo")]
    private static void ColumnasLibroNuevo()
    {
        RevisarLibroNuevo(LibroColumnas, minimoDeDatos: 40);

        var l = Calculo(LibroColumnas);
        var formato = LibroConFormato.Abrir(RutaDeLibro(LibroColumnas));
        Check("columnas: se ven COLUMNA, COMBINACIONES, DIAGRAMA, NUDO y ETABS; _ARMADO, _COMB, _MPR, _CADLINK3D, _COLORES y _FUERZAS no",
            formato.Hojas.Where(h => !h.Oculta).Select(h => h.Nombre).SequenceEqual(new[] { "COLUMNA", "COMBINACIONES", "DIAGRAMA", "NUDO", "ETABS" })
            && new[] { "_ARMADO", "_COMB", "_MPR", "_CADLINK3D", "_COLORES", "_FUERZAS" }.All(x => formato.Hojas.Any(h => h.Nombre == x && h.Oculta)),
            string.Join(", ", formato.Hojas.Select(h => h.Nombre + (h.Oculta ? " (oculta)" : ""))));

        // La hoja ETABS: lo que CadLinkColumnas.bas (los botones de CadLink que la llenan) conoce de ella. Si columnas.py la
        // cambia, el módulo tiene que cambiar con ella.
        var enc = new[] { "Columna", "Piso", "Sección", "b (cm)", "h (cm)", "L (m)", "H (m)", "f'c (kg/cm²)", "Planta baja", "Tercio inferior", "Varilla",
            "Barras en cada cara b", "Barras en cada cara h", "Recubrimiento (cm)", "Estribo", "Grapa", "Ramas en x", "Ramas en y", "so (cm)", "s (cm)", "lo (cm)",
            "fyt (kg/cm²)", "Restringida para Mx", "k para Mx", "Fas para Mx", "Restringida para My", "k para My", "Fas para My", "Pu máx (t)", "Mux máx (t·m)",
            "Muy máx (t·m)", "De dónde salen los datos (al leer)" };
        var res = new[] { "Resultado", "D/C flexocompresión", "Combinación que gobierna", "V/VR cortante", "Combinación que gobierna", "Esbeltez", "Confinamiento",
            "Revisión que gobierna", "Revisiones que no cumplen" };
        var hojaEtabs = formato.Hoja("ETABS")!;
        Check("columnas, ETABS: los encabezados de B14 a AG14 y de AI14 a AQ14 (y de AS14 a BB14, ocultas) son los que conoce CadLinkColumnas",
            enc.Select((t, j) => Equals(Celda(l, "ETABS", LibroConFormato.NombreColumna(2 + j) + "14"), t)).All(x => x)
            && res.Select((t, j) => Equals(Celda(l, "ETABS", LibroConFormato.NombreColumna(35 + j) + "14"), t) && Equals(Celda(l, "ETABS", LibroConFormato.NombreColumna(45 + j) + "14"), t)).All(x => x)
            && Equals(Celda(l, "ETABS", "BB14"), enc[^1]) && Enumerable.Range(45, 10).All(c => hojaEtabs.AnchoColumna(c) < 0.01));
        Check("columnas, ETABS: AI15:AQ1014 muestran lo de AS15:BA1014 y AG15:AG1014 lo de BB (mil columnas con fórmula), y el área de impresión llega a la primera (A1:AQ15)",
            Enumerable.Range(0, 9).All(j => l.EsFormula("ETABS", 15, 35 + j) && l.EsFormula("ETABS", 1014, 35 + j)) && !l.EsFormula("ETABS", 1015, 35)
            && l.EsFormula("ETABS", 15, 33) && l.EsFormula("ETABS", 1014, 33) && !l.EsFormula("ETABS", 1015, 33)
            && Equals(l.Valor("ETABS", 15, 35), string.Empty) && Equals(l.Valor("ETABS", 15, 33), string.Empty) && formato.Info("ETABS")?.AreaDeImpresion.SingleOrDefault().ToString() == "A1:AQ15",
            string.Join(",", formato.Info("ETABS")?.AreaDeImpresion.Select(a => a.ToString()) ?? Array.Empty<string>()));
        Check("columnas, ETABS: las combinaciones del grupo B se usan por omisión, como en la hoja ETABS de MUROS, y las que tienen sismo son las envolventes",
            Txt(l, "co_etcomb") == "ENVOL X DIN, ENVOL Y DIN, 1.3 CM + 1.5 CVMAX, 1.4 CARGA MAX" && Txt(l, "co_etsis") == "ENVOL X DIN, ENVOL Y DIN", Txt(l, "co_etcomb"));
        var piezas = Enumerable.Range(2, 7).Select(k => k.ToString(CultureInfo.InvariantCulture)).ToArray();
        Check("columnas, ETABS: planta baja, tercio inferior y si es restringida para Mx y para My se eligen de SI/NO, la varilla, el estribo y la grapa de las listas "
              + "de COLUMNA, y las barras de cada cara y las ramas de 2 a 8, en los mil renglones (las medidas, el recubrimiento, so, s, lo, fyt, k y Fas se escriben)",
            new[] { 10, 11, 24, 27 }.All(c => l.Opciones("ETABS", 15, c)?.SequenceEqual(new[] { "SI", "NO" }) == true && l.Opciones("ETABS", 1014, c)?.SequenceEqual(new[] { "SI", "NO" }) == true)
            && l.Opciones("ETABS", 500, 12)?.SequenceEqual(l.Opciones("COLUMNA", Donde(l, "co_vesq").Fila, 3) ?? Array.Empty<string>()) == true
            && new[] { 16, 17 }.All(c => l.Opciones("ETABS", 15, c)?.SequenceEqual(l.Opciones("COLUMNA", Donde(l, "co_ve").Fila, 3) ?? Array.Empty<string>()) == true)
            && l.Opciones("COLUMNA", Donde(l, "co_vg").Fila, 3)?.SequenceEqual(l.Opciones("COLUMNA", Donde(l, "co_ve").Fila, 3) ?? Array.Empty<string>()) == true
            && new[] { 13, 14, 18, 19 }.All(c => l.Opciones("ETABS", 700, c)?.SequenceEqual(piezas) == true)
            && new[] { 5, 6, 8, 9, 15, 20, 21, 22, 23, 25, 26, 28, 29, 30, 33 }.All(c => l.Opciones("ETABS", 15, c) is null));
        Check("columnas, ETABS: los estribos y la esbeltez que van en cada renglón son datos de COLUMNA (lo que usa CadLinkColumnas para llenarlos, y la lo, so y s que pide la norma)",
            new[] { "co_ve", "co_vg", "co_gx", "co_gy", "co_so", "co_s", "co_lo", "co_fyt", "co_resx", "co_kx", "co_fasx", "co_resy", "co_ky", "co_fasy" }
                .All(n => Donde(l, n).Hoja == "COLUMNA" && !l.EsFormula("COLUMNA", Donde(l, n).Fila, Donde(l, n).Columna))
            && new[] { "co_loreq", "co_somax", "co_scmax" }.All(n => Donde(l, n).Hoja == "COLUMNA" && l.EsFormula("COLUMNA", Donde(l, n).Fila, Donde(l, n).Columna)));
        Check("columnas, _FUERZAS: los encabezados de B4 a L4", new[] { "Columna", "Piso", "Combinación", "Extremo", "Paso", "P (t)", "V2 (t)", "V3 (t)", "T (t·m)", "M2 (t·m)", "M3 (t·m)" }
            .Select((t, j) => Equals(Celda(l, "_FUERZAS", LibroConFormato.NombreColumna(2 + j) + "4"), t)).All(x => x));
        Igual("columnas: el ejemplo cumple todo", Txt(l, "co_estado"), "CUMPLE");
        Igual("columnas: el nudo del ejemplo cumple", Txt(l, "co_nestado"), "CUMPLE");

        // La vista de la hoja: los datos son datos, con su unidad; las listas; las tablas y las gráficas.
        var app = AppDeHoja.Armar(l, formato, "COLUMNA", LibroColumnas);
        var renglones = app.Bloques.SelectMany(b => b.Partes).OfType<RenglonApp>().ToList();
        var b0 = renglones.FirstOrDefault(r => r.Etiqueta.StartsWith("Ancho de la sección en x", StringComparison.Ordinal));
        Check("columnas, vista: «Ancho de la sección en x» es un dato en cm", b0 is not null && b0.Valores.Any(v => v.EsDato) && b0.Unidad == "cm",
            b0 is null ? "no está" : $"{b0.Unidad} {string.Join(";", b0.Valores.Select(v => v.EsDato))}");
        var duc = renglones.FirstOrDefault(r => r.Etiqueta.StartsWith("Grado de ductilidad", StringComparison.Ordinal));
        Check("columnas, vista: la ductilidad se elige de BAJA/MEDIA/ALTA", duc?.Valores.FirstOrDefault()?.Opciones?.SequenceEqual(new[] { "BAJA", "MEDIA", "ALTA" }) == true);
        var esq = renglones.FirstOrDefault(r => r.Etiqueta.StartsWith("Varilla de las cuatro esquinas", StringComparison.Ordinal));
        Check("columnas, vista: la varilla de las esquinas se elige del catálogo (#3 a #12)", esq?.Valores.FirstOrDefault()?.Opciones?.Contains("#8") == true);
        Check("columnas, vista: COLUMNA no tiene tablas sueltas", !app.Bloques.SelectMany(b => b.Partes).OfType<TablaApp>().Any());
        var comb = AppDeHoja.Armar(l, formato, "COMBINACIONES", LibroColumnas);
        var tablas = comb.Bloques.SelectMany(b => b.Partes).OfType<TablaApp>().ToList();
        Check("columnas, vista: COMBINACIONES trae la tabla de demandas (15 columnas) y la de resultados (17)",
            tablas.Count == 2 && tablas[0].Encabezados.Count == 15 && tablas[1].Encabezados.Count == 17,
            string.Join(" | ", tablas.Select(t => $"{t.Encabezados.Count} columnas, {t.Filas.Count} renglones")));
        Check("columnas, vista: las demandas son datos", comb.Datos >= 9 * 14, $"{comb.Datos} datos");
        var diag = AppDeHoja.Armar(l, formato, "DIAGRAMA", LibroColumnas);
        var td = diag.Bloques.SelectMany(b => b.Partes).OfType<TablaApp>().ToList();
        Check("columnas, vista: DIAGRAMA trae las capas y las cuatro tablas de 49 puntos, sin datos que escribir",
            td.Count(t => t.Filas.Count + t.Omitidas == 49) == 4 && diag.Datos == 0, string.Join(" | ", td.Select(t => $"{t.Filas.Count}+{t.Omitidas}")) + $"; {diag.Datos} datos");
        Check("columnas, vista: DIAGRAMA trae sus dos gráficas", diag.Graficas.Count() == 2);
        var g = diag.Graficas.FirstOrDefault();
        Check("columnas, vista: la gráfica P–Mx lleva las demandas como puntos sin línea",
            g is not null && g.Series.Any(x => x.Nombre == "Cumple") && g.Series.Where(x => x.Nombre is "Cumple" or "No cumple").All(x => x.Marcadores),
            g is null ? "" : string.Join(", ", g.Series.Select(x => $"{x.Nombre} ({x.X.Count}, marcadores {x.Marcadores})")));
        var nudo = AppDeHoja.Armar(l, formato, "NUDO", LibroColumnas);
        Check("columnas, vista: NUDO tiene datos y revisiones", nudo.Datos >= 20 && nudo.Resultados > 10, $"{nudo.Datos} datos, {nudo.Resultados} resultados");

        // Los colores de STRUCTURAL DESIGN y su par del tema oscuro.
        var colores = g?.Series.ToDictionary(x => x.Nombre, x => x.Color.ToUpperInvariant()) ?? new Dictionary<string, string>();
        Check("columnas, colores: diseño 334155 y nominal 6B7280 (tema claro de STRUCTURAL DESIGN)",
            colores.GetValueOrDefault("Diseño ϕPn–ϕMn") == "334155" && colores.GetValueOrDefault("Nominal Pn–Mn") == "6B7280",
            string.Join(", ", colores.Select(kv => $"{kv.Key} {kv.Value}")));
        using (var z = System.IO.Compression.ZipFile.OpenRead(RutaDeLibro(LibroColumnas)))
        {
            foreach (var n in new[] { "chart1", "chart2" })
            {
                var xml = new StreamReader(z.GetEntry($"xl/charts/{n}.xml")!.Open()).ReadToEnd();
                Check($"columnas, colores ({n}): «Cumple» en 2E9D4A y «No cumple» en DC2626, sin línea",
                    System.Text.RegularExpressions.Regex.IsMatch(xml, "<c:v>Cumple</c:v>.*?<a:noFill/>.*?<c:marker>.*?2E9D4A")
                    && System.Text.RegularExpressions.Regex.IsMatch(xml, "<c:v>No cumple</c:v>.*?<a:noFill/>.*?<c:marker>.*?DC2626"));
            }
        }

        Check("columnas, colores: CadLink_Colores con el par oscuro (334155 → CBD5E1, 6B7280 → 98A2AE; verde y rojo iguales)",
            formato.Nombres.ContainsKey("CadLink_Colores") && Equals(Celda(l, "_COLORES", "B4"), "334155") && Equals(Celda(l, "_COLORES", "C4"), "CBD5E1")
            && Equals(Celda(l, "_COLORES", "B5"), "6B7280") && Equals(Celda(l, "_COLORES", "C5"), "98A2AE")
            && Equals(Celda(l, "_COLORES", "B6"), "2E9D4A") && Equals(Celda(l, "_COLORES", "C6"), "2E9D4A")
            && Equals(Celda(l, "_COLORES", "B7"), "DC2626") && Equals(Celda(l, "_COLORES", "C7"), "DC2626"));

        // El diagrama 3D: la sección, las varillas desde la esquina de abajo a la izquierda (como el motor + b/2, h/2) y las demandas.
        Igual("columnas, 3D: forma", Convert.ToString(Celda(l, "_CADLINK3D", "B4"), CultureInfo.InvariantCulture), "RECTANGULAR");
        CasiRel("columnas, 3D: B = b", (double)Celda(l, "_CADLINK3D", "B5")!, Num(l, "co_b"), 1e-12);
        CasiRel("columnas, 3D: H = h", (double)Celda(l, "_CADLINK3D", "B6")!, Num(l, "co_h"), 1e-12);
        var col = ColumnasDelLibro(l, out _);
        var barras = col.Armado.Seccion.Barras;
        var (hb, fb, cb) = Donde(l, "CadLink_3D_Barras");
        var hoja3d = new List<(double X, double Y, double D)>();

        for (var i = 0; i < 28; i++)
        {
            if (l.Valor(hb, fb + i, cb + 2) is double d && d > 0)
            {
                hoja3d.Add(((double)l.Valor(hb, fb + i, cb)!, (double)l.Valor(hb, fb + i, cb + 1)!, d));
            }
        }

        Igual("columnas, 3D: tantas varillas como el motor", hoja3d.Count, barras.Count);
        Check("columnas, 3D: cada varilla del motor está en el bloque (X = x + b/2, Y = y + h/2, su diámetro)",
            barras.All(bm => hoja3d.Any(v => Math.Abs(v.X - (bm.X + Num(l, "co_b") / 2)) < 1e-9 && Math.Abs(v.Y - (bm.Y + Num(l, "co_h") / 2)) < 1e-9
                                             && Math.Abs(v.D - bm.Diametro) < 1e-12)));
        var (hd, fd, cd) = Donde(l, "CadLink_3D_Demandas");
        Igual("columnas, 3D: la primera demanda es la primera combinación", Convert.ToString(l.Valor(hd, fd, cd), CultureInfo.InvariantCulture), "1.3CM+1.5CV");
        CasiRel("columnas, 3D: con la D/C de la hoja", (double)l.Valor(hd, fd, cd + 4)!, ColumnasNum(l, "co_rdc_", 0), 1e-12);
        CasiRel("columnas, 3D: y su Mux de diseño", (double)l.Valor(hd, fd + 3, cd + 2)!, ColumnasNum(l, "co_rmx_", 3), 1e-12);
    }

    [Seccion(11, "Columnas de concreto: el ejemplo (ductilidad media, no restringida con Fas) contra el motor y a mano")]
    private static void ColumnasEjemplo()
    {
        var l = Calculo(LibroColumnas);
        var r = ColumnasComparar(l, "ejemplo");

        // A mano: 40 × 50 con 4#8 + 6#6: Ast = 4·5.06707 + 6·2.85023 = 20.26830 + 17.10138 = 37.36968 cm²;
        // P0 = 212.5(2 000 − 37.36968) + 4 200·37.36968 = 417 058.9 + 156 952.7 = 574 011.6 kg (3.6.1, ec. 9.7.3.1.c).
        CasiRel("ejemplo, a mano: P0 = f''c(Ag − Ast) + fy·Ast = 574.012 t", Num(l, "co_P0"), 574.0116, 1e-6);
        // lo = el mayor de 270/6 = 45, 50 y 60 = 60 cm; so = el menor de 8·1.905 = 15.24, 20 y 40/4 = 10 cm (7.4.4.2.2).
        Casi("ejemplo, a mano: lo = 60 cm (7.4.4.2.2)", Num(l, "co_loreq"), 60, 1e-12);
        Casi("ejemplo, a mano: so = 10 cm (7.4.4.2.2)", Num(l, "co_somax"), 10, 1e-12);
        // Bresler de la combinación que gobierna (5.4.1.2.a): 1/PR = 1/PRx + 1/PRy − 1/PR0 y D/C = Pu/PR.
        var prx = Num(l, "co_gprx");
        var pry = Num(l, "co_gpry");
        var pr0 = Num(l, "co_PR0");
        CasiRel("ejemplo, a mano: PR = 1/(1/PRx + 1/PRy − 1/PR0)", Num(l, "co_gpr"), 1 / ((1 / prx) + (1 / pry) - (1 / pr0)), 1e-12);
        CasiRel("ejemplo, a mano: D/C = Pu/PR", Num(l, "co_dcmax"), Num(l, "co_gpu") / Num(l, "co_gpr"), 1e-12);
        // Vc de 1.3CM+1.5CV en y (5.5.3.1.1.a): bw = 40, d = 0.8·50 = 40; Pu/6Ag = 105 000/12 000 = 8.75 ≤ 12.5;
        // (0.5·15.811388 + 8.75)·1 600 = 26 649.1 kg; la b con el acero de la mitad opuesta, ρ = (2·5.06707 + 2.85023
        // + 2·2.85023)/1 600 = 0.011678: (2·0.011678^⅓·15.811388 + 8.75)·1 600 = (2·0.22688·15.811388 + 8.75)·1 600
        // = 25 479 kg → gobierna la a (5.5.3.1.1: la mayor de las dos).
        CasiRel("ejemplo, a mano: Vc en y de 1.3CM+1.5CV = 26.649 t", ColumnasNum(l, "co_vyvc", 0), 26.6491, 1e-5);
        Igual("ejemplo: el motor dice que cumple", r.Cumple, true);
        Check("ejemplo: en media hay cortante por capacidad", r.CortanteX!.Ve > 0 && r.CortanteY!.Ve > 0);
    }

    [Seccion(12, "Columnas de concreto: ductilidad alta, 12#8, carga axial alta y grapas, contra el motor")]
    private static void ColumnasAlta()
    {
        var l = Calculo(LibroColumnas);
        Escribir(l, "co_duc", "ALTA");
        Escribir(l, "co_b", 50.0);
        Escribir(l, "co_h", 50.0);
        Escribir(l, "co_alt", 3.0);
        Escribir(l, "co_fc", 300.0);
        Escribir(l, "co_vesq", "#8");
        Escribir(l, "co_nx", 2.0);
        Escribir(l, "co_vx", "#8");
        Escribir(l, "co_ny", 2.0);
        Escribir(l, "co_vy", "#8");
        Escribir(l, "co_ve", "#4");
        Escribir(l, "co_vg", "#4");
        Escribir(l, "co_gx", 2.0);
        Escribir(l, "co_gy", 2.0);
        Escribir(l, "co_so", 10.0);
        Escribir(l, "co_s", 15.0);
        Escribir(l, "co_lo", 60.0);
        Escribir(l, "co_resx", "SI");
        Escribir(l, "co_kx", 1.0);
        Escribir(l, "co_fasy", 0.0);
        ColumnasSinCombinaciones(l);
        ColumnasCombinacion(l, 0, "1.3CM+1.5CV", false, 330, 4, -5, 3, -3.5, 2, 3);
        ColumnasCombinacion(l, 1, "1.1(CM+CVa)+SX+0.3SY", true, 300, 9, -8, 25, -22, 17, 5, 0.6, 6, -5, 23, -20);
        ColumnasCombinacion(l, 2, "0.9CM−SX−0.3SY", true, 120, -8, 7, -26, 23, -18, -5, 0.6, -7, 6, -24, 22);
        var r = ColumnasComparar(l, "alta");
        Igual("alta: carga axial alta (Pu > 0.3Ag·f'c)", Txt(l, "co_calt"), "SI");
        Check("alta: con todas las intermedias soportadas hx ≤ 20 cm", Num(l, "co_hx") <= 20, $"hx = {Num(l, "co_hx")}");
        Igual("alta: todas las barras con soporte lateral", ColumnasEstado(l, "co_rv_sop"), "CUMPLE");
        Check("alta: el motor revisa Ash con el término de la carga (tabla 8.4.5.4.c)", r.Revisiones.Any(x => x.Nota.Contains("8.4.5.4.c", StringComparison.Ordinal)),
            string.Join(" | ", r.Revisiones.Where(x => x.Concepto.StartsWith("Ash", StringComparison.Ordinal)).Select(x => x.Nota)));
    }

    [Seccion(13, "Columnas de concreto: ductilidad baja, restringida y esbelta (Fab a lo largo), basáltico y B1, contra el motor")]
    private static void ColumnasBajaEsbelta()
    {
        var l = Calculo(LibroColumnas);
        Escribir(l, "co_duc", "BAJA");
        Escribir(l, "co_grupo", "B1");
        Escribir(l, "co_agr", "BASALTICO");
        Escribir(l, "co_ter", "NO");
        Escribir(l, "co_b", 30.0);
        Escribir(l, "co_h", 35.0);
        Escribir(l, "co_alt", 4.2);
        Escribir(l, "co_nx", 0.0);
        Escribir(l, "co_ny", 1.0);
        Escribir(l, "co_vesq", "#8");
        Escribir(l, "co_vy", "#5");
        Escribir(l, "co_gx", 0.0);
        Escribir(l, "co_gy", 0.0);
        Escribir(l, "co_so", 15.0);
        Escribir(l, "co_s", 20.0);
        Escribir(l, "co_resx", "SI");
        Escribir(l, "co_kx", 1.0);
        Escribir(l, "co_resy", "SI");
        Escribir(l, "co_ky", 0.9);
        ColumnasSinCombinaciones(l);
        // Curvatura sencilla en x (no se desprecia), un momento chico en y (gobierna la mínima), y una curvatura doble.
        ColumnasCombinacion(l, 0, "1.3CM+1.5CV", false, 55, 2.0, 1.6, 0.3, 0.2, 0.8, 1.0, 0.8);
        ColumnasCombinacion(l, 1, "1.1(CM+CVa)+SX", true, 46, 4.5, -3.8, 1.1, -0.9, 2.0, 2.4, 0.5);
        ColumnasCombinacion(l, 2, "1.1(CM+CVa)+SY", true, 44, 1.2, 1.0, 5.0, 3.5, 2.6, 0.7, 0.5);
        var r = ColumnasComparar(l, "baja esbelta");
        Check("baja esbelta: al menos una combinación pide la revisión a lo largo", r.Esbeltez.Any(e => e.RevisarALoLargo));
        Check("baja esbelta: y alguna con la excentricidad mínima amplificada sola", r.Demandas.Any(d => d.Ubicacion.Contains("excentricidad mínima", StringComparison.Ordinal)));
        Igual("baja esbelta: fuera del tercio inferior no hay extremos confinados", Txt(l, "co_extr"), "NO");
    }

    [Seccion(14, "Columnas de concreto: una combinación que no cumple y no restringida sin Fas (estimado), contra el motor")]
    private static void ColumnasNoCumple()
    {
        var l = Calculo(LibroColumnas);
        Escribir(l, "co_fasx", 0.0);
        Escribir(l, "co_fasy", 0.0);
        ColumnasCombinacion(l, 9, "SOBRECARGA", true, 150, 32, -30, 18, -16, 14, 18, 0.6, 28, -26, 15, -13);
        var r = ColumnasComparar(l, "no cumple");
        Check("no cumple: el motor dice que la sobrecarga no cumple", r.Revisiones.Any(x => x.Concepto == "Flexocompresión: SOBRECARGA" && !x.Cumple));
        Igual("no cumple: la hoja lo dice en su renglón", ColumnasTxt(l, "co_rest_", 9), "NO CUMPLE");
        Igual("no cumple: y en el estado global", Txt(l, "co_estado"), "NO CUMPLE");
        Igual("no cumple: la revisión de flexocompresión", ColumnasEstado(l, "co_rv_flexo"), "NO CUMPLE");
        Check("no cumple: Fas estimado con la columna sola, como el motor (3.3.5.2.5.2.b)", ColumnasNum(l, "co_efasx", 9) > 1);

        // No restringida sin Fas y tan esbelta que con la columna sola Pu ≥ 0.75Pc (H = 12 m, k = 2): Fas infinito. La hoja
        // la marca inestable (D/C 99) y el motor también, con la misma Pc de la columna sola (antes el motor la daba por
        // estable, con los momentos infinitos y sin revisión de estabilidad en ese eje).
        // A mano, en x: Ig = 40·50³/12 = 416 666.7 cm⁴, (EI)ef = 0.4·Ec·Ig con βds = 0, Pc = π²(EI)ef/(2·1 200)²;
        // 1.3CM+1.5CV con 105 t ≥ 0.75Pc.
        var li = Calculo(LibroColumnas);
        Escribir(li, "co_alt", 12.0);
        Escribir(li, "co_kx", 2.0);
        Escribir(li, "co_ky", 2.0);
        Escribir(li, "co_fasx", 0.0);
        Escribir(li, "co_fasy", 0.0);
        var ri = ColumnasComparar(li, "inestable");
        var ig = 40.0 * 50 * 50 * 50 / 12;
        var pcx = Math.PI * Math.PI * 0.4 * new MaterialConcreto(250).Ec * ig / (2400.0 * 2400);
        CasiRel("inestable: Pc de la columna sola en x = π²·0.4EcIg/(kH)²", 1000 * Num(li, "co_pcsx"), pcx, 1e-9);
        Check("inestable: con Fas infinito el motor no la da por estable (y hay alguna)",
            ri.Esbeltez.Any(e => double.IsPositiveInfinity(e.Fas)) && ri.Esbeltez.Where(e => double.IsPositiveInfinity(e.Fas)).All(e => !e.Estable));
        Check("inestable: el motor agrega su revisión de estabilidad en x y no cumple",
            ri.Revisiones.Any(x => x.Concepto.StartsWith("Estabilidad de la columna (Mx)", StringComparison.Ordinal) && !x.Cumple));
        Igual("inestable: la hoja dice NO CUMPLE en la estabilidad", ColumnasEstado(li, "co_rv_estab"), "NO CUMPLE");
        Igual("inestable: y en el estado global", Txt(li, "co_estado"), "NO CUMPLE");
    }

    [Seccion(15, "Columnas de concreto: el nudo contra NudosDeColumnas")]
    private static void ColumnasNudo()
    {
        foreach (var duc in new[] { "MEDIA", "ALTA", "BAJA" })
        {
            var l = Calculo(LibroColumnas);
            Escribir(l, "co_duc", duc);

            if (duc == "BAJA")
            {
                Escribir(l, "co_nnar", "NO");
                Escribir(l, "co_nvcx", "NO");
                Escribir(l, "co_ncnfy", "NO");
            }

            var col = ColumnasDelLibro(l, out _);
            var sup = col.Armado.Seccion.Superficie();
            var sismicas = col.Combinaciones.Where(c => c.ConSismo).Select(c => c.Pu).ToList();
            var abajo = new ColumnaEnNudo { Superficie = sup, CargasAxiales = sismicas };
            var arriba = Txt(l, "co_nnar") == "SI" ? new ColumnaEnNudo { Superficie = sup, CargasAxiales = new[] { 1000 * Num(l, "co_nPamin"), 1000 * Num(l, "co_nPamax") } } : null;
            var d = Txt(l, "co_duc") switch { "ALTA" => Ductilidad.Alta, "MEDIA" => Ductilidad.Media, _ => Ductilidad.Baja };

            foreach (var (e, eje) in new[] { ("x", EjeDeFlexion.X), ("y", EjeDeFlexion.Y) })
            {
                var r = NudosDeColumnas.ColumnaFuerte(new NudoDeMarco
                {
                    Ductilidad = d, Eje = eje, ColumnaInferior = abajo, ColumnaSuperior = arriba,
                    VigasSentidoPositivo = 1e5 * Num(l, $"co_nMb{e}p"), VigasSentidoNegativo = 1e5 * Num(l, $"co_nMb{e}n")
                });

                if (r.Revisiones.Count == 0)
                {
                    Igual($"nudo {duc}, {e}: exento como el motor", Txt(l, "co_nexento"), "SI");
                    continue;
                }

                CasiRel($"nudo {duc}, {e}: ΣMnc", 1e5 * Num(l, "co_nSMc" + e), r.SumaColumnasPositivo, 1e-6);
                CasiRel($"nudo {duc}, {e}: ΣMnc en el otro sentido (sección simétrica)", 1e5 * Num(l, "co_nSMc" + e), r.SumaColumnasNegativo, 1e-6);
                Igual($"nudo {duc}, {e}: sentido positivo como el motor", ColumnasEstado(l, $"co_ncf{e}p"), r.Revisiones[0].Cumple ? "CUMPLE" : "NO CUMPLE");
                CasiRel($"nudo {duc}, {e}: D/C del sentido positivo", Num(l, $"co_ncf{e}p"), r.Revisiones[0].Indice, 1e-6);
                Igual($"nudo {duc}, {e}: sentido negativo como el motor", ColumnasEstado(l, $"co_ncf{e}n"), r.Revisiones[1].Cumple ? "CUMPLE" : "NO CUMPLE");
            }

            foreach (var e in new[] { "x", "y" })
            {
                var c = NudosDeColumnas.Cortante(new NudoACortante
                {
                    Ductilidad = d, Concreto = col.Armado.Seccion.Concreto, Acero = col.Armado.Seccion.Acero,
                    PeralteDelNudo = e == "x" ? Num(l, "co_b") : Num(l, "co_h"), AnchoDeColumna = e == "x" ? Num(l, "co_h") : Num(l, "co_b"),
                    AnchoDeViga = Num(l, "co_nbv" + e), AsSuperiorIzquierda = Num(l, "co_nasi" + e), AsInferiorIzquierda = Num(l, "co_naii" + e),
                    AsSuperiorDerecha = Num(l, "co_nasd" + e), AsInferiorDerecha = Num(l, "co_naid" + e), CortanteDeColumna = 1000 * Num(l, "co_nvcol" + e),
                    ColumnaContinua = Txt(l, "co_nnar") == "SI", VigaContinua = Txt(l, "co_nvc" + e) == "SI", ConfinadoPorVigasTransversales = Txt(l, "co_ncnf" + e) == "SI",
                    PeralteDeViga = Num(l, "co_nhv" + e), DiametroDeBarraDeViga = ColumnasVarilla(l, "co_nvb" + e).DiametroCm,
                    CompresionAltaOMuros = Txt(l, "co_ncam" + e) == "SI", Excentricidad = Num(l, "co_nexc" + e)
                });
                CasiRel($"nudo {duc}, cortante en {e}: Vuj", 1000 * Num(l, "co_nvuj" + e), c.Vuj, 1e-9);
                CasiRel($"nudo {duc}, cortante en {e}: Aj", Num(l, "co_naj" + e), c.AreaEfectiva, 1e-12);
                CasiRel($"nudo {duc}, cortante en {e}: coeficiente", Num(l, "co_ncj" + e), c.Coeficiente, 1e-12);
                CasiRel($"nudo {duc}, cortante en {e}: VRj", 1000 * Num(l, "co_nvrj" + e), c.VRj, 1e-9);

                foreach (var rev in c.Revisiones)
                {
                    var nombre = rev.Concepto.Contains("fuerza cortante") ? "co_ndcj" + e : rev.Concepto.Contains("peralte del nudo") ? "co_nrpn" + e : "co_nrex" + e;
                    Igual($"nudo {duc}, {e}: «{rev.Concepto}» como el motor", ColumnasEstado(l, nombre), rev.Cumple ? "CUMPLE" : "NO CUMPLE");
                    CasiRel($"nudo {duc}, {e}: D/C de «{rev.Concepto}»", Num(l, nombre), rev.Indice, 1e-9);
                }
            }
        }
    }

    [Seccion(16, "Columnas de concreto: casos raros sin errores (sin combinaciones, Pu = 0, tensión, sin intermedias, H = 0)")]
    private static void ColumnasCasosRaros()
    {
        static void SinErrores(LibroCalculo l, string caso)
        {
            foreach (var hoja in new[] { "COLUMNA", "COMBINACIONES", "DIAGRAMA", "NUDO" })
            {
                var errores = l.ValoresDeFormulas(hoja).Where(kv => kv.Value is ErrorExcel e && e.Texto != "#N/A")
                    .Select(kv => $"{LibroConFormato.NombreColumna(kv.Key.Columna)}{kv.Key.Fila} {((ErrorExcel)kv.Value!).Texto}").ToList();
                Check($"{caso} · {hoja}: ninguna fórmula da error", errores.Count == 0, string.Join(", ", errores.Take(8)));
            }
        }

        var l = Calculo(LibroColumnas);
        ColumnasSinCombinaciones(l);
        SinErrores(l, "sin combinaciones");
        Igual("sin combinaciones: la flexocompresión dice N/A", ColumnasEstado(l, "co_rv_flexo"), "N/A");
        var col = ColumnasDelLibro(l, out var t);
        var r = RevisionDeColumnas.Revisar(col, t);
        Igual("sin combinaciones: el estado global como el motor", Txt(l, "co_estado") == "CUMPLE", r.Cumple);
        ColumnasComparar(l, "sin combinaciones");

        // Pu = 0 con un momento (la flexión pura, uniaxial: la suma de la hoja es la relación radial) y una tensión.
        l = Calculo(LibroColumnas);
        ColumnasCombinacion(l, 10, "FLEXIÓN PURA", true, 0, 12, -10, 0, 0, 5, 6);
        ColumnasCombinacion(l, 11, "TENSIÓN", true, -20, 3, -2, 0, 0, 3, 2);
        SinErrores(l, "Pu = 0 y tensión");
        r = ColumnasComparar(l, "Pu = 0 y tensión");
        var flexion = r.Demandas.Where(d => d.Combinacion == "FLEXIÓN PURA").Max(d => d.Relacion);
        CasiRel("Pu = 0 uniaxial: la D/C es Mu/MR(0), la del motor", ColumnasNum(l, "co_rdc_", 10), flexion, 1e-6);
        var tension = r.Demandas.Where(d => d.Combinacion == "TENSIÓN").Max(d => d.Relacion);
        CasiRel("tensión uniaxial: la D/C radial del lado de la tensión es la del motor", ColumnasNum(l, "co_rdc_", 11), tension, 1e-6);
        ColumnasCombinacion(l, 11, "TENSIÓN", true, -20, 3, -2, 2.5, -2, 3, 2);
        r = RevisionDeColumnas.Revisar(ColumnasDelLibro(l, out t), t);
        tension = r.Demandas.Where(d => d.Combinacion == "TENSIÓN").Max(d => d.Relacion);
        Check("tensión biaxial: la cota de la hoja queda del lado de la seguridad", ColumnasNum(l, "co_rdc_", 11) >= tension - 1e-9,
            $"hoja {ColumnasNum(l, "co_rdc_", 11):0.0000}, motor {tension:0.0000}");
        Check("tensión biaxial: y no lejos de la del motor (≤ 1.5 veces)", ColumnasNum(l, "co_rdc_", 11) <= 1.5 * tension,
            $"hoja {ColumnasNum(l, "co_rdc_", 11):0.0000}, motor {tension:0.0000}");

        // Sin intermedias (4 barras) y H = 0.
        l = Calculo(LibroColumnas);
        Escribir(l, "co_nx", 0.0);
        Escribir(l, "co_ny", 0.0);
        Escribir(l, "co_gx", 0.0);
        Escribir(l, "co_gy", 0.0);
        SinErrores(l, "sin intermedias");
        ColumnasComparar(l, "sin intermedias");
        Escribir(l, "co_alt", 0.0);
        SinErrores(l, "H = 0");
    }

    [Seccion(17, "Columnas de concreto: las demás opciones (Grado 56, f'c Clase 1B, planta baja, P-Δ, Ve por vigas, nudo confinado, estribo #2.5, sin sismo)")]
    private static void ColumnasOpciones()
    {
        // Media, Grado 56 con f'c = 450 (Clase 1B: Ec = 8 500√f'c + 110 000, β1 = 1.05 − 450/1 400 = 0.7286), planta baja (lo = H/2),
        // bajo un muro discontinuo (so en toda la altura), momentos de segundo orden (Fas = 1), Cm = 1 y Ve limitado por las vigas.
        var l = Calculo(LibroColumnas);
        Escribir(l, "co_fy", 5600.0);
        Escribir(l, "co_fyt", 5600.0);
        Escribir(l, "co_fc", 450.0);
        Escribir(l, "co_pb", "SI");
        Escribir(l, "co_disc", "SI");
        Escribir(l, "co_so2", "SI");
        Escribir(l, "co_cea", "SI");
        Escribir(l, "co_vvx", 20.0);
        Escribir(l, "co_lo", 140.0);
        ColumnasCombinacion(l, 9, "SISMO CON CARGA ALTA", true, 300, 4, -3.5, 6, -5, 6, 5);
        var r = ColumnasComparar(l, "Grado 56 y Clase 1B");
        CasiRel("Grado 56: εty = fy/Es = 0.0028", Num(l, "co_ety"), 0.0028, 1e-12);
        CasiRel("Clase 1B: Ec = 8 500√450 + 110 000 = 290 312 kg/cm²", Num(l, "co_Ec"), (8500 * Math.Sqrt(450)) + 110_000, 1e-12);
        Casi("planta baja: lo = H/2 = 135 cm", Num(l, "co_loreq"), 135, 1e-12);
        Igual("carga axial alta con Pu = 300 t > 0.3·2 000·450 = 270 t", Txt(l, "co_calt"), "SI");
        Check("el Ve en x lo limitan las vigas (20 t)", Math.Abs(r.CortanteX!.Ve - 20_000) < 1e-6 && Math.Abs(Num(l, "co_Vex") - 20) < 1e-9);

        // Alta, sin combinaciones con sismo (no hay cortante por capacidad), nudo confinado por cuatro vigas (s ≤ 15 cm y la mitad de
        // Ash en el nudo), estribo #2.5 (menos que el #3) con grapas #3 (más gruesas que el estribo): las dos revisiones no cumplen.
        l = Calculo(LibroColumnas);
        Escribir(l, "co_duc", "ALTA");
        Escribir(l, "co_b", 45.0);
        Escribir(l, "co_h", 45.0);
        Escribir(l, "co_nuc", "SI");
        Escribir(l, "co_snu", 12.0);
        Escribir(l, "co_ve", "#2.5");
        Escribir(l, "co_vg", "#3");
        Escribir(l, "co_lo", 60.0);
        ColumnasSinCombinaciones(l);
        ColumnasCombinacion(l, 0, "1.3CM+1.5CV", false, 160, 3, -4, 2, -2.5, 2, 2.5);
        ColumnasCombinacion(l, 1, "1.3CM+1.5CV (alterna)", false, 140, 6, -7, 1, -1.5, 3.5, 1);
        r = ColumnasComparar(l, "alta sin sismo");
        Igual("sin sismo no hay diseño por capacidad", Txt(l, "co_capl"), "NO");
        Igual("el estribo #2.5 no cumple (14.7.3.3)", ColumnasEstado(l, "co_rv_est"), "NO CUMPLE");
        Igual("la grapa más gruesa que el estribo no cumple (6.4.4.4.2.6.c)", ColumnasEstado(l, "co_rv_grapa"), "NO CUMPLE");
        Casi("nudo confinado en alta: s ≤ 15 cm (8.5.3.2.a)", Num(l, "co_snmax"), Math.Min(15, Num(l, "co_scer")), 1e-12);
        Check("y el motor dice lo mismo", !r.Cumple && r.Revisiones.Any(x => x.Concepto.StartsWith("Número de la varilla del estribo", StringComparison.Ordinal) && !x.Cumple));
    }

    [Seccion(18, "Columnas de concreto: demandas sin uno de sus momentos (el rayo con e = 0) y una columna inestable a lo largo")]
    private static void ColumnasSinUnMomento()
    {
        static void SinErrores(LibroCalculo l, string caso)
        {
            foreach (var hoja in new[] { "COLUMNA", "COMBINACIONES", "DIAGRAMA", "_COMB" })
            {
                var errores = l.ValoresDeFormulas(hoja).Where(kv => kv.Value is ErrorExcel e && e.Texto != "#N/A")
                    .Select(kv => $"{LibroConFormato.NombreColumna(kv.Key.Columna)}{kv.Key.Fila} {((ErrorExcel)kv.Value!).Texto}").ToList();
                Check($"{caso} · {hoja}: ninguna fórmula da error", errores.Count == 0, string.Join(", ", errores.Take(8)));
            }
        }

        // La D/C de cada combinación contra la de su demanda que gobierna en el motor (los diagramas de la hoja son vértices de la
        // poligonal del motor: 0.5 %). En esta sección la flexión pura de diseño de la hoja difiere del motor en 0.01 % (un vértice que
        // la hoja no tiene, columnas.md, 5): no se usa ColumnasComparar, que la pide exacta.
        static ResultadoDeColumna DcContraElMotor(LibroCalculo l, string caso)
        {
            var col = ColumnasDelLibro(l, out var t);
            var r = RevisionDeColumnas.Revisar(col, t);

            for (var i = 0; i < 24; i++)
            {
                var nombre = ColumnasTxt(l, "co_kn", i);

                if (nombre.Length > 0)
                {
                    var motor = r.Demandas.Where(d => d.Combinacion == nombre).Max(d => d.Relacion);
                    var hoja = ColumnasNum(l, "co_rdc_", i);
                    Check($"{caso}, {nombre}: D/C {hoja:0.0000} como el motor ({motor:0.0000})",
                        motor >= 50 ? hoja >= 50 : Math.Abs(hoja - motor) <= 5e-3 * Math.Max(1e-3, motor));
                }
            }

            Igual($"{caso}: estado global como el motor", Txt(l, "co_estado") == "CUMPLE", r.Cumple);
            return r;
        }

        // Los primeros puntos de la curva de diseño (la compresión pura y el tope) tienen MR = 0 con un residuo de redondeo de ±1E-15.
        // En esta sección de 30 × 30 el residuo de P–My es positivo: una demanda con Muy = 0 (e = 0) no contaba ningún tramo y daba
        // #¡VALOR! (lo encontró CALCULAR TODAS LAS COLUMNAS de la hoja ETABS). Las demandas de la excentricidad mínima en un eje
        // («a lo largo, excentricidad mínima en x») llevan siempre el otro momento en cero.
        var l = Calculo(LibroColumnas);
        Escribir(l, "co_b", 30.0);
        Escribir(l, "co_h", 30.0);
        ColumnasSinCombinaciones(l);
        ColumnasCombinacion(l, 0, "SOLO MUX", false, 90, 3, -2, 0, 0, 0, 1.5);
        ColumnasCombinacion(l, 1, "SOLO MUY", false, 80, 0, 0, 2.5, -2, 1.5, 0);
        ColumnasCombinacion(l, 2, "SIN MOMENTOS", false, 100, 0, 0, 0, 0, 0, 0);
        var e0 = ColumnasNum(l, "co_dey", 0);
        Check($"sin un momento: el caso de verdad (la e del primer punto de P–My es un residuo positivo, {e0:E2} cm)", e0 > 0 && e0 < 1e-9);
        Igual("sin un momento: con Muy = 0 el rayo toca el primer tramo de P–My (k = 1)", ColumnasNum(l, "co_c1kx", 0), 1.0);
        SinErrores(l, "sin un momento");
        DcContraElMotor(l, "sin un momento");

        // Doble altura (H = 6 m) y no restringida con Fas: a lo largo, Pu ≥ 0.75Pc en las dos direcciones (inestable, D/C = 99) y las
        // demandas de la excentricidad mínima de cada eje (con el otro momento en cero).
        Escribir(l, "co_alt", 6.0);
        ColumnasSinCombinaciones(l);
        ColumnasCombinacion(l, 0, "SISMO", true, 98.6, 1.97, -1.6, 2.1, -1.8, 1.2, 1.1, lxi: 1.97, lxs: -1.6, lyi: 2.1, lys: -1.8);
        ColumnasCombinacion(l, 1, "GRAVEDAD", false, 60, 0.4, -0.3, 0.5, -0.4, 0.2, 0.2);
        SinErrores(l, "inestable a lo largo");
        var r = DcContraElMotor(l, "inestable a lo largo");
        Igual("inestable a lo largo: la hoja reprueba la estabilidad", ColumnasEstado(l, "co_rv_estab"), "NO CUMPLE");
        Check("y el motor también", r.Revisiones.Any(x => x.Concepto.StartsWith("Estabilidad de la columna", StringComparison.Ordinal) && !x.Cumple));
    }
}
