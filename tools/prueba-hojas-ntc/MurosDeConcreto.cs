using System.Globalization;
using CadLink.Diseno;
using CadLink.Diseno.Concreto.Muros;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;

namespace CadLink.Pruebas.HojasNtc;

// ============================================================================
//  EL LIBRO «MUROS DE CONCRETO ARMADO - NTC 2023» CONTRA EL MOTOR (CadLink.Diseno, Concreto/Muros)
//
//  Cada juego de datos se escribe en el libro por nombre (como lo haría el usuario en la vista de
//  la hoja), se lee lo que calcula CadLink y se arma el mismo muro en el motor
//  (SeccionesDeMuro.Rectangular + MuroDeConcreto.DeUnTramo con las combinaciones de la hoja en la
//  base, que es la sección crítica) para comparar renglón por renglón: la sección (barras, Ast),
//  el tope de compresión, la D/C de flexocompresión de cada combinación (en el plano y con el
//  momento fuera del plano), Ve, VR, el tope de cortante, la fricción, los elementos de borde (c,
//  si se requieren, su longitud, hx, Ash, separaciones) y los límites de la malla.
//
//  Tolerancias: 1e-6 relativo donde la hoja hace la misma cuenta que el motor (sección, cortante,
//  fricción, límites). La D/C de flexocompresión con momento fuera del plano sale de 41 cargas
//  fijas y cinco bisecciones con el contorno exacto, contra la bisección de 100 pasos del motor:
//  difieren menos de 0.01 % (se pide 0.05 %). El eje neutro de los bordes, con 50 bisecciones
//  contra 64: 1e-6. El Mpr y el Mn de la regla de FR se interpolan sobre los 78 puntos del
//  diagrama, contra la cuenta exacta del motor: 0.1 %.
// ============================================================================

internal static partial class Programa
{
    private const string LibroMuros = "MUROS DE CONCRETO ARMADO - NTC 2023.xlsx";

    /// <summary>Una combinación como se escribe en la hoja: t y t·m.</summary>
    private sealed record CombinacionDeMuro(string Nombre, bool Sismo, double Pu, double Vu, double? VuSismo, double M3, double M2);

    [Seccion(20, "Muros de concreto armado: el libro nuevo")]
    private static void MurosLibroNuevo()
    {
        RevisarLibroNuevo(LibroMuros, minimoDeDatos: 30);

        var l = Calculo(LibroMuros);
        var formato = LibroConFormato.Abrir(RutaDeLibro(LibroMuros));
        Check("muros: las hojas MURO, COMBINACIONES, DIAGRAMA, VIGA DE ACOPLAMIENTO y ETABS se ven; _ARMADO, _SUPERFICIE, _BIAXIAL, _CADLINK3D, _COLORES y _FUERZAS no",
            formato.Hojas.Where(h => !h.Oculta).Select(h => h.Nombre).SequenceEqual(new[] { "MURO", "COMBINACIONES", "DIAGRAMA", "VIGA DE ACOPLAMIENTO", "ETABS" })
            && new[] { "_ARMADO", "_SUPERFICIE", "_BIAXIAL", "_CADLINK3D", "_COLORES", "_FUERZAS" }.All(x => formato.Hojas.Any(h => h.Nombre == x && h.Oculta)),
            string.Join(", ", formato.Hojas.Select(h => h.Nombre + (h.Oculta ? " (oculta)" : ""))));

        // La hoja ETABS: lo que CadLinkMuros.bas (los botones de CadLink que la llenan) conoce de ella. Si
        // muros_concreto.py la cambia, el módulo tiene que cambiar con ella.
        var enc = new[] { "Pier", "Piso", "Lw (cm)", "t (cm)", "H (m)", "Hm (m)", "f'c (kg/cm²)", "Sección", "Material", "Pu máx (t)", "Vu máx (t)",
            "Mu máx en el plano (t·m)", "Mu máx fuera del plano (t·m)", "Nu (t)" };
        var res = new[] { "Resultado", "D/C flexocompresión", "Combinación que gobierna", "Ve/VR", "Combinación que gobierna", "Elementos de borde", "Revisiones que no cumplen" };
        var hojaEtabs = formato.Hoja("ETABS")!;
        Check("muros, ETABS: los encabezados de B14 a O14 y de Q14 a W14 (y de Y14 a AE14, ocultas) son los que conoce CadLinkMuros",
            enc.Select((t, j) => Equals(Celda(l, "ETABS", LibroConFormato.NombreColumna(2 + j) + "14"), t)).All(x => x)
            && res.Select((t, j) => Equals(Celda(l, "ETABS", LibroConFormato.NombreColumna(17 + j) + "14"), t) && Equals(Celda(l, "ETABS", LibroConFormato.NombreColumna(25 + j) + "14"), t)).All(x => x)
            && Enumerable.Range(25, 7).All(c => hojaEtabs.AnchoColumna(c) < 0.01));
        Check("muros, ETABS: Q15:W1014 muestran lo de Y15:AE1014 (mil muros con fórmula) y el área de impresión llega al primero (A1:W15)",
            Enumerable.Range(0, 7).All(j => l.EsFormula("ETABS", 15, 17 + j) && l.EsFormula("ETABS", 1014, 17 + j)) && !l.EsFormula("ETABS", 1015, 17)
            && Equals(l.Valor("ETABS", 15, 17), string.Empty) && formato.Info("ETABS")?.AreaDeImpresion.SingleOrDefault().ToString() == "A1:W15",
            string.Join(",", formato.Info("ETABS")?.AreaDeImpresion.Select(a => a.ToString()) ?? Array.Empty<string>()));
        Check("muros, ETABS: las combinaciones del grupo B se usan por omisión, como en la hoja ETABS de TRABES, y las que tienen sismo son las envolventes",
            Txt(l, "mc_etcomb") == "ENVOL X DIN, ENVOL Y DIN, 1.3 CM + 1.5 CVMAX, 1.4 CARGA MAX" && Txt(l, "mc_etsis") == "ENVOL X DIN, ENVOL Y DIN", Txt(l, "mc_etcomb"));
        Check("muros, _FUERZAS: los encabezados de B4 a L4", new[] { "Pier", "Piso", "Combinación", "Ubicación", "Paso", "P (t)", "V2 (t)", "V3 (t)", "T (t·m)", "M2 (t·m)", "M3 (t·m)" }
            .Select((t, j) => Equals(Celda(l, "_FUERZAS", LibroConFormato.NombreColumna(2 + j) + "4"), t)).All(x => x));
        Igual("muros: el ejemplo cumple todo", Txt(l, "mc_estado"), "CUMPLE");

        // La vista de la hoja: los datos son datos, con su unidad, y las revisiones salen en color.
        var app = AppDeHoja.Armar(l, formato, "MURO", LibroMuros);
        var renglones = app.Bloques.SelectMany(b => b.Partes).OfType<RenglonApp>().ToList();
        var lw = renglones.FirstOrDefault(r => r.Etiqueta.StartsWith("Longitud del muro", StringComparison.Ordinal));
        Check("muros, vista: «Longitud del muro, Lw» es un dato en cm", lw is not null && lw.Valores.Any(v => v.EsDato) && lw.Unidad == "cm",
            lw is null ? "no está" : $"{lw.Unidad} {string.Join(";", lw.Valores.Select(v => v.EsDato))}");
        var duc = renglones.FirstOrDefault(r => r.Etiqueta.StartsWith("Grado de ductilidad", StringComparison.Ordinal));
        Check("muros, vista: la ductilidad se elige de BAJA/MEDIA/ALTA", duc?.Valores.FirstOrDefault()?.Opciones?.SequenceEqual(new[] { "BAJA", "MEDIA", "ALTA" }) == true);
        var tabla = app.Bloques.SelectMany(b => b.Partes).OfType<TablaApp>().ToList();
        Check("muros, vista: MURO no tiene tablas sueltas (las largas van en sus hojas)", tabla.Count == 0, $"{tabla.Count} tablas");
        var comb = AppDeHoja.Armar(l, formato, "COMBINACIONES", LibroMuros);
        var t = comb.Bloques.SelectMany(b => b.Partes).OfType<TablaApp>().FirstOrDefault();
        Check("muros, vista: COMBINACIONES es una tabla de 16 columnas y 24 renglones", t is not null && t.Encabezados.Count == 16 && t.Filas.Count + t.Omitidas >= 14,
            t is null ? "sin tabla" : $"{t.Encabezados.Count} columnas, {t.Filas.Count} renglones");
        var diag = AppDeHoja.Armar(l, formato, "DIAGRAMA", LibroMuros);
        var puntos = diag.Bloques.SelectMany(b => b.Partes).OfType<TablaApp>().ToList();
        Check("muros, vista: DIAGRAMA es una sola tabla de 78 puntos, sin datos que escribir",
            puntos.Count == 1 && puntos[0].Filas.Count == 78 && diag.Datos == 0, $"{puntos.Count} tablas, {diag.Datos} datos");
        Check("muros, vista: DIAGRAMA trae sus dos gráficas", diag.Graficas.Count() == 2);
        var g = diag.Graficas.FirstOrDefault();
        // Las series de demandas son de solo puntos; la vista deja fuera la que no tiene ningún punto
        // (en el ejemplo todas cumplen: «No cumple» va toda en #N/A).
        Check("muros, vista: la gráfica en el plano lleva las demandas como puntos sin línea",
            g is not null && g.Series.Any(s => s.Nombre == "Cumple") && g.Series.Where(s => s.Nombre is "Cumple" or "No cumple").All(s => s.Marcadores),
            g is null ? "" : string.Join(", ", g.Series.Select(s => $"{s.Nombre} ({s.X.Count}, marcadores {s.Marcadores})")));

        // Los colores de STRUCTURAL DESIGN: la gráfica lleva los del tema claro (--sb-phi, --sb-text-dim y los
        // puntos verdes del diagrama 3D) y CadLink_Colores da su par del tema oscuro.
        var colores = g?.Series.ToDictionary(s => s.Nombre, s => s.Color.ToUpperInvariant()) ?? new Dictionary<string, string>();
        Check("muros, colores: diseño 334155 y nominal 6B7280 (tema claro de STRUCTURAL DESIGN)",
            colores.GetValueOrDefault("Diseño ϕPn–ϕMn") == "334155" && colores.GetValueOrDefault("Nominal Pn–Mn") == "6B7280",
            string.Join(", ", colores.Select(kv => $"{kv.Key} {kv.Value}")));
        // Los puntos de las demandas llevan su color en el marcador (c:marker/c:spPr), sin línea: así los
        // escribe libro.py; que la vista los lea de ahí es del trabajo de la figura 3D en la vista de la hoja.
        using (var z = System.IO.Compression.ZipFile.OpenRead(RutaDeLibro(LibroMuros)))
        {
            var xml = new StreamReader(z.GetEntry("xl/charts/chart1.xml")!.Open()).ReadToEnd();
            Check("muros, colores: los puntos «Cumple» en 2E9D4A y «No cumple» en DC2626, sin línea",
                System.Text.RegularExpressions.Regex.IsMatch(xml, "<c:v>Cumple</c:v>.*?<a:noFill/>.*?<c:marker>.*?2E9D4A")
                && System.Text.RegularExpressions.Regex.IsMatch(xml, "<c:v>No cumple</c:v>.*?<a:noFill/>.*?<c:marker>.*?DC2626"));
        }
        Check("muros, colores: CadLink_Colores con el par oscuro (334155 → CBD5E1, 6B7280 → 98A2AE)",
            formato.Nombres.ContainsKey("CadLink_Colores") && Equals(Celda(l, "_COLORES", "B4"), "334155") && Equals(Celda(l, "_COLORES", "C4"), "CBD5E1")
            && Equals(Celda(l, "_COLORES", "B5"), "6B7280") && Equals(Celda(l, "_COLORES", "C5"), "98A2AE"));

        // El diagrama 3D: sección rectangular B = Lw y H = t, varillas con diámetro y demandas.
        Igual("muros, 3D: forma", Convert.ToString(Celda(l, "_CADLINK3D", "B4"), CultureInfo.InvariantCulture), "RECTANGULAR");
        CasiRel("muros, 3D: B = Lw", Num(l, "mc_Lw"), (double)Celda(l, "_CADLINK3D", "B5")!, 1e-12);
        CasiRel("muros, 3D: H = t", Num(l, "mc_t"), (double)Celda(l, "_CADLINK3D", "B6")!, 1e-12);
    }

