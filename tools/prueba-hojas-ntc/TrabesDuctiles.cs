using System.Globalization;
using CadLink.Diseno;
using CadLink.Diseno.Concreto;
using CadLink.Diseno.Concreto.Vigas;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;

namespace CadLink.Pruebas.HojasNtc;

// ============================================================================
//  TRABES DUCTILES - NTC 2023 (tools/hojas_ntc/trabes_ductiles.py) CONTRA EL MOTOR
//
//  Con los datos que tenga la hoja se arma la misma trabe en el motor de CadLink (CadLink.Diseno:
//  TramosDeVigas, que revisa la geometría, las tres secciones críticas, la de solo corridas y los
//  requisitos de marco dúctil, y CortanteDeVigas con los estribos de la hoja) y se compara todo:
//    - los momentos resistentes de las cuatro secciones, los cuatro probables, Ve, el cortante del
//      sismo, Vc (y si se anula), la fuerza cortante de diseño de cada zona, los estribos de cada
//      zona confinada y el formato «So-S-So»;
//    - CADA revisión del motor con el renglón de la hoja que la hace: su D/C (el Indice del motor:
//      demanda/capacidad o lo que pide/lo que hay) y si cumple; los renglones que resumen varias
//      (el acero mínimo de todas las secciones, por ejemplo) con la mayor y con que cumplan todas;
//    - y al revés: los renglones de la hoja que el motor no revisa con esos datos dicen N/A.
//
//  La hoja trabaja en t, t·m y cm (el claro en m); el motor en kg y cm: t → kg ×1 000 y
//  t·m → kg·cm ×100 000; wu en t/m → kg/cm ×10.
//
//  Los juegos de datos: el ejemplo (alta, Q = 4), uno de media con bastones en cama y Vg por
//  cortantes, uno que no cumple por el cortante por capacidad, uno que no cumple MR⁺ ≥ MR⁻/2 en el
//  paño (media y alta), uno de Grado 56 con torsión de equilibrio, trabe perimetral y carga axial,
//  y los casos raros (sin momentos ni carga gravitacional, tensión axial, sin bastones, sin
//  corridas, concreto ligero, claro corto con las zonas confinadas cubriendo el claro, bw > 40 cm en
//  media, varillas #10 y #12 en dos capas con piel, h menor que el peralte mínimo).
// ============================================================================

internal static partial class Programa
{
    private const string LibroTd = "TRABES DUCTILES - NTC 2023.xlsx";

    private const string HojaTd = "TRABE DÚCTIL";

    /// <summary>La tolerancia relativa contra el motor: los dos resuelven el mismo equilibrio por bisección.</summary>
    private const double TdTol = 1e-7;

    [Seccion(50, "Trabes dúctiles: el libro nuevo (hojas, colores de los temas)")]
    private static void TdLibro()
    {
        RevisarLibroNuevo(LibroTd);

        var formato = LibroConFormato.Abrir(RutaDeLibro(LibroTd));
        Igual("trabes dúctiles: las hojas visibles", string.Join(", ", formato.Hojas.Where(h => !h.Oculta).Select(h => h.Nombre)),
            "TRABE DÚCTIL, TABLAS");
        Check("trabes dúctiles: la bisección y los colores van en hojas ocultas que empiezan con «_»",
            formato.Hojas.Where(h => h.Oculta).All(h => h.Nombre.StartsWith('_')) && formato.Hojas.Count(h => h.Oculta) == 2);

        // Los colores de la gráfica son los del tema claro de STRUCTURAL DESIGN, y cada uno tiene su
        // par del tema oscuro en CadLink_Colores (desktop_app/src/index.css: :root y .dark).
        var l = Calculo(LibroTd);
        var tema = formato.Nombres["CadLink_Colores"];
        var pares = Enumerable.Range(tema.Rango.Fila1, tema.Rango.Filas)
            .ToDictionary(f => Convert.ToString(l.Valor(tema.Hoja, f, tema.Rango.Columna1), CultureInfo.InvariantCulture)!,
                f => Convert.ToString(l.Valor(tema.Hoja, f, tema.Rango.Columna1 + 1), CultureInfo.InvariantCulture)!);
        Igual("trabes dúctiles: CadLink_Colores tiene dos columnas (claro y oscuro)", tema.Rango.Columnas, 2);
        var esperados = new Dictionary<string, string>
        {
            ["8E3A8E"] = "C56AC5", // --sb-vcap1, Ve sismo →
            ["2B8FA3"] = "48B5CA", // --sb-vcap2, Ve sismo ←
            ["4D63C4"] = "7D93EC", // --sb-mpos-stroke, Vu
            ["334155"] = "CBD5E1", // --sb-phi, VR
        };
        var grafica = formato.Hoja(HojaTd)!.Graficas.Single();
        Igual("trabes dúctiles: la gráfica del cortante tiene cuatro series", grafica.Series.Count, 4);

        foreach (var s in grafica.Series)
        {
            Check($"trabes dúctiles: la serie «{s.Nombre}» lleva el color claro de STRUCTURAL DESIGN ({s.Color}) y su par oscuro",
                esperados.TryGetValue(s.Color.ToUpperInvariant(), out var oscuro) && pares.TryGetValue(s.Color.ToUpperInvariant(), out var dado)
                && dado == oscuro, string.Join(", ", pares.Select(p => p.Key + "→" + p.Value)));
        }
    }