    [Seccion(21, "Muros de concreto armado: el ejemplo (ductilidad media, con elementos de borde) contra el motor")]
    private static void MurosEjemplo()
    {
        var l = Calculo(LibroMuros);
        var (_, r) = MurosCompararConElMotor(l, "ejemplo");

        // A mano (ec. 6.5.5.3.3, ductilidad media, f'c = 250, √250 = 15.811388): Hm/Lm = 1 500/400 = 3.75
        // → αc = 0.53; ρt = 2·1.266769/(25·20) = 0.0050671; Acv = 25·400 = 10 000 cm².
        // VR = 0.75(0.53·15.811388 + 0.0050671·4 200)·10 000 = 0.75(8.380036 + 21.281817)·10 000 = 222 463.9 kg.
        CasiRel("ejemplo, a mano: VR = 0.75(αc√f'c + ρt·fyt)Acv = 222.464 t", Num(l, "mc_dvvr"), 222.4639, 1e-5);
        // c límite (ec. 8.7.7.2.a): δu = δ·Q·R' = 2·3·2 = 12 cm, δu/Hmsc = 12/1 500 = 0.008,
        // Lm/(600·1.5·0.008) = 400/7.2 = 55.556 cm; con Pu = 192 t, c = 75.37 cm ≥ 55.56: se requiere,
        // con longitud el mayor de 75.37 − 40 y 75.37/2 = 37.69 cm ≤ Lb = 50 cm.
        CasiRel("ejemplo, a mano: c límite = 400/(600·1.5·0.008) = 55.556 cm", Num(l, "mc_clim"), 400 / 7.2, 1e-9);
        CasiRel("ejemplo, a mano: longitud requerida = c/2", Num(l, "mc_lreqp"), Num(l, "mc_cp") / 2, 1e-12);
        // Ash (tabla 8.7.7.4.g): Lb = 50, núcleo 44 × 19; 0.3(1 250/836 − 1)·250/4 200 = 0.0088431 > 0.09·250/4 200 = 0.0053571;
        // con s = 7.5 y bc = 44: Ash ≥ 0.0088431·7.5·44 = 2.918 cm²; hay 2·2 = 4 ramas de #4 = 5.067 cm².
        CasiRel("ejemplo, a mano: Ash/(s·bc) = 0.3(Ag/Ach − 1)f'c/fyt = 0.0088431", Num(l, "mc_kash"), 0.3 * ((50.0 * 25) / (44.0 * 19) - 1) * 250 / 4200, 1e-9);
        CasiRel("ejemplo, a mano: Ash requerida a lo largo = 0.0088431·7.5·44 = 2.918 cm²", Num(l, "mc_kash") * 7.5 * 44, 2.91822, 1e-4);
        Check("ejemplo: el motor dice que cumple todo", r.Cumple, string.Join("; ", r.Fallas.Select(f => f.ToString())));
    }

    [Seccion(22, "Muros de concreto armado: W1 del motor (alta, 20×300) contra el motor y sus cuentas a mano")]
    private static void MurosW1()
    {
        var l = Calculo(LibroMuros);
        MurosEscribirW1(l, conBordes: true);
        var (_, r) = MurosCompararConElMotor(l, "W1");

        // Los números a mano de tools/prueba-diseno/Muros.cs (sección 43) para el mismo muro.
        CasiRel("W1, a mano: Ast = 16·2.850230 + 22·1.266769 = 73.4726 cm²", Num(l, "mc_Ast"), 73.47258, 1e-6);
        CasiRel("W1, a mano: D/C(150 t, 400 t·m) = 0.67809", MurosCombinacion(l, 0, "kdc"), 0.67809, 3e-3);
        CasiRel("W1, a mano: Ve = (60 − 58) + 1.680911·58 = 99.4929 t", MurosCombinacion(l, 0, "kve"), 99.492859, 1e-6);
        CasiRel("W1, a mano: VR = 0.75(0.53·17.320508 + 0.0063338·4 200)·6 000 = 161.019 t", MurosCombinacion(l, 0, "kvr"), 161.019054, 1e-6);
        CasiRel("W1, a mano: tope FR·2.12√f'c·Acv = 165.238 t", Num(l, "mc_tope"), 165.237647, 1e-6);
        CasiRel("W1, a mano: c límite = 300/(600·1.5·0.0106667) = 31.25 cm", Num(l, "mc_clim"), 31.25, 1e-6);
        CasiRel("W1, a mano: c de 150 t = 60.8935 cm (bisección del equilibrio)", Num(l, "mc_cp"), 60.8935, 1e-4);
        CasiRel("W1, a mano: Ash requerida = 0.0142857·5·36 = 2.5714 cm²", Num(l, "mc_kash") * 5 * 36, 2.5714286, 1e-6);
        CasiRel("W1, a mano: Ldh = 0.075·4 200·1.27/17.320508 = 23.0969 cm", Num(l, "mc_ldh"), 23.09690, 1e-5);
        CasiRel("W1, a mano: ρ del extremo = 22.8018/900 = 0.0253354", Num(l, "mc_rext"), 0.0253354, 1e-5);
        CasiRel("W1, a mano: fricción VR = 0.75·1.0(27.8689·4 200 + 99 000) = 162.037 t", Num(l, "mc_VRf"), 162.03707, 1e-6);
        Check("W1: en la hoja, como en el motor, solo falla el espesor (t = 20 < 25 cm)",
            Num(l, "mc_nnc") == 1 && Txt(l, "mc_estado") == "NO CUMPLE" && r.Fallas.Count() == 1, $"{Num(l, "mc_nnc")} revisiones no cumplen");
    }

    [Seccion(23, "Muros de concreto armado: W1 sin elementos de borde y con cortante excesivo (no cumple)")]
    private static void MurosW1NoCumple()
    {
        // Sin bordes: c sigue arriba de 31.25 cm y no hay estribos (borde requerido y no puesto).
        var l = Calculo(LibroMuros);
        MurosEscribirW1(l, conBordes: false);
        var (_, r) = MurosCompararConElMotor(l, "W1 sin bordes");
        Check("W1 sin bordes: la hoja dice NO CUMPLE en la longitud del elemento de borde (motor igual)",
            Num(l, "mc_reqp") == 1 && Num(l, "mc_lprov") == 0 && !MurosRevision(r, "Longitud del elemento de borde, extremo +x").Cumple);

        // Vush = 118 t: Ve = 2 + 1.680911·118 = 200.348 t > tope 165.238 t (8.7.5.4) y > VR.
        var v = Calculo(LibroMuros);
        MurosEscribirW1(v, conBordes: true, vSismo: 118);
        var (_, rv) = MurosCompararConElMotor(v, "W1 con Vush = 118 t");
        CasiRel("W1 con 118 t: Ve = 200.348 t", MurosCombinacion(v, 0, "kve"), 200.34754, 1e-6);
        Check("W1 con 118 t: NO CUMPLE el cortante, el tope y la fricción, como en el motor",
            Num(v, "mc_dvmax") > 1 && MurosCombinacion(v, 0, "kdt") > 1 && MurosCombinacion(v, 0, "kdf") > 1
            && !MurosRevision(rv, "Tope de la sección por cortante en x").Cumple && !MurosRevision(rv, "Cortante por fricción").Cumple);
        Igual("W1 con 118 t: la combinación +SX dice NO CUMPLE", MurosTexto(v, 0, "kest"), "NO CUMPLE");
    }

    [Seccion(24, "Muros de concreto armado: W3 de ductilidad baja (una capa, sin bordes) contra el motor")]
    private static void MurosW3()
    {
        var l = Calculo(LibroMuros);
        MurosEscribirW3(l, sismo: false);
        var (_, r) = MurosCompararConElMotor(l, "W3 gravitacional");
        CasiRel("W3, a mano: αc = 0.80 − 0.27(1.8 − 1.5)/0.5 = 0.638", Num(l, "mc_ac0"), 0.638, 1e-9);
        Casi("W3, a mano: espesor mínimo 10 cm en dos niveles (6.5.3.2.1)", Num(l, "mc_tmin"), 10, 1e-12);
        Igual("W3: con Vu ≤ el umbral rige la tabla 6.5.6.1", Txt(l, "mc_rama"), "TABLA 6.5.6.1");
        Casi("W3: ρt mínima 0.0020 (tabla 6.5.6.1)", Num(l, "mc_rtmin"), 0.0020, 1e-12);

        var s = Calculo(LibroMuros);
        MurosEscribirW3(s, sismo: true);
        var (_, rs) = MurosCompararConElMotor(s, "W3 con sismo");
        CasiRel("W3 con sismo, a mano: tope 2√f'c·Acv = 2·15.811388·3 750 = 118.585 t", Num(s, "mc_tope"), 118.585412, 1e-6);
        Igual("W3 con sismo: criterio por esfuerzos", Txt(s, "mc_metodo"), "ESFUERZOS");
        CasiRel("W3 con sismo, a mano: σ = 13.333 + 38.4 = 51.733 kg/cm²", Num(s, "mc_sigp"), 51.7333, 1e-5);
        CasiRel("W3 con sismo: c(50 t) = 27.412 cm", Num(s, "mc_cp"), 27.4121, 1e-4);
        Check("W3 con sismo: la hoja dice NO CUMPLE en el tope, en las capas y en el borde, como el motor",
            Num(s, "mc_dvmax") > 0 && MurosCombinacion(s, 0, "kdt") > 1 && Txt(s, "mc_dosc") == "SI" && Num(s, "mc_reqp") == 1
            && !MurosRevision(rs, "Tope de la sección").Cumple && !MurosRevision(rs, "Capas de refuerzo").Cumple
            && !MurosRevision(rs, "Longitud del elemento de borde, extremo +x").Cumple);
    }