    [Seccion(51, "Trabes dúctiles: el ejemplo (alta, Q = 4) contra el motor y a mano")]
    private static void TdEjemplo()
    {
        var l = Calculo(LibroTd);
        var m = TdComparar(l, "ejemplo");

        // A mano (prueba-diseno, sección 20: la misma sección de 30×60 con 4#6 arriba y 3#6 abajo):
        //   d = 60 − (4 + 0.9525 + 1.905/2) = 54.095 cm; As,mín = 14/4 200·30·54.095 = 5.4095 cm² (6.3.5.1.2);
        //   MR⁻ = 21.765 t·m, Mpr⁻ = 29.900 t·m y Mpr⁺ = 22.743 t·m (1.25fy, FR = 1; 8.2.4);
        //   Vg = wu·Ln/2 = 3.0·5.5/2 = 8.25 t; Ve = Vg + (Mpr⁻ + Mpr⁺)/Ln = 8.25 + 52.644/5.5 = 17.822 t (8.3.5.1);
        //   el sismo, 9.571 t ≥ Ve/2 = 8.911 y Pu = 0 < Ag·f'c/20: Vc = 0 en la zona confinada (8.3.5.2);
        //   VR = 0.75·Av·fyt·d/s = 0.75·3·0.71256·4 200·54.095/10 = 36.426 t (5.5.1.1);
        //   smáx = el menor de d/4 = 13.52, 15 cm y 6db = 6·1.905 = 11.43 cm (8.3.4.3).
        Casi("ejemplo, a mano: d = 54.095 cm", Num(l, "td_d_izq_sup"), 54.095, 1e-9);
        Casi("ejemplo, a mano: As,mín = 14/fy·b·d = 5.4095 cm²", Num(l, "td_asmin_izq_sup"), 14.0 / 4200 * 30 * 54.095, 1e-9);
        CasiRel("ejemplo, a mano: MR⁻ del paño = 21.765 t·m", Num(l, "td_mrin"), 21.764962, 1e-6);
        CasiRel("ejemplo, a mano: Mpr⁻ = 29.900 t·m", Num(l, "td_mprin"), 29.900324, 1e-6);
        CasiRel("ejemplo, a mano: Mpr⁺ = 22.743 t·m", Num(l, "td_mprip"), 22.743420, 1e-6);
        CasiRel("ejemplo, a mano: Ve = 8.25 + (29.900 + 22.743)/5.5 = 17.822 t", Num(l, "td_vei"), 8.25 + ((29.900324 + 22.743420) / 5.5), 1e-6);
        Igual("ejemplo, a mano: Vc = 0 en las dos zonas confinadas", (Txt(l, "td_vc0i"), Txt(l, "td_vc0d")), ("SI", "SI"));
        CasiRel("ejemplo, a mano: VR de la zona confinada = 36.426 t", Num(l, "td_vrz_i"), 0.75 * 3 * (Math.PI * 0.9525 * 0.9525 / 4) * 4200 * 54.095 / 10 / 1000, 1e-9);
        Casi("ejemplo, a mano: smáx de la zona confinada = 6db = 11.43 cm", Num(l, "td_smax_i"), 11.43, 1e-9);
        Igual("ejemplo: estado global", EstadoGlobalTd(l), "CUMPLE");
        Check("ejemplo: el motor dice que cumple todo", m.Tramo.Cumple && m.Cortante.Cumple,
            string.Join("; ", m.Tramo.Fallas.Concat(m.Cortante.Fallas)));
        Igual("ejemplo: el texto de los estribos", Txt(l, "td_tx_estribos"),
            "E#3 de 3 ramas @ 10 cm en 120 cm desde cada paño (13 pzas, el 1º a 5 cm) y @ 25 cm al centro · CadLink «10-25-10»");
        Igual("ejemplo: lo que gobierna", Txt(l, "td_tx_gob"), "D/C = 0.92 · Mu⁻ ≤ MR⁻, paño izquierdo");
    }

    [Seccion(52, "Trabes dúctiles: ductilidad media, bastones en cama y Vg por cortantes")]
    private static void TdMedia()
    {
        var l = Calculo(LibroTd);
        TdEscribir(l, ("td_duc", "MEDIA"), ("td_b", 25), ("td_h", 50), ("td_ln", 4.5), ("td_apizq", "CONTINUO"), ("td_apder", "EXTREMO"),
            ("td_c1", 40), ("td_c2", 40), ("td_ncs", 2), ("td_vcs", 5), ("td_nci", 2), ("td_vci", 5), ("td_nbsi", 2), ("td_vbsi", 5),
            ("td_nbsd", 1), ("td_vbsd", 6), ("td_nbic", 1), ("td_vbic", 5), ("td_capa", "SEGUNDA CAPA"), ("td_vest", 3), ("td_ramas", 2),
            ("td_so", 10), ("td_sc", 20), ("td_lc", 100), ("td_mni", 9), ("td_mpi", 4), ("td_mpc", 6), ("td_mnc", 0), ("td_mnd", 7.5),
            ("td_mpd", 3), ("td_vui", 11), ("td_vuc", 4), ("td_vud", 10), ("td_modovg", "CORTANTES"), ("td_vgid", 6.0), ("td_vgdd", 5.5),
            ("td_pu", 2), ("td_tue", 0), ("td_tuc", 0));
        var m = TdComparar(l, "media");

        // La cama de bastones (14.2.2 y la de CadLink): la segunda capa a máx(db1; db2; 2.5 cm) libres de
        // la primera: 4 + 0.9525 + 1.5875 + 2.5 + 1.5875/2 = 9.834 cm de la cara.
        Casi("media: el bastón en cama a 9.834 cm de la cara", Num(l, "td_y_izq_sup_b"), 4 + 0.9525 + 1.5875 + 2.5 + (1.5875 / 2), 1e-9);
        Check("media: el motor pone esos bastones en la capa 2", m.Izq.Superior.BarrasEnCapa2 == 2 && m.Izq.Superior.BarrasEnCapa1 == 2);
        // En media el máximo es el 75 % del balanceado con el acero de compresión (7.3.4.2.1).
        CasiRel("media: As máx = 0.75·As,b del paño izquierdo", Num(l, "td_asmax_izq_sup"),
            m.Tramo.Secciones[0].AsMaximoSuperior, TdTol);
        // Vg dado por cortantes: Ve izquierdo con 6.0 t y derecho con 5.5 t.
        CasiRel("media: Ve izquierdo con Vg = 6 t dado", Num(l, "td_vei"), m.Cortante.VeIzquierdo / 1000, TdTol);
        Igual("media: la zona confinada es de 2h = 100 cm", m.Cortante.LongitudConfinada, 100.0);

        // El apoyo derecho es extremo, en una columna de 40 cm: caben 40 − 4 − 5 = 31 cm y el doblez
        // del bastón #6 pide 1.25·37.95 = 47.44 cm en media (7.3.4.1.3). TramosDeVigas y CortanteDeVigas no
        // lo revisan (lo hace el detallador): la hoja dice NO CUMPLE y el estado global también.
        TdAnclaje(l, m, "media");
        Igual("media: el anclaje del apoyo derecho no cabe", TdEstado(l, "td_rv_anc_d"), "NO CUMPLE");
        Igual("media: por eso el estado global es NO CUMPLE (el motor no tiene otra falla)", (EstadoGlobalTd(l), m.Tramo.Cumple && m.Cortante.Cumple),
            ("NO CUMPLE", true));
    }