    [Seccion(25, "Muros de concreto armado: momento fuera del plano, ductilidad alta con Ωv = Mpr/Mu y FR de 3.8.2.8.1")]
    private static void MurosBiaxial()
    {
        // El ejemplo con más momento fuera del plano: la D/C sube y la combinación deja de cumplir.
        var l = Calculo(LibroMuros);
        MurosFila(l, 1, new CombinacionDeMuro("biaxial", true, 192, 66, 64, 455, 60));
        MurosFila(l, 2, new CombinacionDeMuro("biaxial 2", true, 150, 30, 30, 200, 25));
        MurosFila(l, 3, new CombinacionDeMuro("biaxial 3", true, 600, 10, 10, 50, 12));
        MurosFila(l, 4, new CombinacionDeMuro("biaxial 4", true, -40, 10, 10, 120, 3));
        var (_, r) = MurosCompararConElMotor(l, "biaxial");
        Check("biaxial: 60 t·m fuera del plano no cabe (D/C > 1, NO CUMPLE en la hoja y en el motor)",
            MurosCombinacion(l, 1, "kdc") > 1 && MurosTexto(l, 1, "kest") == "NO CUMPLE" && r.Flexocompresion[1].Relacion > 1);
        Check("biaxial: la D/C con los dos momentos es mayor que la de solo el momento en el plano",
            MurosCombinacion(l, 1, "kdc") > MurosCombinacion(l, 1, "kdcp"));

        // Ductilidad alta con Ωv = Mpr/Mu de cada combinación y un muro bajo (Hmsc/Lm < 2: FR de 3.8.2.8.1).
        var a = Calculo(LibroMuros);
        Escribir(a, "mc_duc", "ALTA");
        Escribir(a, "mc_ompr", "SI");
        var (_, ra) = MurosCompararConElMotor(a, "alta con Mpr");
        Check("alta con Mpr: Ωv sale de Mpr/Mu", Num(a, "mc_conmpr") == 1 && ra.Amplificaciones[DireccionDelMuro.X].ConMpr);
        var b = Calculo(LibroMuros);
        Escribir(b, "mc_duc", "ALTA");
        Escribir(b, "mc_Hm", 6.0);
        Escribir(b, "mc_Hn", 6.0);
        MurosFila(b, 1, new CombinacionDeMuro("bajo +SX", true, 150, 150, 150, 200, 0));
        var (_, rb) = MurosCompararConElMotor(b, "alta, muro bajo");
        Casi("alta, muro bajo: FR = 0.60 (Vn < Vu·Mn/Mu con Ωv < 1.5)", Num(b, "mc_FRv"), rb.FactoresDeCortante[DireccionDelMuro.X], 1e-12);
    }

    [Seccion(26, "Muros de concreto armado: casos raros sin error (sin combinaciones, tensión, sin sismo, momentos nulos)")]
    private static void MurosCasosRaros()
    {
        var l = Calculo(LibroMuros);
        for (var i = 0; i < NCOMBMuros; i++)
        {
            MurosFila(l, i, null);
        }

        MurosSinErrores(l, "sin combinaciones");
        Casi("sin combinaciones: D/C = 0", Num(l, "mc_dcmax"), 0, 0);
        Igual("sin combinaciones: el resumen lo dice", Txt(l, "mc_estado"), "CUMPLE");

        var t = Calculo(LibroMuros);
        MurosFila(t, 0, new CombinacionDeMuro("tensión pura", false, -150, 0, null, 0, 0));
        MurosFila(t, 1, new CombinacionDeMuro("compresión pura", false, 900, 0, null, 0, 0));
        MurosFila(t, 2, new CombinacionDeMuro("solo fuera del plano", true, 100, 5, null, 0, 8));
        MurosFila(t, 3, new CombinacionDeMuro("nada", true, 0, 0, null, 0, 0));
        MurosFila(t, 4, new CombinacionDeMuro("tensión con momento", true, -80, 20, null, 150, 2));
        for (var i = 5; i < NCOMBMuros; i++)
        {
            MurosFila(t, i, null);
        }

        MurosSinErrores(t, "tensión y compresión puras");
        MurosCompararConElMotor(t, "casos raros");

        var s = Calculo(LibroMuros);
        for (var i = 0; i < NCOMBMuros; i++)
        {
            MurosFila(s, i, i == 0 ? new CombinacionDeMuro("1.3CM+1.5CV", false, 236, 2, null, 9.5, 0.8) : null);
        }

        MurosSinErrores(s, "sin sismo");
        MurosCompararConElMotor(s, "sin sismo");
    }

    [Seccion(27, "Muros de concreto armado: viga de acoplamiento (8.7.8) contra el motor")]
    private static void MurosVigaDeAcoplamiento()
    {
        // El ejemplo: 25 × 100, Ln = 150 (Ln/h = 1.5 < 2) y Vu = 60 t ≥ 1.1√f'c·Acm = 43.48 t: diagonales (8.7.8.2).
        // A mano: α = atan((100 − 24)/150) = 26.870°, sen α = 0.451955; Avd = 4·5.067075 = 20.2683 cm²;
        // VR = 2·0.85·20.2683·4 200·0.451955 = 65 406.4 kg < tope 0.85·2.65·15.811388·2 500 = 89 037.9 kg.
        var l = Calculo(LibroMuros);
        MurosCompararViga(l, "viga del ejemplo");
        CasiRel("viga, a mano: VR = 2FR·Avd·fy·sen α = 65.406 t", Num(l, "mc_vaVR"), 65.4064, 1e-5);
        Igual("viga del ejemplo: cumple", Txt(l, "mc_vaestado"), "CUMPLE");

        // VA-1 de tools/prueba-diseno/Muros.cs (sección 47): 30 × 100, f'c = 300, Vu = 110 t, 8#8 por grupo
        // con y = 15: VR = el tope 117.043 t; Ash 2.2733 y 9.5065 cm²; separación 15 cm; 1.25Ld = 145.26 cm.
        var v = Calculo(LibroMuros);
        foreach (var (n, x) in new (string, object)[]
                 {
                     ("mc_vaLn", 150.0), ("mc_vah", 100.0), ("mc_vabw", 30.0), ("mc_vafc", 300.0), ("mc_vafy", 4200.0), ("mc_vaVu", 110.0),
                     ("mc_vaarm", "DIAGONAL EN TODA LA SECCIÓN"), ("mc_vavd", "#8"), ("mc_vand", 8.0), ("mc_vald", 2.0), ("mc_vay", 15.0),
                     ("mc_vave", "#4"), ("mc_vas", 10.0), ("mc_varp", 4.0), ("mc_vara", 8.0), ("mc_vasr", 13.0), ("mc_varec", 4.0)
                 })
        {
            Escribir(v, n, x);
        }

        var r = MurosCompararViga(v, "VA-1");
        CasiRel("VA-1, a mano: VR = tope 117.043 t", Num(v, "mc_vaVR"), 117.043333, 1e-6);
        CasiRel("VA-1, a mano: Ash vertical requerida 2.2733 cm²", Num(v, "mc_vak") * 10 * 22, 2.2732919, 1e-6);
        CasiRel("VA-1, a mano: 1.25Ld = 145.26 cm", Num(v, "mc_valdd"), 145.2635, 1e-5);
        Check("VA-1 cumple", r.Cumple && Txt(v, "mc_vaestado") == "CUMPLE");

        Escribir(v, "mc_vaVu", 120.0);
        Check("VA-1 con 120 t no cumple (el tope rige)", !MurosCompararViga(v, "VA-1 con 120 t").Cumple && Txt(v, "mc_vaestado") == "NO CUMPLE");
        Escribir(v, "mc_vaarm", "CONVENCIONAL");
        Check("VA-1 armada como viga: falta la diagonal (8.7.8.2)", !MurosCompararViga(v, "VA-1 convencional").Cumple);
        Escribir(v, "mc_vaarm", "DIAGONAL POR GRUPO");
        foreach (var (n, x) in new (string, object)[] { ("mc_vaVu", 100.0), ("mc_vabc1", 15.0), ("mc_vabc2", 12.0), ("mc_vaap", 0.72), ("mc_vasp", 15.0), ("mc_vasr", 20.0) })
        {
            Escribir(v, n, x);
        }

        MurosCompararViga(v, "VA-1 confinada por grupo");
        Escribir(v, "mc_vaLn", 500.0);
        MurosCompararViga(v, "VA-1 con Ln/h = 5 (8.7.8.1)");
    }

    /// <summary>La misma viga en el motor: el estado y cada revisión que tiene su renglón.</summary>
    private static ResultadoDeVigaDeAcoplamiento MurosCompararViga(LibroCalculo l, string caso)
    {
        var refuerzo = Txt(l, "mc_vaarm") switch
        {
            "CONVENCIONAL" => RefuerzoDeAcoplamiento.Convencional,
            "DIAGONAL POR GRUPO" => RefuerzoDeAcoplamiento.DiagonalConfinadoPorGrupo,
            _ => RefuerzoDeAcoplamiento.DiagonalConfinadoEnToda
        };
        var viga = new VigaDeAcoplamiento
        {
            Nombre = "viga",
            ClaroLibre = Num(l, "mc_vaLn"),
            Peralte = Num(l, "mc_vah"),
            Ancho = Num(l, "mc_vabw"),
            Concreto = new MaterialConcreto(Num(l, "mc_vafc")),
            Acero = new MaterialAcero(Num(l, "mc_vafy")),
            Vu = Num(l, "mc_vaVu") * 1000,
            Refuerzo = refuerzo,
            VarillaDiagonal = MurosVarilla(l, "mc_vavd"),
            BarrasPorGrupo = (int)Num(l, "mc_vand"),
            LechosPorGrupo = (int)Num(l, "mc_vald"),
            CentroideDelGrupo = Num(l, "mc_vay"),
            Estribo = MurosVarilla(l, "mc_vave"),
            Separacion = Num(l, "mc_vas"),
            RamasParalelasAlPeralte = (int)Num(l, "mc_varp"),
            RamasParalelasAlAncho = (int)Num(l, "mc_vara"),
            SeparacionEntreRamas = Num(l, "mc_vasr"),
            AnchoDelGrupo = Num(l, "mc_vabc1"),
            AltoDelGrupo = Num(l, "mc_vabc2"),
            AreaPerimetral = Num(l, "mc_vaap"),
            SeparacionPerimetral = Num(l, "mc_vasp"),
            Recubrimiento = Num(l, "mc_varec")
        };
        var r = VigasDeAcoplamiento.Revisar(viga);
        var c = caso + ": ";
        MurosSinErrores(l, caso);
        Igual(c + "inciso que rige", Txt(l, "mc_vaclas"), r.Clasificacion);

        if (refuerzo != RefuerzoDeAcoplamiento.Convencional)
        {
            CasiRel(c + "VR con diagonales", Num(l, "mc_vaVR") * 1000, r.VR, 1e-9);
            CasiRel(c + "1.25Ld", Num(l, "mc_valdd"), r.DesarrolloDeDiagonales, 1e-9);
            var a1 = MurosRevision(r, "Ash en la primera dirección");
            var a2 = MurosRevision(r, "Ash en la segunda dirección");
            CasiRel(c + "Ash requerida en la primera dirección", Num(l, "mc_vak") * Num(l, "mc_vas") * Num(l, "mc_vabca"), a1.Limite, 1e-9);
            CasiRel(c + "Ash requerida en la segunda dirección", Num(l, "mc_vak") * Num(l, "mc_vas") * Num(l, "mc_vabcb"), a2.Limite, 1e-9);
        }

        Igual(c + "estado igual al del motor", Txt(l, "mc_vaestado") == "CUMPLE", r.Cumple);

        if (Txt(l, "mc_vaestado") == "CUMPLE" != r.Cumple)
        {
            Console.WriteLine("      el motor: " + string.Join("; ", r.Fallas.Select(f => f.ToString())));
        }

        return r;
    }

    [Seccion(28, "Muros de concreto armado: otras ramas (sistema dual, orillas sin borde especial, Grado 56, grapas, Lb < t)")]
    private static void MurosOtrasRamas()
    {
        // Baja en un sistema dual: no se piden elementos de borde; la orilla va con estribos, hx ≤ 50 y la tabla 6.5.3.4.
        var d = Calculo(LibroMuros);
        Escribir(d, "mc_duc", "BAJA");
        Escribir(d, "mc_dual", "SI");
        MurosCompararConElMotor(d, "baja dual");
        Igual("baja dual: no se requieren", Txt(d, "mc_metodo"), "NO SE REQUIEREN");

        // Media con poca carga: c chica, el borde no se requiere y la orilla (ρ > 28/fy) va con estribos (8.7.7.5.b).
        var o = Calculo(LibroMuros);
        Escribir(o, "mc_delta", 0.5);
        for (var i = 0; i < NCOMBMuros; i++)
        {
            MurosFila(o, i, i switch
            {
                0 => new CombinacionDeMuro("+SX", true, 40, 30, 30, 250, 1),
                1 => new CombinacionDeMuro("-SX", true, 38, -30, -30, -250, -1),
                2 => new CombinacionDeMuro("grav", false, 60, 1, null, 5, 0),
                _ => null
            });
        }

        MurosCompararConElMotor(o, "orillas sin borde especial");
        Check("orillas: ningún extremo requiere elemento de borde", Num(o, "mc_reqp") == 0 && Num(o, "mc_reqn") == 0);

        // Alta, Grado 56, f'c = 400 (β1 = 0.764), elementos de borde de 5 columnas × 3 filas con una grapa en
        // el espesor y una a lo largo (hx con grapas, filas intermedias).
        var g = Calculo(LibroMuros);
        foreach (var (n, v) in new (string, object)[]
                 {
                     ("mc_duc", "ALTA"), ("mc_fc", 400.0), ("mc_fy", 5600.0), ("mc_t", 30.0), ("mc_Lb", 60.0), ("mc_nx", 5.0), ("mc_ny", 3.0),
                     ("mc_ke", 1.0), ("mc_gc", 2.0), ("mc_gl", 1.0), ("mc_se", 6.0), ("mc_vb", "#8"), ("mc_ve", "#4")
                 })
        {
            Escribir(g, n, v);
        }

        MurosCompararConElMotor(g, "alta Grado 56 con grapas");
        Casi("Grado 56: εty = fy/Es = 0.0028", Num(g, "mc_ety"), 0.0028, 1e-15);

        // Elemento de borde más corto que el espesor (Lb < t: el lado mayor es el espesor) y malla de una capa.
        var c = Calculo(LibroMuros);
        foreach (var (n, v) in new (string, object)[] { ("mc_t", 35.0), ("mc_Lb", 30.0), ("mc_nx", 2.0), ("mc_ny", 3.0), ("mc_capas", 1.0), ("mc_gl", 1.0) })
        {
            Escribir(c, n, v);
        }

        MurosCompararConElMotor(c, "Lb < t y una capa");
    }