    [Seccion(53, "Trabes dúctiles: no cumple por el cortante por capacidad")]
    private static void TdCortanteNoCumple()
    {
        var l = Calculo(LibroTd);
        // 3#8 arriba y abajo en 4 m de claro: (Mpr⁻ + Mpr⁺)/Ln ≈ 20 t más Vg = 6 t; con dos ramas del #3
        // a 10 cm y Vc = 0, VR ≈ 24 t.
        TdEscribir(l, ("td_ln", 4.0), ("td_ncs", 3), ("td_vcs", 8), ("td_nci", 3), ("td_vci", 8), ("td_nbsi", 0), ("td_nbsd", 0),
            ("td_ramas", 2), ("td_so", 10), ("td_sc", 25), ("td_mni", 25), ("td_mpi", 12), ("td_mpc", 8), ("td_mnd", 25), ("td_mpd", 12),
            ("td_vui", 15), ("td_vuc", 5), ("td_vud", 15));
        var m = TdComparar(l, "cortante");
        var vr = m.Cortante.Revisiones.Single(r => r.Concepto == "Extremo izquierdo: fuerza cortante");
        Check("cortante: el motor dice que no resiste Ve en la zona confinada", !vr.Cumple, vr.ToString());
        Igual("cortante: la hoja dice NO CUMPLE en la zona confinada izquierda", TdEstado(l, "td_rv_vr_i"), "NO CUMPLE");
        Igual("cortante: estado global NO CUMPLE", EstadoGlobalTd(l), "NO CUMPLE");
        Check("cortante: la flexión sí cumple (la falla es solo de cortante)", TdEstado(l, "td_rv_mu_izq_sup") == "CUMPLE"
                                                                              && TdEstado(l, "td_rv_mit_izq") == "CUMPLE");
        Check("cortante: el RESULTADO dice cuál no cumple", Txt(l, "td_tx_gob").Contains("no cumple: zona confinada izquierda, V ≤ VR", StringComparison.Ordinal),
            Txt(l, "td_tx_gob"));
    }

    [Seccion(54, "Trabes dúctiles: no cumple MR⁺ ≥ MR⁻/2 en el paño (7.3.4.1.2, 8.3.3.2)")]
    private static void TdMitadNoCumple()
    {
        // El caso de prueba-diseno, sección 22: 3#8 arriba y 2#6 abajo en el paño. Con las
        // resistencias, MR⁺ = 11.38 t·m < MR⁻/2 = 14.18 t·m (contra la demanda, Mu⁻/2 = 10, pasaría).
        foreach (var duc in new[] { "MEDIA", "ALTA" })
        {
            var l = Calculo(LibroTd);
            TdEscribir(l, ("td_duc", duc), ("td_ncs", 2), ("td_vcs", 8), ("td_nbsi", 1), ("td_vbsi", 8), ("td_nbsd", 1), ("td_vbsd", 8),
                ("td_nci", 2), ("td_vci", 6), ("td_mni", 20), ("td_mpi", 5), ("td_mpc", 8), ("td_mnd", 20), ("td_mpd", 5), ("td_wu", 2.5),
                ("td_vui", 14), ("td_vuc", 5), ("td_vud", 14));
            var caso = "mitad " + duc.ToLowerInvariant();
            var m = TdComparar(l, caso);
            var mitad = m.Tramo.Revisiones.Single(r => r.Concepto == "Paño izquierdo: MR positivo contra la mitad del MR negativo");
            Check($"{caso}: el motor dice que no cumple", !mitad.Cumple, mitad.ToString());
            CasiRel($"{caso}: MR⁺ del paño = 11.376 t·m (prueba-diseno, sección 22)", Num(l, "td_mrip"), 11.37588, 1e-5);
            CasiRel($"{caso}: MR⁻ del paño = 28.364 t·m", Num(l, "td_mrin"), 28.36411, 1e-5);
            Igual($"{caso}: la hoja dice NO CUMPLE", TdEstado(l, "td_rv_mit_izq"), "NO CUMPLE");
            Igual($"{caso}: estado global NO CUMPLE", EstadoGlobalTd(l), "NO CUMPLE");
        }
    }

    [Seccion(55, "Trabes dúctiles: Grado 56, torsión de equilibrio, trabe perimetral, carga axial y apoyos extremos")]
    private static void TdTorsion()
    {
        var l = Calculo(LibroTd);
        TdEscribir(l, ("td_fy", 5600), ("td_apizq", "EXTREMO"), ("td_apder", "EXTREMO"), ("td_perim", "SI"), ("td_tue", 2.0),
            ("td_tuc", 1.5), ("td_tipot", "EQUILIBRIO"), ("td_pu", 3), ("td_sc", 15), ("td_so", 7.5), ("td_modovg", "CORTANTES"),
            ("td_vgid", 9.0), ("td_vgdd", 7.5), ("td_exc", 3), ("td_ls", 4.0));
        var m = TdComparar(l, "torsión");
        Check("torsión: el motor no la desprecia", m.Cortante.TorsionExtremos is { Despreciable: false } && m.Cortante.TorsionCentro is { Despreciable: false });
        CasiRel("torsión: At/s de los extremos como el motor", Num(l, "td_ats_e"), m.Cortante.TorsionExtremos!.AtSobreS, TdTol);
        CasiRel("torsión: Al de los extremos como el motor", Num(l, "td_al_e"), m.Cortante.TorsionExtremos.AlRequerido, TdTol);
        CasiRel("torsión: Tcr como el motor (con la carga axial)", Num(l, "td_tcr") * 1e5, m.Cortante.TorsionExtremos.Tcr, TdTol);
        // Grado 56: cuantía máxima 0.020 (8.3.3.1), 5db en la zona confinada (8.3.4.3) y 26db en el nudo (8.5.2.5).
        Casi("torsión: ρ máx con Grado 56 = 0.020", Num(l, "td_rhomax"), 0.020, 1e-12);
        CasiRel("torsión: el doblez en alta con Grado 56, fy·db/(17√f'c)", Num(l, "td_ldh_i"),
            ReglasDeVigas.LongitudConGancho(m.Viga, CatalogoVarillas.Numero(6)), TdTol);
        TdAnclaje(l, m, "torsión");
    }

    [Seccion(56, "Trabes dúctiles: casos raros sin errores (sin momentos, tensión, sin bastones, sin corridas, ligero, claro corto)")]
    private static void TdCasosRaros()
    {
        var casos = new (string Nombre, (string, object)[] Datos)[]
        {
            ("sin momentos ni carga gravitacional", new (string, object)[] { ("td_mni", 0), ("td_mpi", 0), ("td_mpc", 0), ("td_mnc", 0),
                ("td_mnd", 0), ("td_mpd", 0), ("td_vui", 0), ("td_vuc", 0), ("td_vud", 0), ("td_wu", 0), ("td_tue", 0), ("td_tuc", 0) }),
            ("tensión axial", new (string, object)[] { ("td_pu", -5) }),
            ("sin bastones", new (string, object)[] { ("td_nbsi", 0), ("td_nbsd", 0), ("td_mni", 9), ("td_mnd", 9), ("td_ramas", 2) }),
            ("sin corridas superiores", new (string, object)[] { ("td_ncs", 0), ("td_nbsi", 0), ("td_nbsd", 0) }),
            ("concreto ligero y momento negativo al centro", new (string, object)[] { ("td_tipoc", "LIGERO"), ("td_mnc", 3) }),
            ("claro corto: las zonas confinadas cubren el claro", new (string, object)[] { ("td_ln", 2.2) }),
            ("media con bw > 40 cm: cuatro ramas", new (string, object)[] { ("td_duc", "MEDIA"), ("td_b", 45), ("td_c2", 50), ("td_ramas", 3) }),
            ("varillas del #10 y #12 en dos capas", new (string, object)[] { ("td_ncs", 2), ("td_vcs", 10), ("td_nbsi", 2), ("td_vbsi", 12),
                ("td_capa", "SEGUNDA CAPA"), ("td_nbii", 2), ("td_vbii", 8), ("td_h", 100), ("td_npiel", 2) }),
            ("h menor que el peralte mínimo de la tabla 6.3.3.1.1", new (string, object)[] { ("td_h", 30), ("td_ln", 7.5), ("td_lc", 60),
                ("td_mni", 6), ("td_mnd", 6), ("td_mpc", 5) }),
        };

        foreach (var (nombre, datos) in casos)
        {
            var l = Calculo(LibroTd);
            TdEscribir(l, datos);
            TdSinErrores(l, nombre);
            TdComparar(l, nombre);
        }
    }

    [Seccion(57, "Trabes dúctiles: anclaje y longitudes de desarrollo (7.3.4.1.3, 8.5.2.5, 8.5.6.1, 14.4)")]
    private static void TdAnclajes()
    {
        foreach (var duc in new[] { "ALTA", "MEDIA" })
        {
            var l = Calculo(LibroTd);
            TdEscribir(l, ("td_duc", duc), ("td_apizq", "EXTREMO"), ("td_apder", "CONTINUO"));
            var m = TdModeloDelMotor(l);
            TdAnclaje(l, m, duc.ToLowerInvariant());
        }

        // A mano, el #6 con f'c = 250: alta fy·db/(17√f'c) = 4 200·1.905/(17·15.811) = 29.77 cm (8.5.6.1);
        // media 1.25·0.075·4 200/15.811·1.905 = 47.44 cm (14.4.3.1 y 7.3.4.1.3); en una columna de 50 cm con
        // 4 cm al núcleo caben 50 − 4 − 5 = 41 cm: en media no cabe.
        var media = Calculo(LibroTd);
        TdEscribir(media, ("td_duc", "MEDIA"));
        CasiRel("a mano: Ldh del #6 en media = 47.44 cm", Num(media, "td_ldh_i"), 1.25 * 0.075 * 4200 / Math.Sqrt(250) * 1.905, 1e-9);
        Igual("a mano: en media el doblez del #6 no cabe en 41 cm", TdEstado(media, "td_rv_anc_i"), "NO CUMPLE");
        var alta = Calculo(LibroTd);
        CasiRel("a mano: Ldh del #6 en alta = 29.77 cm", Num(alta, "td_ldh_i"), 4200 * 1.905 / (17 * Math.Sqrt(250)), 1e-9);
        Igual("a mano: en alta sí cabe", TdEstado(alta, "td_rv_anc_i"), "CUMPLE");
        // El nudo interior en alta (8.5.2.5): 50 ≥ el mayor de 20db = 38.1 y h/2 = 30 cm.
        Casi("a mano: el nudo interior pide 38.1 cm de 50", Num(alta, "td_rv_nudo_d"), 20 * 1.905 / 50, 1e-9);
    }

    [Seccion(58, "Trabes dúctiles: el #2 solo en estribos (las listas de las varillas longitudinales y su revisión)")]
    private static void TdNumero2()
    {
        // «Quita la varilla del #2 de las trabes en acero longitudinal, déjala en estribos porque luego hay que
        // revisar trabes existentes» (el usuario, ronda 7).
        var l = Calculo(LibroTd);
        var longitudinales = new[] { "td_vcs", "td_vci", "td_vbsi", "td_vbsd", "td_vbii", "td_vbid", "td_vbic", "td_vpiel" };
        var listas = longitudinales.Select(n => (n, Donde(l, n))).Select(x => (x.n, Lista: l.Opciones(x.Item2.Hoja, x.Item2.Fila, x.Item2.Columna))).ToList();
        Check("trabes dúctiles: las ocho varillas longitudinales (corridas, bastones y piel) se eligen de una lista del #2.5 al #12, sin el #2",
            listas.All(x => x.Lista is { } o && o.SequenceEqual(new[] { "2.5", "3", "4", "5", "6", "8", "10", "12" })),
            string.Join(" · ", listas.Select(x => $"{x.n}: {(x.Lista is null ? "sin lista" : string.Join(",", x.Lista))}")));
        var (he, fe, ce) = Donde(l, "td_vest");
        Check("trabes dúctiles: el estribo sigue sin lista: acepta el #2", l.Opciones(he, fe, ce) is null);
        Igual("trabes dúctiles: con el armado del ejemplo, ninguna longitudinal es del #2", (Txt(l, "td_rv_n2"), TdEstado(l, "td_rv_n2")),
            ("Ninguna del #2", "CUMPLE"));

        // Un #2 pegado en las corridas superiores: NO CUMPLE, dice dónde, y el estado global lo cuenta.
        var corridas = Calculo(LibroTd);
        TdEscribir(corridas, ("td_vcs", 2));
        Igual("trabes dúctiles: un #2 en las corridas superiores, NO CUMPLE y dice dónde",
            (Txt(corridas, "td_rv_n2"), TdEstado(corridas, "td_rv_n2"), EstadoGlobalTd(corridas)),
            ("El #2 es solo para estribos: corridas superiores", "NO CUMPLE", "NO CUMPLE"));

        // Un #2 en un grupo que no lleva varillas (cantidad 0) no cuenta; en dos que sí, salen los dos.
        var grupos = Calculo(LibroTd);
        TdEscribir(grupos, ("td_nbid", 0), ("td_vbid", 2));
        Igual("trabes dúctiles: un #2 en bastones que no van (cantidad 0) no cuenta", TdEstado(grupos, "td_rv_n2"), "CUMPLE");
        TdEscribir(grupos, ("td_nbii", 2), ("td_vbii", 2), ("td_npiel", 2), ("td_vpiel", 2));
        Igual("trabes dúctiles: con bastones y piel del #2, salen los dos", Txt(grupos, "td_rv_n2"),
            "El #2 es solo para estribos: bastones inferiores izquierdos, varillas de piel");

        // El estribo del #2 (una trabe existente): la hoja lo calcula, sin la revisión del #2, y 14.7.3.3 pide el #3;
        // con ese estribo la hoja sigue dando lo mismo que el motor.
        var estribo = Calculo(LibroTd);
        TdEscribir(estribo, ("td_vest", 2));
        Igual("trabes dúctiles: el estribo del #2 no es «del #2 en el acero longitudinal»", TdEstado(estribo, "td_rv_n2"), "CUMPLE");
        Casi("trabes dúctiles: el estribo del #2: 14.7.3.3 pide el #3 (D/C = 3/2)", Num(estribo, "td_rv_dest"), 1.5, 1e-12);
        TdComparar(estribo, "estribo #2");
    }