    private const int NCOMBMuros = 24;

    // ---------------------------------------------------------------- los juegos de datos

    private static void MurosEscribirW1(LibroCalculo l, bool conBordes, double vSismo = 58)
    {
        foreach (var (n, v) in new (string, object)[]
                 {
                     ("mc_Lw", 300.0), ("mc_t", 20.0), ("mc_Hm", 15.0), ("mc_H", 2.7), ("mc_niv", 5.0), ("mc_Hn", 15.0), ("mc_rec", 3.0),
                     ("mc_fc", 300.0), ("mc_fy", 4200.0), ("mc_vv", "#4"), ("mc_sv", 20.0), ("mc_vh", "#4"), ("mc_sh", 20.0), ("mc_capas", 2.0),
                     ("mc_be", conBordes ? "SI" : "NO"), ("mc_Lb", 42.0), ("mc_vb", "#6"), ("mc_nx", 4.0), ("mc_ny", 2.0), ("mc_ve", "#3"),
                     ("mc_se", 5.0), ("mc_ke", 2.0), ("mc_gc", 0.0), ("mc_gl", 0.0), ("mc_duc", "ALTA"), ("mc_delta", 2.0), ("mc_Q", 4.0),
                     ("mc_Rp", 2.0), ("mc_junta", "RUGOSA"), ("mc_Nu", 99.0)
                 })
        {
            Escribir(l, n, v);
        }

        MurosFila(l, 0, new CombinacionDeMuro("+SX", true, 150, vSismo + 2, vSismo, 400, 0));
        MurosFila(l, 1, new CombinacionDeMuro("-SX", true, 150, -(vSismo + 2), -vSismo, -400, 0));
        MurosFila(l, 2, new CombinacionDeMuro("0.9CM+SX", true, 120, 58, 58, 390, 0));
        MurosFila(l, 3, new CombinacionDeMuro("1.3CM+1.5CV", false, 200, 2, null, 10, 0));

        for (var i = 4; i < NCOMBMuros; i++)
        {
            MurosFila(l, i, null);
        }
    }

    private static void MurosEscribirW3(LibroCalculo l, bool sismo)
    {
        foreach (var (n, v) in new (string, object)[]
                 {
                     ("mc_Lw", 250.0), ("mc_t", 15.0), ("mc_Hm", 4.5), ("mc_H", 2.8), ("mc_niv", 2.0), ("mc_Hn", 0.0), ("mc_rec", 3.0),
                     ("mc_fc", 250.0), ("mc_fy", 4200.0), ("mc_vv", "#3"), ("mc_sv", 25.0), ("mc_vh", "#3"), ("mc_sh", 25.0), ("mc_capas", 1.0),
                     ("mc_be", "NO"), ("mc_duc", "BAJA"), ("mc_delta", 0.0), ("mc_Q", 0.0), ("mc_Rp", 0.0), ("mc_junta", "LISA"), ("mc_Nu", 0.0)
                 })
        {
            Escribir(l, n, v);
        }

        if (sismo)
        {
            MurosFila(l, 0, new CombinacionDeMuro("+SX", true, 50, 130, null, 60, 0));
            MurosFila(l, 1, new CombinacionDeMuro("-SX", true, 50, -130, null, -60, 0));
        }
        else
        {
            // Con una tensión cerca de la tensión pura y momento fuera del plano: el rayo corta el último
            // tramo de la poligonal (entre la carga 40 y la tensión pura) y la bisección lo cierra.
            MurosFila(l, 0, new CombinacionDeMuro("grav", false, 50, 3, null, 5, 0));
            MurosFila(l, 1, new CombinacionDeMuro("tensión", false, -14, 1, null, 2.0, 0.2));
        }

        for (var i = 2; i < NCOMBMuros; i++)
        {
            MurosFila(l, i, null);
        }
    }

    /// <summary>Escribe (o borra, con null) el renglón i de COMBINACIONES.</summary>
    private static void MurosFila(LibroCalculo l, int i, CombinacionDeMuro? c)
    {
        var f = 6 + i;
        string T(double? v) => v is double d ? d.ToString("R", CultureInfo.InvariantCulture) : string.Empty;
        var valores = c is null
            ? new[] { "", "", "", "", "", "", "" }
            : new[] { c.Nombre, c.Sismo ? "SI" : "NO", T(c.Pu), T(c.Vu), T(c.VuSismo), T(c.M3), T(c.M2) };

        for (var j = 0; j < valores.Length; j++)
        {
            if (!l.Escribir("COMBINACIONES", f, 3 + j, valores[j], out var e))
            {
                throw new InvalidOperationException($"No se pudo escribir en COMBINACIONES ({f}, {3 + j}): {e}");
            }
        }
    }

    // ---------------------------------------------------------------- lectura

    private static readonly string[] MurosColumnas =
        { "", "kn", "ks", "kp", "kv", "kvs", "km3", "km2", "kdcp", "kdc", "kve", "kvr", "kdv", "kdt", "kdf", "kest" };

    private static double MurosCombinacion(LibroCalculo l, int i, string col) =>
        l.Valor("COMBINACIONES", 6 + i, 2 + Array.IndexOf(MurosColumnas, col)) is double d ? d : double.NaN;

    private static string MurosTexto(LibroCalculo l, int i, string col) =>
        Convert.ToString(l.Valor("COMBINACIONES", 6 + i, 2 + Array.IndexOf(MurosColumnas, col)), CultureInfo.InvariantCulture) ?? string.Empty;

    private static Revision MurosRevision(ResultadoDeRevision r, string concepto) =>
        r.Revisiones.FirstOrDefault(x => x.Concepto.Contains(concepto, StringComparison.Ordinal))
        ?? throw new InvalidOperationException($"el motor no tiene la revisión «{concepto}»");

    private static void MurosSinErrores(LibroCalculo l, string caso)
    {
        foreach (var hoja in new[] { "MURO", "COMBINACIONES", "DIAGRAMA", "VIGA DE ACOPLAMIENTO" })
        {
            var errores = l.ValoresDeFormulas(hoja).Where(kv => kv.Value is ErrorExcel e && e.Texto != "#N/A")
                .Select(kv => $"{LibroConFormato.NombreColumna(kv.Key.Columna)}{kv.Key.Fila} {((ErrorExcel)kv.Value!).Texto}").ToList();
            Check($"{caso}: ninguna fórmula de {hoja} da error", errores.Count == 0, string.Join(", ", errores.Take(8)));
        }
    }

    // ---------------------------------------------------------------- el mismo muro en el motor

    private static VarillaCorrugada MurosVarilla(LibroCalculo l, string nombre) =>
        CatalogoVarillas.Por(Txt(l, nombre)) ?? throw new InvalidOperationException($"{nombre} no es una varilla: {Txt(l, nombre)}");