    // ------------------------------------------------------------------ la trabe en el motor

    /// <summary>La trabe del motor con los datos que tiene la hoja, y lo que dice.</summary>
    private sealed record TdModelo(
        VigaDeConcreto Viga, ArmadoDeSeccion Izq, ArmadoDeSeccion Centro, ArmadoDeSeccion Der, ArmadoDeSeccion Corridas,
        ResultadoDeTramo Tramo, ResultadoDeCortante Cortante, double Ln);

    private static TdModelo TdModeloDelMotor(LibroCalculo l)
    {
        double N(string x) => Num(l, x);
        VarillaCorrugada V(string x) => CatalogoVarillas.Numero(N(x));
        var duc = Txt(l, "td_duc") == "ALTA" ? Ductilidad.Alta : Ductilidad.Media;
        var concreto = new MaterialConcreto(N("td_fc"), Lambda: Txt(l, "td_tipoc") == "PESO NORMAL" ? 1.0 : 0.75);
        var viga = new VigaDeConcreto(SeccionDeViga.Rectangular(N("td_b"), N("td_h")), concreto, new MaterialAcero(N("td_fy")), duc,
            Recubrimiento: N("td_rec"), Estribo: V("td_vest"), TamanoAgregado: N("td_tma") / 10, AceroTransversal: new MaterialAcero(N("td_fyt")));
        var cama = Txt(l, "td_capa") == "SEGUNDA CAPA";

        LechoDeBarras Lecho(string nc, string vc, string? nb, string? vb)
        {
            var lecho = LechoDeBarras.De((int)N(nc), V(vc));

            if (nb is null || N(nb) <= 0)
            {
                return lecho;
            }

            return cama ? lecho.MasEnCapa2((int)N(nb), V(vb!)) : lecho.MasEnCapa1((int)N(nb), V(vb!));
        }

        var piel = (int)N("td_npiel");
        ArmadoDeSeccion A(LechoDeBarras sup, LechoDeBarras inf) => new(sup, inf, piel, piel > 0 ? V("td_vpiel") : null);
        var izq = A(Lecho("td_ncs", "td_vcs", "td_nbsi", "td_vbsi"), Lecho("td_nci", "td_vci", "td_nbii", "td_vbii"));
        var cen = A(Lecho("td_ncs", "td_vcs", null, null), Lecho("td_nci", "td_vci", "td_nbic", "td_vbic"));
        var der = A(Lecho("td_ncs", "td_vcs", "td_nbsd", "td_vbsd"), Lecho("td_nci", "td_vci", "td_nbid", "td_vbid"));
        var cor = A(Lecho("td_ncs", "td_vcs", null, null), Lecho("td_nci", "td_vci", null, null));

        double M(string x) => N(x) * 1e5;
        var ln = N("td_ln") * 100;
        var ls = N("td_ls") > 0 ? N("td_ls") : N("td_ln");
        var tramo = TramosDeVigas.Revisar(new TramoParaRevisar(viga, ln,
            new SeccionDeTramo("Paño izquierdo", izq, M("td_mpi"), M("td_mni")),
            new SeccionDeTramo("Centro", cen, M("td_mpc"), M("td_mnc")),
            new SeccionDeTramo("Paño derecho", der, M("td_mpd"), M("td_mnd")), cor,
            ContinuoIzquierdo: Txt(l, "td_apizq") == "CONTINUO", ContinuoDerecho: Txt(l, "td_apder") == "CONTINUO",
            AnchoDeColumna: N("td_c2"), Excentricidad: N("td_exc"), SeparacionDeApoyosLaterales: ls * 100,
            EsPerimetral: Txt(l, "td_perim") == "SI"));

        var env = new[]
        {
            new CortanteEnEstacion(0, N("td_vui") * 1000), new CortanteEnEstacion(ln / 2, N("td_vuc") * 1000),
            new CortanteEnEstacion(ln, N("td_vud") * 1000)
        };
        var uniforme = Txt(l, "td_modovg") == "CARGA UNIFORME";
        var vgI = uniforme ? CortanteDeVigas.CortanteIsostaticoUniforme(N("td_wu") * 10, ln) : Math.Abs(N("td_vgid")) * 1000;
        var vgD = uniforme ? CortanteDeVigas.CortanteIsostaticoUniforme(N("td_wu") * 10, ln) : Math.Abs(N("td_vgdd")) * 1000;
        var torsion = new TorsionEnTramo(Math.Abs(N("td_tue")) * 1e5, Math.Abs(N("td_tuc")) * 1e5,
            Txt(l, "td_tipot") == "EQUILIBRIO" ? TipoDeTorsion.Equilibrio : TipoDeTorsion.Compatibilidad);
        var so = N("td_so");
        var cortante = CortanteDeVigas.Disenar(new TramoACortante(viga, ln, izq, der, env, vgI, vgD, cen, N("td_pu") * 1000,
            Torsion: torsion, Dados: new EstribosDados(V("td_vest"), (int)N("td_ramas"), so, N("td_sc"), so, N("td_lc"), N("td_lc"))));
        return new TdModelo(viga, izq, cen, der, cor, tramo, cortante, ln);
    }

    // ------------------------------------------------------------------ la comparación

    private static readonly (string Motor, string Hoja)[] TdSecciones =
        { ("Paño izquierdo", "izq"), ("Centro", "cen"), ("Paño derecho", "der"), ("Sección con solo las corridas", "cor") };

    private static readonly (string Motor, string Hoja)[] TdZonas =
        { ("Extremo izquierdo", "i"), ("Centro del claro", "c"), ("Extremo derecho", "d") };

    /// <summary>Los renglones de la hoja (el nombre de su D/C) que hacen una revisión del motor.</summary>
    private static List<string> TdDestinos(Revision r)
    {
        var c = r.Concepto;
        var res = new List<string>();
        static string Lecho(string t) => t.Contains("lecho superior", StringComparison.Ordinal) ? "sup" : "inf";

        foreach (var (motor, s) in TdSecciones)
        {
            if (!c.StartsWith(motor + ": ", StringComparison.Ordinal))
            {
                continue;
            }

            var t = c[(motor.Length + 2)..];

            if (t == "momento positivo")
            {
                res.Add($"td_rv_mu_{s}_inf");
            }
            else if (t == "momento negativo")
            {
                res.Add($"td_rv_mu_{s}_sup");
            }
            else if (t.StartsWith("acero mínimo", StringComparison.Ordinal))
            {
                res.AddRange(new[] { $"td_k_min_{s}_{Lecho(t)}", "td_rv_asmin" });
            }
            else if (t.StartsWith("acero máximo", StringComparison.Ordinal) || t.StartsWith("cuantía de tensión", StringComparison.Ordinal))
            {
                res.AddRange(new[] { $"td_k_max_{s}_{Lecho(t)}", "td_rv_asmax" });
            }
            else if (t.StartsWith("deformación neta de tensión", StringComparison.Ordinal))
            {
                res.AddRange(new[] { $"td_k_et_{s}_{(t.EndsWith("positivo", StringComparison.Ordinal) ? "inf" : "sup")}", "td_rv_et" });
            }
            else if (t.StartsWith("separación de varillas a tensión", StringComparison.Ordinal)
                     || t.StartsWith("ancho de la cara a tensión", StringComparison.Ordinal))
            {
                res.AddRange(new[] { $"td_k_agr_{s}_{Lecho(t)}", "td_rv_agr" });
            }
            else if (t.StartsWith("varillas en el", StringComparison.Ordinal))
            {
                res.AddRange(new[] { $"td_k_nv_{s}_{Lecho(t)}", "td_rv_nv" });
            }
            else if (t.StartsWith("ancho que ocupan", StringComparison.Ordinal))
            {
                res.AddRange(new[] { $"td_k_an{(t.EndsWith("capa 2", StringComparison.Ordinal) ? 2 : 1)}_{s}_{Lecho(t)}", "td_rv_ancho" });
            }
            else if (t.StartsWith("separación del refuerzo de piel", StringComparison.Ordinal))
            {
                res.Add("td_rv_piel");
            }
            else if (t.StartsWith("MR positivo contra la mitad", StringComparison.Ordinal))
            {
                res.Add($"td_rv_mit_{s}");
            }
            else if (t.StartsWith("MR positivo contra un cuarto", StringComparison.Ordinal))
            {
                res.Add("td_rv_cua_p");
            }
            else if (t.StartsWith("MR negativo contra un cuarto", StringComparison.Ordinal))
            {
                res.Add("td_rv_cua_n");
            }

            return res;
        }

        foreach (var (motor, z) in TdZonas)
        {
            if (!c.StartsWith(motor + ": ", StringComparison.Ordinal))
            {
                continue;
            }

            var t = c[(motor.Length + 2)..];
            var destino = t switch
            {
                _ when t.StartsWith("dimensiones de la sección por cortante", StringComparison.Ordinal) => $"td_rv_dim_{z}",
                "fuerza cortante" => $"td_rv_vr_{z}",
                "separación de estribos" => $"td_rv_s_{z}",
                _ when t.StartsWith("refuerzo mínimo por cortante", StringComparison.Ordinal) => $"td_rv_avs_{z}",
                _ when t.StartsWith("separación libre entre estribos", StringComparison.Ordinal) => $"td_rv_sl_{z}",
                _ when t.StartsWith("estribo cerrado por cortante y torsión", StringComparison.Ordinal) => $"td_rv_tst_{z}",
                _ when t.StartsWith("separación de los estribos de torsión", StringComparison.Ordinal) => $"td_rv_tsp_{z}",
                _ when t.StartsWith("acero transversal mínimo por torsión", StringComparison.Ordinal) => $"td_rv_tmin_{z}",
                _ when t.StartsWith("longitud de la zona confinada", StringComparison.Ordinal) => "td_rv_lc",
                _ => null
            };

            if (destino is not null)
            {
                res.Add(destino);
            }

            return res;
        }

        var general = c switch
        {
            _ when c.StartsWith("Torsión en los extremos", StringComparison.Ordinal) => "td_rv_tdim_e",
            _ when c.StartsWith("Torsión en el centro", StringComparison.Ordinal) => "td_rv_tdim_c",
            "Resistencia del concreto" => "td_rv_fc",
            "Concreto de peso normal (λ)" => "td_rv_lam",
            "Peralte de la viga" => "td_rv_h25",
            "Relación peralte / ancho, h/bw" => "td_rv_hb",
            "Ancho de la viga" => "td_rv_bmin",
            "Ancho de la viga contra el de la columna" => "td_rv_bc",
            "Excentricidad del eje de la viga respecto al de la columna" => "td_rv_exc",
            "Claro libre" => "td_rv_ln",
            "Separación de apoyos laterales entre el ancho" or "Separación de apoyos laterales" => "td_rv_ls",
            "Barras corridas superiores" => "td_rv_ncs",
            "Diámetro de las barras corridas superiores" => "td_rv_dcs",
            "Barras corridas inferiores" => "td_rv_nci",
            "Diámetro de las barras corridas inferiores" => "td_rv_dci",
            "Área de las corridas inferiores" => "td_rv_acim",
            "Refuerzo positivo que entra a los apoyos continuos" => "td_rv_610",
            "Integridad: refuerzo positivo continuo" => "td_rv_inta",
            "Integridad: refuerzo negativo continuo" => "td_rv_intb",
            "Diámetro del estribo" => "td_rv_dest",
            "Ramas del estribo" => "td_rv_ramas",
            _ => null
        };

        if (general is not null)
        {
            res.Add(general);
        }

        return res;
    }

    /// <summary>Todos los renglones de la hoja que hacen revisiones del motor.</summary>
    private static IEnumerable<string> TdTodos()
    {
        foreach (var x in new[]
                 {
                     "fc", "lam", "h25", "hb", "bmin", "bc", "exc", "ln", "ls", "piel", "ncs", "dcs", "nci", "dci", "acim", "610", "inta",
                     "intb", "mit_izq", "mit_der", "cua_p", "cua_n", "dest", "ramas", "lc", "tdim_e", "tdim_c", "asmin", "asmax", "et", "agr",
                     "nv", "ancho", "dim_i", "dim_d"
                 })
        {
            yield return "td_rv_" + x;
        }

        foreach (var s in new[] { "izq", "cen", "der" })
        {
            foreach (var l in new[] { "sup", "inf" })
            {
                yield return $"td_rv_mu_{s}_{l}";

                foreach (var k in new[] { "min", "max", "et", "agr", "nv", "an1", "an2" })
                {
                    yield return $"td_k_{k}_{s}_{l}";
                }
            }
        }

        yield return "td_k_min_cor_sup";
        yield return "td_k_min_cor_inf";

        foreach (var z in new[] { "i", "c", "d" })
        {
            foreach (var k in new[] { "vr", "s", "avs", "sl", "tst", "tsp", "tmin" })
            {
                yield return $"td_rv_{k}_{z}";
            }
        }
    }