    /// <summary>Arma el muro del motor con los datos que tiene escritos el libro y lo revisa.</summary>
    private static (MuroDeConcreto Muro, ResultadoDeMuroDeConcreto R) MurosDelMotor(LibroCalculo l)
    {
        bool Si(string n) => Txt(l, n) == "SI";
        var malla = new MallaDePano(MurosVarilla(l, "mc_vv"), Num(l, "mc_sv"), MurosVarilla(l, "mc_vh"), Num(l, "mc_sh"), (int)Num(l, "mc_capas"))
        {
            HorizontalesConGancho = Si("mc_gancho"),
            ConGrapas = Si("mc_grapas"),
            SeparacionDeGrapas = Num(l, "mc_sgr")
        };
        var borde = Si("mc_be")
            ? new PlantillaDeBorde(Num(l, "mc_Lb"), MurosVarilla(l, "mc_vb"), (int)Num(l, "mc_nx"), (int)Num(l, "mc_ny"))
            {
                Estribo = MurosVarilla(l, "mc_ve"),
                Separacion = Num(l, "mc_se"),
                EstribosCerrados = (int)Num(l, "mc_ke"),
                GrapasEnElEspesor = (int)Num(l, "mc_gc"),
                GrapasAlLargo = (int)Num(l, "mc_gl")
            }
            : null;
        var seccion = SeccionesDeMuro.Rectangular(Num(l, "mc_Lw"), Num(l, "mc_t"), malla, new MaterialConcreto(Num(l, "mc_fc")),
            new MaterialAcero(Num(l, "mc_fy")), borde, Num(l, "mc_rec"));
        var fuerzas = new List<FuerzasDeMuro>();

        for (var i = 0; i < NCOMBMuros; i++)
        {
            var nombre = MurosTexto(l, i, "kn");

            if (nombre.Length == 0)
            {
                continue;
            }

            double V(string c) => l.Valor("COMBINACIONES", 6 + i, 2 + Array.IndexOf(MurosColumnas, c)) is double d ? d : 0.0;
            var vs = l.Valor("COMBINACIONES", 6 + i, 2 + Array.IndexOf(MurosColumnas, "kvs")) is double x ? x : (double?)null;
            fuerzas.Add(new FuerzasDeMuro
            {
                Combinacion = nombre,
                ConSismo = MurosTexto(l, i, "ks") == "SI",
                Altura = 0,
                Ubicacion = UbicacionEnElTramo.Inferior,
                P = V("kp") * 1000,
                V2 = V("kv") * 1000,
                M3 = V("km3") * 100_000,
                M2 = V("km2") * 100_000,
                V2Sismo = vs is double s ? s * 1000 : null,
                CompresionPermanente = Num(l, "mc_Nu") * 1000
            });
        }

        var duc = Txt(l, "mc_duc") switch { "ALTA" => Ductilidad.Alta, "MEDIA" => Ductilidad.Media, _ => Ductilidad.Baja };
        var muro = MuroDeConcreto.DeUnTramo(seccion, Num(l, "mc_Hm") * 100, duc, fuerzas, "muro") with
        {
            AlturaLibre = Num(l, "mc_H") * 100,
            Niveles = (int)Num(l, "mc_niv"),
            AlturaDelEdificio = Num(l, "mc_Hn") * 100,
            MuroDeCarga = Si("mc_carga"),
            SistemaDual = Si("mc_dual"),
            ContinuoDesdeLaBase = Si("mc_cont"),
            UnaSeccionCritica = Si("mc_unasc"),
            AnalisisDePandeo = Si("mc_pandeo"),
            DesplazamientoX = Num(l, "mc_delta") > 0 ? Num(l, "mc_delta") : null,
            Q = Num(l, "mc_Q") > 0 ? Num(l, "mc_Q") : null,
            RPrima = Num(l, "mc_Rp") > 0 ? Num(l, "mc_Rp") : null,
            OmegaVConMpr = Si("mc_ompr"),
            Juntas = Txt(l, "mc_junta") switch { "MONOLITICA" => SuperficieDeJunta.Monolitica, "RUGOSA" => SuperficieDeJunta.Rugosa, _ => SuperficieDeJunta.Lisa },
            ConcretoDelPiso = Num(l, "mc_fcpiso"),
            AlturaDeLaSeccionCritica = 0
        };
        return (muro, RevisionDeMurosDeConcreto.Revisar(muro));
    }