    /// <summary>«CUMPLE», «NO CUMPLE» o «N/A» del renglón cuya D/C se llama así.</summary>
    private static string TdEstado(LibroCalculo l, string nombreDc)
    {
        if (nombreDc.StartsWith("td_k_", StringComparison.Ordinal))
        {
            return Txt(l, "td_e_" + nombreDc[5..]);
        }

        var (h, f, c) = Donde(l, nombreDc);
        return Convert.ToString(l.Valor(h, f, c + 1), CultureInfo.InvariantCulture) ?? string.Empty;
    }

    private static string EstadoGlobalTd(LibroCalculo l)
    {
        // El estado global está en el primer renglón del RESULTADO (C7 en la hoja principal).
        for (var f = 5; f < 12; f++)
        {
            if (Equals(l.Valor(HojaTd, f, 2), "Estado global ="))
            {
                return Convert.ToString(l.Valor(HojaTd, f, 3), CultureInfo.InvariantCulture) ?? string.Empty;
            }
        }

        return "(sin estado global)";
    }

    private static void TdEscribir(LibroCalculo l, params (string Nombre, object Valor)[] datos)
    {
        foreach (var (nombre, valor) in datos)
        {
            Escribir(l, nombre, valor is int i ? (double)i : valor);
        }
    }

    private static void TdSinErrores(LibroCalculo l, string caso)
    {
        foreach (var hoja in new[] { HojaTd, "TABLAS" })
        {
            var errores = l.ValoresDeFormulas(hoja).Where(kv => kv.Value is ErrorExcel e && e.Texto != "#N/A")
                .Select(kv => $"{LibroConFormato.NombreColumna(kv.Key.Columna)}{kv.Key.Fila} {((ErrorExcel)kv.Value!).Texto}").ToList();
            Check($"{caso}: ninguna fórmula de {hoja} da error", errores.Count == 0, string.Join(", ", errores.Take(8)));
        }
    }

    private static void TdCerca(string nombre, double hoja, double motor, double tol = TdTol) =>
        Check(nombre, Math.Abs(hoja - motor) <= tol * Math.Max(1e-6, Math.Abs(motor)) || Math.Abs(hoja - motor) < 1e-9,
            $"hoja {hoja}, motor {motor}");

    /// <summary>Compara la hoja con el motor con los datos que tenga; devuelve lo que dijo el motor.</summary>
    private static TdModelo TdComparar(LibroCalculo l, string caso)
    {
        var m = TdModeloDelMotor(l);
        var t = m.Tramo;
        var r = m.Cortante;

        // Las resistencias de las cuatro secciones (compatibilidad de deformaciones) y los probables.
        var secciones = new[] { ("izq", t.Secciones[0]), ("cen", t.Secciones[1]), ("der", t.Secciones[2]), ("cor", t.SoloCorridos!) };
        var nombresMr = new Dictionary<string, (string Neg, string Pos)>
        {
            ["izq"] = ("td_mrin", "td_mrip"), ["cen"] = ("td_mrcn", "td_mrcp"), ["der"] = ("td_mrdn", "td_mrdp"), ["cor"] = ("td_mrkn", "td_mrkp")
        };

        foreach (var (s, sec) in secciones)
        {
            TdCerca($"{caso}: MR⁻ {s}", Num(l, nombresMr[s].Neg) * 1e5, sec.MRNegativo);
            TdCerca($"{caso}: MR⁺ {s}", Num(l, nombresMr[s].Pos) * 1e5, sec.MRPositivo);
            TdCerca($"{caso}: d⁻ {s}", Num(l, $"td_d_{s}_sup"), sec.PeralteNegativo);
            TdCerca($"{caso}: d⁺ {s}", Num(l, $"td_d_{s}_inf"), sec.PeraltePositivo);
            TdCerca($"{caso}: As,mín superior {s}", Num(l, $"td_asmin_{s}_sup"), sec.AsMinimoSuperior);
        }

        TdCerca($"{caso}: Mpr⁻ izquierdo", Num(l, "td_mprin") * 1e5, r.MprNegativoIzquierdo);
        TdCerca($"{caso}: Mpr⁺ izquierdo", Num(l, "td_mprip") * 1e5, r.MprPositivoIzquierdo);
        TdCerca($"{caso}: Mpr⁻ derecho", Num(l, "td_mprdn") * 1e5, r.MprNegativoDerecho);
        TdCerca($"{caso}: Mpr⁺ derecho", Num(l, "td_mprdp") * 1e5, r.MprPositivoDerecho);
        TdCerca($"{caso}: Ve izquierdo", Num(l, "td_vei") * 1000, r.VeIzquierdo);
        TdCerca($"{caso}: Ve derecho", Num(l, "td_ved") * 1000, r.VeDerecho);
        TdCerca($"{caso}: cortante del sismo izquierdo", Num(l, "td_vsi") * 1000, r.CortanteSismicoIzquierdo);
        TdCerca($"{caso}: cortante del sismo derecho", Num(l, "td_vsd") * 1000, r.CortanteSismicoDerecho);
        Igual($"{caso}: ¿Vc = 0 a la izquierda?", Txt(l, "td_vc0i") == "SI", r.VcNulaIzquierda);
        Igual($"{caso}: ¿Vc = 0 a la derecha?", Txt(l, "td_vc0d") == "SI", r.VcNulaDerecha);
        TdCerca($"{caso}: Vc izquierdo", Num(l, "td_vcz_i") * 1000, r.VcIzquierdo);
        TdCerca($"{caso}: Vc del centro", Num(l, "td_vcz_c") * 1000, r.VcCentro);
        TdCerca($"{caso}: Vc derecho", Num(l, "td_vcz_d") * 1000, r.VcDerecho);
        TdCerca($"{caso}: V de diseño izquierdo", Num(l, "td_vz_i") * 1000, r.CortanteIzquierdo);
        TdCerca($"{caso}: V de diseño del centro", Num(l, "td_vz_c") * 1000, r.CortanteCentro);
        TdCerca($"{caso}: V de diseño derecho", Num(l, "td_vz_d") * 1000, r.CortanteDerecho);
        Igual($"{caso}: estribos en la zona confinada", (int)Num(l, "td_nest"), r.EstribosIzquierda);
        Igual($"{caso}: formato de CadLink", Txt(l, "td_cadlink"), r.FormatoCadLink);
        Igual($"{caso}: ¿cubre el alzado de CadLink?", Txt(l, "td_cubre") == "SI", r.CubreAlzadoCadLink);
        Igual($"{caso}: ramas que pide la norma", (int)Num(l, "td_ramreq"),
            (int)r.Revisiones.Single(x => x.Concepto == "Ramas del estribo").Limite);

        // VR = FR(Vc + Vs) de cada zona que el motor revisa, directo.
        foreach (var (motor, z) in TdZonas)
        {
            if (r.Revisiones.FirstOrDefault(x => x.Concepto == motor + ": fuerza cortante") is { } vr)
            {
                TdCerca($"{caso}: VR de la zona «{motor}»", Num(l, $"td_vrz_{z}") * 1000, vr.Limite);
                TdCerca($"{caso}: Vs con que se revisa la zona «{motor}»", Num(l, $"td_vsz_{z}") * 1000,
                    (vr.Limite / FactoresDeResistencia.Cortante) - (Num(l, $"td_vcz_{z}") * 1000), 1e-6);
            }
        }

        // El peralte mínimo de la tabla 6.3.3.1.1 no es una revisión: el motor avisa que hay que
        // calcular las deflexiones, y la hoja lo dice en su renglón.
        Igual($"{caso}: ¿hay que calcular las deflexiones? (aviso del motor)", Txt(l, "td_defl").StartsWith("SI", StringComparison.Ordinal),
            t.Avisos.Any(a => a.Contains("6.3.3.1.1", StringComparison.Ordinal)));

        // Cada revisión del motor contra el renglón de la hoja que la hace.
        var grupos = new Dictionary<string, List<Revision>>();

        foreach (var rev in t.Revisiones.Concat(r.Revisiones))
        {
            var destinos = TdDestinos(rev);
            Check($"{caso}: la hoja hace la revisión «{rev.Concepto}»", destinos.Count > 0, rev.ToString());

            foreach (var d in destinos)
            {
                (grupos.TryGetValue(d, out var lista) ? lista : grupos[d] = new List<Revision>()).Add(rev);
            }
        }

        foreach (var d in TdTodos())
        {
            var estado = TdEstado(l, d);

            if (!grupos.TryGetValue(d, out var revs))
            {
                Check($"{caso}: {d} dice N/A (el motor no la revisa)", estado == "N/A", $"la hoja dice {estado}");
                continue;
            }

            var cumple = revs.All(x => x.Cumple);
            Check($"{caso}: {d} {(cumple ? "CUMPLE" : "NO CUMPLE")} como el motor", estado == (cumple ? "CUMPLE" : "NO CUMPLE"),
                $"la hoja dice {estado}; el motor: {string.Join(" | ", revs)}");

            // La de λ es de sí o no: en la hoja su valor es λ, no una D/C.
            if (d == "td_rv_lam")
            {
                continue;
            }

            var indice = revs.Max(x => x.Indice);
            var dc = Num(l, d);

            if (double.IsInfinity(indice))
            {
                Check($"{caso}: {d} D/C ≥ 99 (el motor da infinito)", dc >= 99, $"hoja {dc}");
            }
            else if (revs.Any(x => x.Indice < 0))
            {
                Check($"{caso}: {d} D/C grande con εt ≤ 0", dc >= 99, $"hoja {dc}");
            }
            else
            {
                TdCerca($"{caso}: {d} D/C = {indice:0.####}", dc, indice, 1e-6);
            }
        }

        TdSinErrores(l, caso);
        return m;
    }

    /// <summary>Las revisiones que la hoja hace del detallador (anclaje con doblez y nudo de 8.5.2.5) y las Ld.</summary>
    private static void TdAnclaje(LibroCalculo l, TdModelo m, string caso)
    {
        var viga = m.Viga;

        foreach (var (lado, txt, armado, apoyo) in new[] { ("i", "izquierdo", m.Izq, "td_apizq"), ("d", "derecho", m.Der, "td_apder") })
        {
            var barras = armado.Superior.Todas.Concat(armado.Inferior.Todas).Select(g => g.Diametro).ToList();
            var mayor = barras.MaxBy(b => ReglasDeVigas.LongitudConGancho(viga, b))!;
            var ldh = ReglasDeVigas.LongitudConGancho(viga, mayor);
            TdCerca($"{caso}: Ldh del apoyo {txt} como ReglasDeVigas.LongitudConGancho ({mayor.Nombre})", Num(l, $"td_ldh_{lado}"), ldh);
            var disponible = Num(l, "td_c1") - 5 - Num(l, "td_recn");
            var extremo = Txt(l, apoyo) == "EXTREMO";
            Igual($"{caso}: anclaje con doblez en el apoyo {txt}", TdEstado(l, $"td_rv_anc_{lado}"),
                !extremo ? "N/A" : ldh <= disponible + 1e-9 ? "CUMPLE" : "NO CUMPLE");
            var k = viga.Acero.Grado <= 42 ? 20 : viga.Acero.Grado <= 56 ? 26 : 32;
            var nudo = Math.Max(k * barras.Max(b => b.DiametroCm), viga.H / 2);
            Igual($"{caso}: nudo del apoyo {txt} (8.5.2.5)", TdEstado(l, $"td_rv_nudo_{lado}"),
                viga.Ductilidad != Ductilidad.Alta || extremo ? "N/A" : Num(l, "td_c1") >= nudo - 1e-9 ? "CUMPLE" : "NO CUMPLE");
        }

        var sup = m.Izq.Superior.Todas.Concat(m.Der.Superior.Todas).Select(g => g.Diametro).MaxBy(v => v.DiametroCm)!;
        var inf = m.Izq.Inferior.Todas.Concat(m.Der.Inferior.Todas).Concat(m.Centro.Inferior.Todas).Select(g => g.Diametro).MaxBy(v => v.DiametroCm)!;
        TdCerca($"{caso}: Ld de la superior más gruesa ({sup.Nombre})", Num(l, "td_ld_s"), ReglasDeVigas.LongitudDeDesarrollo(viga, sup, Lecho.Superior));
        TdCerca($"{caso}: Ld de la inferior más gruesa ({inf.Nombre})", Num(l, "td_ld_i"), ReglasDeVigas.LongitudDeDesarrollo(viga, inf, Lecho.Inferior));
    }
}