    /// <summary>Compara la hoja con el motor, renglón por renglón; devuelve el muro y el resultado del motor.</summary>
    private static (MuroDeConcreto Muro, ResultadoDeMuroDeConcreto R) MurosCompararConElMotor(LibroCalculo l, string caso)
    {
        MurosSinErrores(l, caso);
        var (muro, r) = MurosDelMotor(l);
        var s = muro.Tramos[0].Seccion;
        var sup = s.Armada.Superficie();
        var c = $"{caso}: ";

        // La sección.
        Igual(c + "barras verticales", (int)Num(l, "mc_nbar"), s.Barras.Count);
        CasiRel(c + "Ast", Num(l, "mc_Ast"), s.Ast, 1e-9);
        var hoja = Enumerable.Range(0, 2 * 120 + 16)
            .Select(k => (X: MurosNum(l, "_ARMADO", 5 + k, 8), Y: MurosNum(l, "_ARMADO", 5 + k, 9), D: MurosNum(l, "_ARMADO", 5 + k, 10)))
            .Where(b => b.D > 0).Select(b => (b.X - (Num(l, "mc_Lw") / 2), b.Y - (Num(l, "mc_t") / 2))).OrderBy(b => b.Item1).ThenBy(b => b.Item2).ToList();
        var motor = s.Barras.Select(b => (b.Barra.X, b.Barra.Y)).OrderBy(b => b.X).ThenBy(b => b.Y).ToList();
        Check(c + "cada varilla en el mismo lugar que en el motor (±1e-9 cm)",
            hoja.Count == motor.Count && hoja.Zip(motor).All(p => Math.Abs(p.First.Item1 - p.Second.X) < 1e-9 && Math.Abs(p.First.Item2 - p.Second.Y) < 1e-9),
            $"hoja {hoja.Count}, motor {motor.Count}");

        // El diagrama y la flexocompresión.
        CasiRel(c + "P0", Num(l, "mc_P0") * 1000, s.Armada.P0, 1e-9);
        CasiRel(c + "tope de compresión PR,máx (5.3.2.1)", Num(l, "mc_PRmax") * 1000, sup.PRMaxima, 1e-6);
        CasiRel(c + "tensión pura de diseño", Num(l, "mc_PRT") * 1000, sup.PRTension, 1e-9);
        var m0 = sup.Meridianos[0].Puntos;
        var balanceado = m0.First(p => Math.Abs(p.Et - s.Acero.Ety) < 1e-12);
        var fila = Enumerable.Range(0, 78).First(k => Math.Abs(MurosNum(l, "DIAGRAMA", 6 + k, 4) - s.Acero.Ety) < 1e-12);
        CasiRel(c + "diagrama en el plano, punto balanceado: Pn", MurosNum(l, "DIAGRAMA", 6 + fila, 6) * 1000, balanceado.Pn, 1e-9);
        CasiRel(c + "diagrama en el plano, punto balanceado: Mn", MurosNum(l, "DIAGRAMA", 6 + fila, 7) * 100_000, balanceado.Mny, 1e-9);
        CasiRel(c + "diagrama en el plano, punto balanceado: PR con tope", MurosNum(l, "DIAGRAMA", 6 + fila, 9) * 1000, balanceado.PR, 1e-6);

        for (var i = 0; i < r.Flexocompresion.Count; i++)
        {
            var d = r.Flexocompresion[i];
            var dc = MurosCombinacion(l, i, "kdc");
            var tol = Math.Abs(d.M2) > 1e-9 ? 5e-4 : 1e-6;
            CasiRel(c + $"«{d.Combinacion}»: D/C de flexocompresión ({(Math.Abs(d.M2) > 1e-9 ? "con Mu fuera del plano" : "en el plano")})", dc, d.Relacion, tol);
            var enPlano = sup.RelacionRadial(d.Pu, 0, d.M3);
            CasiRel(c + $"«{d.Combinacion}»: D/C con solo Mu en el plano", MurosCombinacion(l, i, "kdcp"), enPlano, 1e-6);
        }

        // El cortante en el plano y la fricción.
        var amp = r.Amplificaciones[DireccionDelMuro.X];
        CasiRel(c + "Ωv", Num(l, "mc_OmV"), amp.OmegaV, 1e-3);
        CasiRel(c + "ωv", Num(l, "mc_wv"), amp.OmegaMinusculaV, 1e-9);
        Casi(c + "FR de cortante", Num(l, "mc_FRv"), r.FactoresDeCortante[DireccionDelMuro.X], 1e-12);
        var cortes = r.Cortantes.Where(x => x.Direccion == DireccionDelMuro.X).ToList();

        for (var i = 0; i < cortes.Count; i++)
        {
            var k = cortes[i];
            var tolV = amp.ConMpr ? 1e-3 : 1e-9;
            CasiRel(c + $"«{k.Combinacion}»: Ve", MurosCombinacion(l, i, "kve") * 1000, k.Ve, tolV);
            CasiRel(c + $"«{k.Combinacion}»: VR", MurosCombinacion(l, i, "kvr") * 1000, k.Resistencia.VR, 1e-9);
            CasiRel(c + $"«{k.Combinacion}»: tope de la sección", Num(l, "mc_tope") * 1000, k.LimiteDeLaSeccion, 1e-9);
        }

        for (var i = 0; i < r.Juntas.Count; i++)
        {
            CasiRel(c + $"«{r.Juntas[i].Combinacion}»: VR por fricción", Num(l, "mc_VRf") * 1000, r.Juntas[i].VR, 1e-9);
        }

        // Los límites de la malla.
        if (r.Mallas.Count > 0 && fuerzasHay(muro))
        {
            var m = r.Mallas[0];
            // El motor guarda en RhoLMinima la de 6.5.6.2 ya con ρl ≥ ρt de 8.7.5.3 (alta con Hm/Lm ≤ 2);
            // la hoja la revisa en su propio renglón.
            var con8753 = Txt(l, "mc_duc") == "ALTA" && Num(l, "mc_HmLm") <= 2 ? Math.Max(Num(l, "mc_rlmin"), Num(l, "mc_rt")) : Num(l, "mc_rlmin");
            CasiRel(c + "ρl mínima", con8753, m.RhoLMinima, 1e-9);
            CasiRel(c + "ρt mínima", Num(l, "mc_rtmin"), m.RhoTMinima, 1e-9);
            CasiRel(c + "separación máxima de las verticales", Num(l, "mc_svmax"), m.SeparacionVerticalMaxima, 1e-9);
            CasiRel(c + "separación máxima de las horizontales", Num(l, "mc_shmax"), m.SeparacionHorizontalMaxima, 1e-9);
            Igual(c + "dos capas", Txt(l, "mc_dosc") == "SI", m.DosCapas);
        }

        // Los elementos de borde.
        foreach (var (sentido, sufijo) in new[] { (1, "p"), (-1, "n") })
        {
            var b = r.Bordes.FirstOrDefault(x => x.Direccion == DireccionDelMuro.X && x.Sentido == sentido);

            if (b is null)
            {
                continue;
            }

            var e = sentido > 0 ? "+x" : "−x";
            Igual(c + $"extremo {e}: criterio", Txt(l, "mc_metodo"), b.Metodo switch
            {
                MetodoDeBordes.Desplazamientos => "DESPLAZAMIENTOS",
                MetodoDeBordes.Esfuerzos => "ESFUERZOS",
                _ => "NO SE REQUIEREN"
            });
            CasiRel(c + $"extremo {e}: profundidad del eje neutro c", Num(l, "mc_c" + sufijo), b.C, 1e-6);
            Igual(c + $"extremo {e}: ¿se requiere elemento de borde?", Num(l, "mc_req" + sufijo) == 1, b.Requerido);
            CasiRel(c + $"extremo {e}: longitud requerida", Num(l, "mc_lreq" + sufijo), b.LongitudRequerida, 1e-6);
            CasiRel(c + $"extremo {e}: longitud confinada", Num(l, "mc_lprov"), b.ProfundidadConfinada, 1e-9);

            if (b.Metodo == MetodoDeBordes.Desplazamientos)
            {
                CasiRel(c + $"extremo {e}: c límite", Num(l, "mc_clim"), b.CLimite, 1e-9);
            }

            if (b.Metodo == MetodoDeBordes.Esfuerzos && muro.Fuerzas.Any(f => f.ConSismo))
            {
                CasiRel(c + $"extremo {e}: esfuerzo en la fibra extrema", Num(l, sentido > 0 ? "mc_sigp" : "mc_sign"), b.Esfuerzo, 1e-9);
            }
        }

        // Las revisiones del motor que tienen su renglón en la hoja, con su límite.
        // Con Ωv = Mpr/Mu, Ve (y lo que depende de él, como δc) lleva el 0.1 % de la interpolación de Mpr.
        var tolL = amp.ConMpr ? 1e-3 : 1e-6;

        void Limite(string concepto, string nombre, double factor = 1.0, bool valor = false)
        {
            var x = r.Revisiones.FirstOrDefault(v => v.Concepto.StartsWith(concepto, StringComparison.Ordinal));

            if (x is not null)
            {
                CasiRel(c + $"«{concepto}»: {(valor ? "valor" : "límite")} del motor", Num(l, nombre) * factor, valor ? x.Valor : x.Limite, tolL);
            }
        }

        Limite("Espesor del muro", "mc_tmin");
        Limite("L/t del paño", "mc_ltmax");
        if (Num(l, "mc_reqp") == 1)
        {
            Limite("Separación de estribos, elemento «B2»", "mc_sesp");
        }

        Limite("hx del elemento de borde, elemento «B2»", "mc_hx", valor: true);
        Limite("Ash de las ramas paralelas al lado menor, elemento «B2»", "mc_rcor", Num(l, "mc_ae"), valor: true);
        Limite("Anclaje de las horizontales del paño «muro» en el núcleo, elemento «B2»", "mc_ldh");
        Limite("Capacidad de distorsión δc/Hmsc ≥ 1.5δu/Hmsc, extremo +x", "mc_dch", valor: true);
        Limite("Cuantía en el extremo +x", "mc_rext", valor: true);
        Limite("Relación de aspecto de los estribos, elemento «B2»", "mc_haspecto", valor: true);

        // El estado de todo: la hoja dice NO CUMPLE donde el motor encuentra una falla.
        Igual(c + "estado global igual al del motor", Txt(l, "mc_estado") == "CUMPLE", r.Cumple);

        if (Txt(l, "mc_estado") == "CUMPLE" != r.Cumple)
        {
            Console.WriteLine("      el motor: " + string.Join("; ", r.Fallas.Select(f => f.ToString())));
        }

        return (muro, r);

        static bool fuerzasHay(MuroDeConcreto m) => m.Fuerzas.Count > 0;
    }

    private static double MurosNum(LibroCalculo l, string hoja, int fila, int columna) => l.Valor(hoja, fila, columna) is double d ? d : double.NaN;
}
