using System.Globalization;
using CadLink.Diseno;
using CadLink.Diseno.Concreto;
using CadLink.Diseno.Concreto.Losas;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;

namespace CadLink.Pruebas.HojasNtc;

// ============================================================================
//  LOSA EN DOS DIRECCIONES - NTC 2023.xlsx CONTRA EL MOTOR (DisenoDeLosaPerimetral.Revisar)
//
//  Cada juego de datos se escribe en el libro por sus nombres definidos («ld_a1», «ld_var_ls») y se
//  arma el mismo tablero para el motor (TableroPerimetral con su ArmadoDeLosaPerimetral). Se comparan
//  los claros de cálculo, las cargas, el tipo de tablero, los coeficientes interpolados, los momentos
//  de la tabla y los de diseño (con los vecinos), los peraltes y el MR de cada sección, las franjas de
//  columna, las esquinas, el cortante, el espesor mínimo y la flecha; y cada revisión de la hoja con la
//  del motor que le toca, por su concepto: el mismo estado (o N/A si el motor no la hace) y la misma
//  D/C (su Indice). Unidades: la hoja da t·m/m y t/m; el motor, kg-cm/m y kg/m (×100 000 y ×1 000).
//
//  Tolerancia: una parte en un millón en todo. La hoja hace las mismas cuentas que el motor, cerradas:
//  la flexión con el eje neutro de la ecuación de equilibrio (el motor lo busca por bisección con 100
//  pasos, que llega al último dígito), la sección agrietada y la Ie con las mismas fórmulas.
// ============================================================================

internal static partial class Programa
{
    private const string LibroLosaDosDirecciones = "LOSA EN DOS DIRECCIONES - NTC 2023.xlsx";

    private const string HojaLd = "LOSA EN DOS DIRECCIONES";

    /// <summary>Los cuatro bordes: la clave de la hoja, el del motor y su nombre.</summary>
    private static readonly (string Clave, BordeDeTablero Borde, string Nombre)[] LdBordes =
    {
        ("ls", BordeDeTablero.LargoSuperior, "largo superior"),
        ("li", BordeDeTablero.LargoInferior, "largo inferior"),
        ("ci", BordeDeTablero.CortoIzquierdo, "corto izquierdo"),
        ("cd", BordeDeTablero.CortoDerecho, "corto derecho")
    };

    /// <summary>Las secciones de flexión: la clave de la hoja y cómo empieza el «donde» del motor.</summary>
    private static readonly (string Clave, string Donde)[] LdSecciones =
    {
        ("ic", "positivo corto"), ("il", "positivo largo"), ("ls", "negativo en el borde largo superior"),
        ("li", "negativo en el borde largo inferior"), ("ci", "negativo en el borde corto izquierdo"), ("cd", "negativo en el borde corto derecho")
    };

    /// <summary>Las claves de los coeficientes de la hoja en el orden de MomentoDeTablero.</summary>
    private static readonly string[] LdCoeficientes = { "ncc", "ncl", "ndc", "ndl", "pc", "pl" };

    /// <summary>Los datos de un tablero como los escribe el usuario en la hoja (m, cm, t, kg/m², kg/cm²).</summary>
    private sealed record DatosLd
    {
        public double A1 { get; init; } = 5.00;
        public double A2 { get; init; } = 6.00;
        public double B { get; init; } = 25;
        public double H { get; init; } = 13;
        public string Mono { get; init; } = "SI";

        /// <summary>CONTINUO o DISCONTINUO por borde: «ls», «li», «ci», «cd».</summary>
        public Dictionary<string, string> Bordes { get; init; } = new()
        {
            ["ls"] = "CONTINUO", ["li"] = "DISCONTINUO", ["ci"] = "DISCONTINUO", ["cd"] = "CONTINUO"
        };

        public double Fc { get; init; } = 250;
        public string Clase { get; init; } = "CLASE 1";
        public string Agr { get; init; } = "CALIZO";
        public double Fy { get; init; } = 4200;
        public double Gc { get; init; } = 2400;
        public double R { get; init; } = 2.0;
        public string Exp { get; init; } = "A1";
        public double Cma { get; init; } = 150;
        public double Wm { get; init; } = 190;
        public double W { get; init; } = 80;
        public double Fcm { get; init; } = 1.3;
        public double Fcv { get; init; } = 1.5;

        /// <summary>Hasta tres muros: peso total en t (0 = no hay) y a qué lado es paralelo (CORTO o LARGO).</summary>
        public (double Peso, string Lado)[] Muros { get; init; } = { (0, "CORTO"), (0, "CORTO"), (0, "CORTO") };

        /// <summary>El vecino de cada borde: su negativo (t·m/m), su d (cm) y su a1 de cálculo (m); ceros = no se da.</summary>
        public Dictionary<string, (double M, double D, double A1)> Vecinos { get; init; } = new()
        {
            ["ls"] = (0, 0, 0), ["li"] = (0, 0, 0), ["ci"] = (0, 0, 0), ["cd"] = (0, 0, 0)
        };

        public double Afm { get; init; } = 2.5;
        public string Vbr { get; init; } = "SI";
        public string Esqr { get; init; } = "SI";
        public string Dana { get; init; } = "NO";
        public double Meses { get; init; } = 60;

        /// <summary>La varilla (0 = NINGUNA) y la separación de cada malla: ic, il, ls, li, ci, cd, es, ei.</summary>
        public Dictionary<string, (double Var, double S)> Armado { get; init; } = new()
        {
            ["ic"] = (3, 20), ["il"] = (3, 20), ["ls"] = (3, 15), ["li"] = (3, 20), ["ci"] = (3, 20), ["cd"] = (3, 15), ["es"] = (3, 20), ["ei"] = (0, 20)
        };

        public DatosLd ConBordes(string ls, string li, string ci, string cd) =>
            this with { Bordes = new Dictionary<string, string> { ["ls"] = ls, ["li"] = li, ["ci"] = ci, ["cd"] = cd } };

        public DatosLd ConArmado(params (string Malla, double Var, double S)[] cambios)
        {
            var a = new Dictionary<string, (double, double)>(Armado);

            foreach (var (k, v, s) in cambios)
            {
                a[k] = (v, s);
            }

            return this with { Armado = a };
        }

        public DatosLd ConVecino(string borde, double m, double d, double a1)
        {
            var v = new Dictionary<string, (double, double, double)>(Vecinos) { [borde] = (m, d, a1) };
            return this with { Vecinos = v };
        }
    }

    private const string LdCont = "CONTINUO";
    private const string LdDisc = "DISCONTINUO";

    /// <summary>El libro con esos datos escritos (en memoria).</summary>
    private static LibroCalculo LdLibro(DatosLd d)
    {
        var l = Calculo(LibroLosaDosDirecciones);
        Escribir(l, "ld_a1", d.A1);
        Escribir(l, "ld_a2", d.A2);
        Escribir(l, "ld_b", d.B);
        Escribir(l, "ld_h", d.H);
        Escribir(l, "ld_mono", d.Mono);

        foreach (var (k, _, _) in LdBordes)
        {
            Escribir(l, $"ld_{k}", d.Bordes[k]);
        }

        Escribir(l, "ld_fc", d.Fc);
        Escribir(l, "ld_clase", d.Clase);
        Escribir(l, "ld_agr", d.Agr);
        Escribir(l, "ld_fy", d.Fy);
        Escribir(l, "ld_gc", d.Gc);
        Escribir(l, "ld_r", d.R);
        Escribir(l, "ld_exp", d.Exp);
        Escribir(l, "ld_cma", d.Cma);
        Escribir(l, "ld_wm", d.Wm);
        Escribir(l, "ld_w", d.W);
        Escribir(l, "ld_fcm", d.Fcm);
        Escribir(l, "ld_fcv", d.Fcv);

        for (var i = 0; i < 3; i++)
        {
            Escribir(l, $"ld_mur{i + 1}_p", d.Muros[i].Peso);
            Escribir(l, $"ld_mur{i + 1}_lado", d.Muros[i].Lado);
        }

        foreach (var (k, _, _) in LdBordes)
        {
            var (m, dv, av) = d.Vecinos[k];
            Escribir(l, $"ld_v{k}_m", m);
            Escribir(l, $"ld_v{k}_d", dv);
            Escribir(l, $"ld_v{k}_a1", av);
        }

        Escribir(l, "ld_afm", d.Afm);
        Escribir(l, "ld_vbr", d.Vbr);
        Escribir(l, "ld_esqr", d.Esqr);
        Escribir(l, "ld_dana", d.Dana);
        Escribir(l, "ld_meses", d.Meses);

        foreach (var (k, (v, s)) in d.Armado)
        {
            Escribir(l, $"ld_var_{k}", v == 0 ? "NINGUNA" : (object)v);
            Escribir(l, $"ld_s_{k}", s);
        }

        return l;
    }

    /// <summary>
    /// El mismo tablero para el motor. Los vecinos van todos los que se dan (con los tres datos), también
    /// en bordes discontinuos: el motor los ignora ahí, y la hoja tiene que hacer lo mismo.
    /// </summary>
    private static (TableroPerimetral T, ArmadoDeLosaPerimetral A) LdMotor(DatosLd d)
    {
        MallaDeLosa? Malla(string k) =>
            d.Armado[k].Var == 0 || d.Armado[k].S <= 0 ? null : new MallaDeLosa(CatalogoVarillas.Numero(d.Armado[k].Var), d.Armado[k].S);

        var t = new TableroPerimetral
        {
            Nombre = "hoja",
            ClaroCorto = d.A1 * 100,
            ClaroLargo = d.A2 * 100,
            AnchoDeApoyos = d.B,
            Espesor = d.H,
            BordesDiscontinuos = LdBordes.Where(x => d.Bordes[x.Clave] == LdDisc).Select(x => x.Borde).ToList(),
            Monolitico = d.Mono == "SI",
            CargaMuerta = d.Cma,
            CargaViva = d.Wm,
            CargaVivaMedia = d.W,
            Muros = d.Muros.Where(m => m.Peso > 0).Select(m => new MuroSobreTablero(m.Peso * 1000, m.Lado == "CORTO")).ToList(),
            Vecinos = LdBordes.Where(x => d.Vecinos[x.Clave].M > 0 && d.Vecinos[x.Clave].D > 0 && d.Vecinos[x.Clave].A1 > 0)
                .Select(x => new VecinoDeBorde(x.Borde, d.Vecinos[x.Clave].M * 1e5, d.Vecinos[x.Clave].D, d.Vecinos[x.Clave].A1 * 100)).ToList(),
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
            PesoDelConcreto = d.Gc,
            AlfaFm = d.Afm,
            VigasDeBordeRigidas = d.Vbr == "SI",
            EsquinasRestringidas = d.Esqr == "SI",
            SoportaElementosQueSeDanan = d.Dana == "SI",
            MesesDeCargaSostenida = d.Meses
        };
        var a = new ArmadoDeLosaPerimetral
        {
            InferiorCorto = Malla("ic")!,
            InferiorLargo = Malla("il")!,
            BordeLargoSuperior = Malla("ls"),
            BordeLargoInferior = Malla("li"),
            BordeCortoIzquierdo = Malla("ci"),
            BordeCortoDerecho = Malla("cd"),
            EsquinaSuperior = Malla("es"),
            EsquinaInferiorAdicional = Malla("ei")
        };
        return (t, a);
    }

    /// <summary>Las revisiones de la hoja (su nombre) y cómo empieza el concepto de la del motor que le toca.</summary>
    private static IEnumerable<(string Nombre, string Concepto)> LdRevisiones()
    {
        yield return ("ld_rv_vm", "Relación carga viva / carga muerta");
        yield return ("ld_rv_muros", "Carga de muros entre la carga total");

        foreach (var (k, _, nom) in LdBordes)
        {
            yield return ($"ld_rv_vec_{k}", $"Diferencia de negativos con el tablero vecino, borde {nom}");
        }

        yield return ("ld_rv_rec", "Recubrimiento libre");

        foreach (var (k, donde) in LdSecciones)
        {
            yield return ($"ld_rv_flex_{k}", $"Flexión, {donde}");
            yield return ($"ld_rv_amin_{k}", $"Acero mínimo, {donde}");
            yield return ($"ld_rv_sep_{k}", $"Separación, {donde}");
            yield return ($"ld_rv_et_{k}", $"Sección controlada por tensión, {donde}");
        }

        yield return ("ld_rv_esq_sup", "Refuerzo superior de esquina");
        yield return ("ld_rv_esq_sep", "Separación del refuerzo de esquina");
        yield return ("ld_rv_esq_il", "Refuerzo inferior de esquina, dirección larga");
        yield return ("ld_rv_esq_ic", "Refuerzo inferior de esquina, dirección corta");
        yield return ("ld_rv_v", "Cortante a d del paño");
        yield return ("ld_rv_fl", "Flecha a largo plazo");
    }

    /// <summary>Iguales con una parte en un millón, o con 1e-9 absoluto cerca del cero.</summary>
    private static void LdCasi(string nombre, double hoja, double motor, double tolRel = 1e-6) =>
        Check(nombre, Math.Abs(hoja - motor) <= Math.Max(tolRel * Math.Abs(motor), 1e-9),
            string.Create(CultureInfo.InvariantCulture, $"la hoja da {hoja} y el motor {motor}"));

    /// <summary>La clave de la hoja de una sección del motor por su «donde».</summary>
    private static string LdClave(string donde) => donde switch
    {
        "positivo corto" => "ic",
        "positivo largo" => "il",
        _ => LdBordes.First(b => donde.StartsWith($"negativo en el borde {b.Nombre}", StringComparison.Ordinal)).Clave
    };

    /// <summary>
    /// Compara la hoja con el motor para un juego de datos: todo lo que calcula el motor y cada una de sus
    /// revisiones. Devuelve el libro y el resultado del motor para las comprobaciones de cada caso.
    /// </summary>
    private static (LibroCalculo Libro, ResultadoDeLosaPerimetral Motor) LdComparar(string caso, DatosLd d)
    {
        var l = LdLibro(d);
        var (t, armado) = LdMotor(d);
        var r = DisenoDeLosaPerimetral.Revisar(t, armado);
        var errores = l.ValoresDeFormulas(HojaLd).Concat(l.ValoresDeFormulas("FLECHAS"))
            .Count(kv => kv.Value is ErrorExcel e && e.Texto != "#N/A");
        Check($"{caso}: ninguna fórmula da error", errores == 0, $"{errores} con error");

        // Claros de cálculo, relación de lados y cargas.
        LdCasi($"{caso}: a1 de cálculo = {t.A1:0.#} cm", Num(l, "ld_a1c") * 100, t.A1);
        LdCasi($"{caso}: a2 de cálculo = {t.A2:0.#} cm", Num(l, "ld_a2c") * 100, t.A2);
        LdCasi($"{caso}: m = {t.RelacionDeLados:0.0000}", Num(l, "ld_m"), t.RelacionDeLados);
        LdCasi($"{caso}: carga equivalente de muros = {t.CargaDeMuros:0.0} kg/m²", Num(l, "ld_cmur"), t.CargaDeMuros);
        LdCasi($"{caso}: carga muerta total = {t.CargaMuertaTotal:0.0} kg/m²", Num(l, "ld_cm"), t.CargaMuertaTotal);
        LdCasi($"{caso}: wu = {t.CargaUltima:0.0} kg/m²", Num(l, "ld_wu"), t.CargaUltima);

        // Tipo de tablero, coeficientes y momentos de la tabla (antes de los vecinos).
        var m0 = CoeficientesDeTablero.Momentos(t);
        var (tipo, aproximado) = CoeficientesDeTablero.Clasificar(t.BordesDiscontinuos);
        Igual($"{caso}: tipo de tablero {tipo}", (int)Num(l, "ld_tipo"), (int)tipo + 1);
        Igual($"{caso}: tablero aproximado = {aproximado}", Txt(l, "ld_aprox").StartsWith("SI", StringComparison.Ordinal), aproximado);

        foreach (var (renglon, c) in m0.Coeficientes)
        {
            LdCasi($"{caso}: coeficiente {renglon} = {c:0.000}", Num(l, $"ld_coef_{LdCoeficientes[(int)renglon]}"), c);
        }

        LdCasi($"{caso}: M+ corto de la tabla", Num(l, "ld_mt_ic") * 1e5, m0.PositivoCorto);
        LdCasi($"{caso}: M+ largo de la tabla", Num(l, "ld_mt_il") * 1e5, m0.PositivoLargo);

        foreach (var (k, b, nom) in LdBordes)
        {
            LdCasi($"{caso}: M− de la tabla en el borde {nom} = {m0.Negativo(b):0}", Num(l, $"ld_mt_{k}") * 1e5, m0.Negativo(b));
            // Los momentos de diseño, con la distribución de 3.4.3.1 si hay vecino.
            LdCasi($"{caso}: M− de diseño en el borde {nom} = {r.Momentos.Negativo(b):0}", Num(l, $"ld_mu_{k}") * 1e5, r.Momentos.Negativo(b));
        }

        LdCasi($"{caso}: M+ corto de diseño = {r.Momentos.PositivoCorto:0}", Num(l, "ld_mu_ic") * 1e5, r.Momentos.PositivoCorto);
        LdCasi($"{caso}: M+ largo de diseño = {r.Momentos.PositivoLargo:0}", Num(l, "ld_mu_il") * 1e5, r.Momentos.PositivoLargo);

        // Peraltes y MR de cada sección (con malla) y las franjas de columna.
        LdCasi($"{caso}: d del lecho inferior corto = {r.DCortoInferior:0.000} cm", Num(l, "ld_d_ic"), r.DCortoInferior);
        LdCasi($"{caso}: d del lecho inferior largo = {r.DLargoInferior:0.000} cm", Num(l, "ld_d_il"), r.DLargoInferior);

        foreach (var s in r.Secciones)
        {
            var k = LdClave(s.Donde);
            LdCasi($"{caso}: Mu de {s.Donde} = {s.Mu:0}", Num(l, $"ld_mu_{k}") * 1e5, s.Mu);

            if (s.Malla is not null)
            {
                LdCasi($"{caso}: MR de {s.Donde} = {s.MR:0}", Num(l, $"ld_mr_{k}") * 1e5, s.MR);
            }
            else
            {
                Casi($"{caso}: sin lecho superior en {s.Donde}, As = 0", Num(l, $"ld_as_{k}"), 0, 1e-12);
            }

            LdCasi($"{caso}: franja de columna de {s.Donde}", Num(l, $"ld_fcol_{k}") * 1e5, r.FranjasDeColumna[s.Donde]);
        }

        // Esquinas exteriores.
        var esquinas = DisenoDeLosaPerimetral.EsquinasExteriores(t);
        Igual($"{caso}: esquinas exteriores restringidas = {esquinas}", (int)Num(l, "ld_nesq"), esquinas);
        LdCasi($"{caso}: momento de esquina", Num(l, "ld_mesq") * 1e5, r.MomentoDeEsquina);

        if (esquinas > 0)
        {
            LdCasi($"{caso}: el refuerzo de esquina va en a2/5 = {r.LongitudDeEsquina:0} cm", Num(l, "ld_lesq") * 100, r.LongitudDeEsquina);

            if (armado.EsquinaSuperior is not null)
            {
                LdCasi($"{caso}: MR del refuerzo superior de esquina", Num(l, "ld_mr_es") * 1e5, LdRev(r, "Refuerzo superior de esquina")!.Limite);
            }

            LdCasi($"{caso}: MR inferior de esquina, dirección larga", Num(l, "ld_mr_eil") * 1e5, LdRev(r, "Refuerzo inferior de esquina, dirección larga")!.Limite);
            LdCasi($"{caso}: MR inferior de esquina, dirección corta", Num(l, "ld_mr_eic") * 1e5, LdRev(r, "Refuerzo inferior de esquina, dirección corta")!.Limite);
        }

        // Recubrimiento, cortante, espesor mínimo y flecha.
        LdCasi($"{caso}: recubrimiento mínimo = {LdRev(r, "Recubrimiento libre")!.Limite:0.000} cm", Num(l, "ld_rmin"), LdRev(r, "Recubrimiento libre")!.Limite);
        LdCasi($"{caso}: Vu = {r.Vu:0.0} kg/m", Num(l, "ld_vu") * 1000, r.Vu);
        LdCasi($"{caso}: VcR = {r.VcR:0.0} kg/m", Num(l, "ld_vcr") * 1000, r.VcR);

        if (r.EspesorMinimo is double hm)
        {
            LdCasi($"{caso}: h mín de la tabla 6.7.3.1.2 = {hm:0.000} cm", Num(l, "ld_hmin"), hm);
        }
        else
        {
            Casi($"{caso}: con αfm ≤ 0.2 no hay h mín de la tabla 6.7.3.1.2", Num(l, "ld_hmin"), 0, 1e-12);
        }

        var f = r.Deflexion!;
        LdCasi($"{caso}: Ie promedio = {f.InerciaEfectiva:0} cm⁴/m", Num(l, "ld_fl_iet"), f.InerciaEfectiva);
        LdCasi($"{caso}: flecha inmediata = {f.Inmediata:0.0000} cm", Num(l, "ld_fl_inm"), f.Inmediata);
        LdCasi($"{caso}: flecha con la sostenida = {f.Sostenida:0.0000} cm", Num(l, "ld_fl_sos"), f.Sostenida);
        LdCasi($"{caso}: flecha diferida = {f.Diferida:0.0000} cm", Num(l, "ld_fl_dif"), f.Diferida);
        LdCasi($"{caso}: flecha total = {f.Total:0.0000} cm", Num(l, "ld_fl_tot"), f.Total);
        LdCasi($"{caso}: flecha límite = {f.Limite:0.000} cm", Num(l, "ld_fl_lim"), f.Limite);

        // Cada revisión de la hoja contra la del motor: el estado y la D/C (o N/A si el motor no la hace).
        Igual($"{caso}: a1 ≤ a2", Txt(l, "ld_rv_claros_est"), "CUMPLE");

        foreach (var (nombre, concepto) in LdRevisiones())
        {
            var del = r.Revisiones.Where(x => x.Concepto.StartsWith(concepto, StringComparison.Ordinal)).ToList();
            var est = Txt(l, nombre + "_est");

            if (del.Count == 0)
            {
                Check($"{caso}: {nombre[3..]} N/A (el motor no la hace)", est == "N/A", $"la hoja dice «{est}»");
                continue;
            }

            if (del.Count > 1)
            {
                Check($"{caso}: {nombre[3..]} es una sola revisión del motor", false, string.Join(" | ", del.Select(x => x.Concepto)));
                continue;
            }

            var rv = del[0];
            var esperado = rv.Cumple ? "CUMPLE" : "NO CUMPLE";
            Check($"{caso}: {nombre[3..]} {esperado}, como «{rv.Concepto}»", est == esperado, $"la hoja dice «{est}»: {rv}");

            if (double.IsInfinity(rv.Indice))
            {
                Casi($"{caso}: {nombre[3..]} D/C = 99 (sin acero)", Num(l, nombre), 99, 0);
            }
            else
            {
                LdCasi($"{caso}: {nombre[3..]} D/C = {rv.Indice:0.0000}", Num(l, nombre), rv.Indice);
            }
        }

        Igual($"{caso}: estado global {(r.Cumple ? "CUMPLE" : "NO CUMPLE")}, como el motor", Txt(l, "ld_estado"), r.Cumple ? "CUMPLE" : "NO CUMPLE");
        var gobierna = r.Gobierna!;
        LdCasi($"{caso}: la D/C que gobierna es la del motor ({gobierna.Concepto})", Num(l, "ld_dcmax"), double.IsInfinity(gobierna.Indice) ? 99 : gobierna.Indice);
        Igual($"{caso}: revisiones que no cumplen = {r.Fallas.Count()}", (int)Num(l, "ld_no_cumplen"), r.Fallas.Count());

        // Para el reporte: lo principal de la hoja y del motor, lado a lado.
        var gob = gobierna;
        LdTabla(caso, "M+ corto (t·m/m)", Num(l, "ld_mu_ic"), r.Momentos.PositivoCorto / 1e5);
        LdTabla(caso, "M− borde largo sup. (t·m/m)", Num(l, "ld_mu_ls"), r.Momentos.NegativoLargoSuperior / 1e5);
        LdTabla(caso, "MR positivo corto (t·m/m)", Num(l, "ld_mr_ic"), r.Secciones.First(x => x.Donde == "positivo corto").MR / 1e5);
        LdTabla(caso, "Vu (t/m)", Num(l, "ld_vu"), r.Vu / 1000);
        LdTabla(caso, "VcR (t/m)", Num(l, "ld_vcr"), r.VcR / 1000);
        LdTabla(caso, "Flecha total (cm)", Num(l, "ld_fl_tot"), f.Total);
        LdTabla(caso, "D/C que gobierna", Num(l, "ld_dcmax"), double.IsInfinity(gob.Indice) ? 99 : gob.Indice);
        Console.WriteLine($"  TABLA | {caso} | estado | {Txt(l, "ld_estado")} | {(r.Cumple ? "CUMPLE" : "NO CUMPLE")} | |");
        return (l, r);
    }

    private static Revision? LdRev(ResultadoDeRevision r, string comienzo) =>
        r.Revisiones.FirstOrDefault(x => x.Concepto.StartsWith(comienzo, StringComparison.Ordinal));

    /// <summary>Un renglón de la tabla de comparación del reporte (no es una comprobación).</summary>
    private static void LdTabla(string caso, string magnitud, double hoja, double motor) =>
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"  TABLA | {caso} | {magnitud} | {hoja:0.000000} | {motor:0.000000} | {(Math.Abs(motor) > 1e-12 ? (hoja - motor) / motor * 100 : hoja - motor):0.0000e+0} % |"));

    [Seccion(80, "Losa en dos direcciones: el libro nuevo y su ejemplo (el tablero de esquina de 5 × 6 m de la prueba 72) contra el motor y a mano")]
    private static void LdEjemplo()
    {
        RevisarLibroNuevo(LibroLosaDosDirecciones);

        // El ejemplo del libro es el tablero de tools/prueba-diseno/Losas.cs (sección 72, LosTablero56 y LosArmado56): losa de
        // entrepiso de 5 × 6 m entre ejes sobre vigas de 25 cm coladas con ella (caso I), h = 13, muerta adicional 150, Wm = 190,
        // W = 80 kg/m², f'c 250, bordes discontinuos el largo inferior y el corto izquierdo (de esquina), αfm = 2.5. La hoja le
        // pone exposición A1 (interior de un edificio en Oaxaca); el motor de la prueba 72 no la da, y solo cambia el mínimo del
        // recubrimiento (1.875 en lugar de 1.5 cm).
        var (l, r) = LdComparar("ejemplo", new DatosLd());
        Check("ejemplo: el motor dice que cumple", r.Cumple, string.Join("; ", r.Fallas));
        Igual("ejemplo: tipo de tablero", Txt(l, "ld_tipo_tx"), "De esquina (dos lados adyacentes discontinuos)");
        Igual("ejemplo: caso I", Txt(l, "ld_caso"), "I");

        // A mano, con los números de la prueba 72: claros libres a1 = 475, a2 = 575, m = 0.826087; pp = 312,
        // wu = 1.3·462 + 1.5·190 = 885.6 kg/m²; entre m = 0.8 y 0.9 (caso I), positivo corto 338 + 0.26087(306 − 338) = 329.652 y
        // M = coef·10⁻⁴·wu·a1² = coef·199.8135 kg-cm/m.
        CasiRel("a mano: m = 475/575 = 0.826087", Num(l, "ld_m"), 0.82608696, 1e-7);
        CasiRel("a mano: wu = 885.6 kg/m²", Num(l, "ld_wu"), 885.6, 1e-12);
        CasiRel("a mano: coeficiente positivo corto = 329.652", Num(l, "ld_coef_pc"), 329.65217, 1e-6);
        CasiRel("a mano: factor 10⁻⁴·wu·a1² = 1.998135 kg·m/m", Num(l, "ld_fac"), 1e-4 * 885.6 * 4.75 * 4.75, 1e-12);
        CasiRel("a mano: M+ corto = 65 868.95 kg-cm/m", Num(l, "ld_mu_ic") * 1e5, 65_868.955, 1e-6);
        CasiRel("a mano: M+ largo = 284.348·199.8135 = 56 816.53", Num(l, "ld_mu_il") * 1e5, 56_816.534, 1e-6);
        CasiRel("a mano: M− borde largo superior (continuo) = 644.217·199.8135 = 128 723.3", Num(l, "ld_mu_ls") * 1e5, 128_723.33, 1e-6);
        CasiRel("a mano: M− borde largo inferior (discontinuo, caso I) = 241.913·199.8135 = 48 337.5", Num(l, "ld_mu_li") * 1e5, 48_337.492, 1e-6);
        CasiRel("a mano: M− borde corto izquierdo (discontinuo) = 262.435·199.8135 = 52 438.0", Num(l, "ld_mu_ci") * 1e5, 52_438.012, 1e-6);
        CasiRel("a mano: M− borde corto derecho (continuo) = 484.522·199.8135 = 96 814.0", Num(l, "ld_mu_cd") * 1e5, 96_813.985, 1e-6);
        // Peraltes: corto abajo por fuera d = 13 − 2 − 0.476 = 10.524; largo por dentro 9.571; el superior del borde corto derecho,
        // por dentro del #3 de los bordes largos: también 9.571.
        Casi("a mano: d del lecho inferior corto = 10.52375 cm", Num(l, "ld_d_ic"), 10.52375, 1e-12);
        Casi("a mano: d del lecho inferior largo = 9.57125 cm", Num(l, "ld_d_il"), 9.57125, 1e-12);
        Casi("a mano: d del lecho superior del borde corto derecho = 9.57125 cm", Num(l, "ld_d_cd"), 9.57125, 1e-12);
        // #3 @ 20 = 3.5628 cm²/m: a = As·fy/(f''c·b) = 0.70417 cm; MR = 0.9·As·fy·(d − a/2) = 136 985 (corto) y 124 158 (largo);
        // #3 @ 15 = 4.7504: MR = 180 540 en el borde largo superior y 163 436 en el corto derecho (por dentro).
        var as20 = Math.PI * 0.9525 * 0.9525 / 4 * 100 / 20;
        var a20 = as20 * 4200 / (212.5 * 100);
        CasiRel("a mano: MR del positivo corto = 0.9·As·fy·(d − a/2) = 136 985", Num(l, "ld_mr_ic") * 1e5, 0.9 * as20 * 4200 * (10.52375 - a20 / 2), 1e-9);
        CasiRel("a mano: MR del positivo corto = 136 985.19 (prueba 72)", Num(l, "ld_mr_ic") * 1e5, 136_985.19, 1e-6);
        CasiRel("a mano: MR del positivo largo = 124 157.55", Num(l, "ld_mr_il") * 1e5, 124_157.55, 1e-6);
        CasiRel("a mano: MR del borde largo superior = 180 539.51", Num(l, "ld_mr_ls") * 1e5, 180_539.51, 1e-6);
        CasiRel("a mano: MR del borde corto derecho (por dentro) = 163 435.99", Num(l, "ld_mr_cd") * 1e5, 163_435.99, 1e-6);
        CasiRel("a mano: franja de columna, positivo corto = 0.6·65 869", Num(l, "ld_fcol_ic") * 1e5, 0.6 * 65_868.955, 1e-6);
        // Esquina exterior (borde largo inferior con corto izquierdo): Mu = M+ máximo = 65 869, en a2/5 = 120 cm.
        Igual("a mano: una esquina exterior restringida", (int)Num(l, "ld_nesq"), 1);
        CasiRel("a mano: momento de esquina = M+ máximo = 65 869 (6.7.7.3.1)", Num(l, "ld_mesq") * 1e5, 65_868.955, 1e-6);
        CasiRel("a mano: refuerzo de esquina en 600/5 = 120 cm (6.7.7.3.1.2)", Num(l, "ld_lesq") * 100, 120, 1e-12);
        // Cortante (criterio propio, área tributaria a 45°): Vu = 1.15·8.856·(475/2 − 10.524) = 2 311.6 kg/m;
        // VcR = 0.75·2·λs·ρ^(1/3)·√f'c·100·d con ρ = 3.5628/1 052.4 → 3 747.8 kg/m.
        CasiRel("a mano: Vu = 1.15·wu(a1/2 − d) = 2 311.6 kg/m", Num(l, "ld_vu") * 1000, 1.15 * 8.856 * (475.0 / 2 - 10.52375), 1e-9);
        CasiRel("a mano: VcR = 3 747.76 kg/m", Num(l, "ld_vcr") * 1000, 3_747.7582, 1e-6);
        // Espesor: Ln(0.8 + fy/14 000)/(36 + 9β) = 575·1.1/(36 + 9·1.21053) = 13.488 cm > 13: se calcula la flecha y rige.
        CasiRel("a mano: h mín = 575·1.1/(36 + 9·575/475) = 13.488 cm", Num(l, "ld_hmin"), 575 * 1.1 / (36 + 9 * 575.0 / 475), 1e-12);
        Check("a mano: h = 13 < 13.488: la flecha rige", Txt(l, "ld_exime").StartsWith("NO", StringComparison.Ordinal) && Txt(l, "ld_rv_fl_est") == "CUMPLE",
            Txt(l, "ld_exime"));
        // Flecha de la franja central corta (13.4): Ie = (I1 + 2I3)/3 = 5 965 cm⁴ con la carga total; inmediata 0.6311,
        // sostenida 0.2297, total 0.6311 + 2·0.2297 = 1.0906 cm ≤ 0.5 + 500/240 = 2.583 cm.
        CasiRel("a mano: flecha inmediata = 0.6311 cm (prueba 72)", Num(l, "ld_fl_inm"), 0.63112782, 1e-6);
        CasiRel("a mano: flecha total = 1.0906 cm (prueba 72)", Num(l, "ld_fl_tot"), 1.0905900, 1e-6);
        // La inmediata con su fórmula: k = (462 + 190)/885.6; Δ = 5·475²/(48·Ec·Ie)·k·[Mc − 0.1(M1 + M2)], con Ec = 14 000√250 y la
        // Ie de la hoja (la misma del motor, arriba).
        var kT = (462.0 + 190) / 885.6;
        CasiRel("a mano: Δi = 5a1²/(48·Ec·Ie)·k·[Mc − 0.1(M1 + M2)]", Num(l, "ld_fl_inm"),
            5 * 475.0 * 475 / (48 * 14_000 * Math.Sqrt(250) * Num(l, "ld_fl_iet")) * kT * (65_868.955 - 0.1 * (128_723.33 + 48_337.492)), 1e-6);
        CasiRel("a mano: flecha límite = 0.5 + 500/240 = 2.583 cm", Num(l, "ld_fl_lim"), 0.5 + 500.0 / 240, 1e-12);
        // Recubrimiento con A1 y f'c 250: 0.75·25 mm = 1.875 cm (4.13.3.2): D/C = 0.9375, la que gobierna.
        CasiRel("a mano: recubrimiento mínimo = 0.75·2.5 = 1.875 cm", Num(l, "ld_rmin"), 1.875, 1e-12);
        Igual("ejemplo: gobierna el recubrimiento", Txt(l, "ld_gob"), "Recubrimiento libre (4.13)");

        // El acero requerido (ayuda) es el del motor (Flexion.AceroRequerido, por bisección con el FR real) en estas secciones
        // controladas por tensión, no menor que el mínimo.
        var c = new MaterialConcreto(250);
        foreach (var (k, _) in LdSecciones)
        {
            var mu = Num(l, $"ld_mu_{k}") * 1e5;
            var req = Math.Max(Flexion.AceroRequerido(mu, SeccionDeViga.Rectangular(100, 13), Num(l, $"ld_d_{k}"), c, new MaterialAcero())!.Value,
                ReglasDeLosas.AceroMinimo(100, 13));
            LdCasi($"ejemplo: As requerido de {k} = {req:0.000} cm²/m (Flexion.AceroRequerido)", Num(l, $"ld_asreq_{k}"), req);
        }

        // La planta: cinco series con los colores de STRUCTURAL DESIGN (tema claro) y su par oscuro en _COLORES.
        var formato = LibroConFormato.Abrir(RutaDeLibro(LibroLosaDosDirecciones));
        var g = formato.Hoja(HojaLd)!.Graficas;
        Check("planta: una gráfica «Planta del tablero» con cinco series", g.Count == 1 && g[0].Series.Count == 5 && g[0].Titulo.StartsWith("Planta del tablero", StringComparison.Ordinal),
            string.Join(", ", g.Select(x => x.Titulo)));
        Igual("planta: ejes, bordes continuos, discontinuos, franjas y esquinas en --sb-grid, --sb-concrete-line, --sb-borde-apoyado, --sb-label-orange y --sb-corrida",
            string.Join(" ", g[0].Series.Select(s => s.Color.ToUpperInvariant())), "8D97A6 4B5563 1666C5 D9822B A3181F");
        Igual("planta: los pares del tema oscuro",
            string.Join(" ", Enumerable.Range(4, 5).Select(k => $"{Celda(l, "_COLORES", $"B{k}")}/{Celda(l, "_COLORES", $"C{k}")}")),
            "8D97A6/6F7A89 4B5563/AAB3BF 1666C5/6AA8F2 D9822B/F0A04B A3181F/E5575C");
        // Lo que dibuja CadLink: el tablero de 6 × 5 desde su centro, los bordes discontinuos abajo y a la izquierda, y la zona de
        // esquina de 1.20 × 1.20 m en la de abajo a la izquierda.
        var app = AppDeHoja.Armar(l, formato, HojaLd, LibroLosaDosDirecciones);
        var series = app.Graficas.Single().Series.ToDictionary(s => s.Nombre);
        string Pts(SerieApp s) => string.Join(" ", s.X.Zip(s.Y, (x, y) => string.Create(CultureInfo.InvariantCulture, $"({x:0.##},{y:0.##})")));
        Igual("planta: los bordes discontinuos son el largo inferior y el corto izquierdo", Pts(series["Bordes discontinuos"]), "(3,-2.5) (-3,-2.5) (-3,-2.5) (-3,2.5)");
        Igual("planta: los continuos, el largo superior y el corto derecho", Pts(series["Bordes continuos"]), "(-3,2.5) (3,2.5) (3,2.5) (3,-2.5)");
        Igual("planta: la zona de refuerzo de la esquina exterior, de a2/5 = 1.20 m", Pts(series["Refuerzo de esquina (a2/5)"]),
            "(-3,-2.5) (-1.8,-2.5) (-1.8,-1.3) (-3,-1.3) (-3,-2.5)");
        Igual("planta: las franjas de columna a a1/4 = 1.25 m de cada borde", Pts(series["Franjas de columna (a1/4)"]),
            "(-3,1.25) (3,1.25) (-3,-1.25) (3,-1.25) (-1.75,-2.5) (-1.75,2.5) (1.75,-2.5) (1.75,2.5)");
        var ejes = series["Ejes de los apoyos"];
        Check("planta: lo dibujado ocupa lo mismo en x que en y (la planta queda a escala)",
            Math.Abs(ejes.X.Max() - ejes.X.Min() - (ejes.Y.Max() - ejes.Y.Min())) < 1e-12 && Math.Abs(ejes.X.Max() + ejes.X.Min()) < 1e-12,
            $"{ejes.X.Min()}..{ejes.X.Max()} y {ejes.Y.Min()}..{ejes.Y.Max()}");
        Check("planta: los trazos se cortan en los #N/A", series["Bordes discontinuos"].Cortes.SequenceEqual(new[] { 2 }) && ejes.Cortes.Count == 3,
            string.Join(",", series["Bordes discontinuos"].Cortes));

        // La tabla 3.4.2.1 de _TABLAS es la del motor: sus 7 × 6 × 7 × 2 = 588 casillas (un renglón que el tipo de tablero no
        // tiene dice «—»; el motor no lo trae).
        var (hoja, f0, c0) = Donde(l, "ld_tab342");
        var malas = new List<string>();

        for (var tipo = 0; tipo < 7; tipo++)
        {
            for (var renglon = 0; renglon < 6; renglon++)
            {
                for (var k = 0; k < 7; k++)
                {
                    foreach (var mono in new[] { true, false })
                    {
                        var motor = CoeficientesDeTablero.Coeficiente((TipoDeTablero)tipo, (MomentoDeTablero)renglon, CoeficientesDeTablero.Relaciones[k], mono);
                        var celda = l.Valor(hoja, f0 + (tipo * 6) + renglon, c0 + (2 * k) + (mono ? 0 : 1));
                        // El motor interpola también en los valores de la tabla: v0 + (v1 − v0)·(m − m0)/(m1 − m0) da 1 218.9999999999998 en
                        // lugar de 1 219 (redondeo de la multiplicación antes de la división); por eso, con 1e-12.
                        var bien = motor is double v ? celda is double x && Math.Abs(x - v) <= 1e-12 * Math.Max(1, Math.Abs(v)) : celda is "—";

                        if (!bien)
                        {
                            malas.Add($"{(TipoDeTablero)tipo}/{(MomentoDeTablero)renglon}/m={CoeficientesDeTablero.Relaciones[k]}/{(mono ? "I" : "II")}: {celda} y {motor}");
                        }
                    }
                }
            }
        }

        Check("la tabla 3.4.2.1 de _TABLAS es la del motor en sus 588 casillas", malas.Count == 0, string.Join("; ", malas.Take(6)));
    }

    [Seccion(81, "Losa en dos direcciones: el tablero 1 PB del libro LOSA MACIZA, caso II (la prueba 73 del motor)")]
    private static void LdLibroLosaMaciza()
    {
        // Datos de la hoja «L. ENTREPISO (TABLERO 1 PB)»: 3.70 × 4.25 m, apoyos de 15 cm, h = 12, caso II (no monolítico), un lado
        // largo discontinuo; muerta 153 + 288, Wm = 190, W = 80: wu = 858.3 kg/m². Recubrimiento libre 1.525 cm (r − db/2 del libro).
        // #3 @ 24 abajo y arriba en los bordes continuos; el discontinuo del caso II no lleva lecho superior (su negativo es 0).
        var d = new DatosLd
        {
            A1 = 3.70, A2 = 4.25, B = 15, H = 12, Mono = "NO", Cma = 153, Wm = 190, W = 80, R = 1.525, Exp = "NINGUNA"
        }.ConBordes(LdCont, LdDisc, LdCont, LdCont).ConArmado(("ic", 3, 24), ("il", 3, 24), ("ls", 3, 24), ("li", 0, 24), ("ci", 3, 24), ("cd", 3, 24),
            ("es", 0, 20));
        var (l, r) = LdComparar("tablero 1 PB", d);
        // Caso II: a1 = mín(370, 355 + 24) = 370 y a2 = 425, como el libro (C12, C13); m = 0.870588 (C14).
        CasiRel("tablero 1 PB: a1 de cálculo = mín(3.70; 3.55 + 0.24) = 3.70 m", Num(l, "ld_a1c"), 3.70, 1e-12);
        CasiRel("tablero 1 PB: m = 370/425 = 0.870588 (C14)", Num(l, "ld_m"), 370.0 / 425, 1e-12);
        Igual("tablero 1 PB: caso II", Txt(l, "ld_caso"), "II");
        Igual("tablero 1 PB: de borde con un lado largo discontinuo", Txt(l, "ld_tipo_tx"), "De borde (un lado largo discontinuo)");
        CasiRel("tablero 1 PB: wu = 858.3 kg/m² (C77)", Num(l, "ld_wu"), 858.3, 1e-12);
        CasiRel("tablero 1 PB: M− continuo corto = 762.860 kg-m/m (C93)", Num(l, "ld_mu_ls") * 1e5, 76_285.972, 1e-6);
        CasiRel("tablero 1 PB: M− continuo largo = 834.605 kg-m/m (C97)", Num(l, "ld_mu_ci") * 1e5, 83_460.461, 1e-6);
        CasiRel("tablero 1 PB: M+ corto = 395.150 kg-m/m (C109)", Num(l, "ld_mu_ic") * 1e5, 39_514.986, 1e-6);
        CasiRel("tablero 1 PB: M+ largo = 333.082 kg-m/m (C113)", Num(l, "ld_mu_il") * 1e5, 33_308.154, 1e-6);
        Casi("tablero 1 PB: M− en el borde discontinuo del caso II = 0 (C101)", Num(l, "ld_mu_li"), 0, 1e-15);
        Igual("tablero 1 PB: sin lecho superior y sin momento en el borde discontinuo, la flexión no se revisa", Txt(l, "ld_rv_flex_li_est"), "N/A");
        // El lecho largo va por dentro: d = 12 − 1.525 − 0.9525 − 0.476 = 9.046 cm (el libro corregido, 9.05); el cortante a d del paño
        // por el área tributaria: 1.15·8.583·(177.5 − 9.999) = 1 653.3 kg/m (el libro: 889.1 con la expresión de 2004).
        Casi("tablero 1 PB: d del lecho inferior largo = 9.04625 cm", Num(l, "ld_d_il"), 9.04625, 1e-12);
        CasiRel("tablero 1 PB: Vu = 1.15·8.583·(177.5 − 9.999) = 1 653.3 kg/m", Num(l, "ld_vu") * 1000, 1_653.3127, 1e-6);
        Igual("tablero 1 PB: sin exposición, el recubrimiento de 1.525 cm cumple 4.13.2.2 b) (≥ 1.5)", Txt(l, "ld_rv_rec_est"), "CUMPLE");
        Igual("tablero 1 PB: sin esquinas exteriores (un solo borde discontinuo)", Txt(l, "ld_rv_esq_sup_est"), "N/A");
        _ = r;

        // Con exposición A1, el recubrimiento libre de 1.525 cm NO cumple: el mínimo es 0.75·25 mm = 1.875 (como marca el libro en C41).
        var (la, ra) = LdComparar("tablero 1 PB con A1", d with { Exp = "A1" });
        Check("tablero 1 PB con A1: el motor dice que el recubrimiento no cumple", !LdRev(ra, "Recubrimiento libre")!.Cumple);
        Igual("tablero 1 PB con A1: la hoja dice NO CUMPLE en el recubrimiento", Txt(la, "ld_rv_rec_est"), "NO CUMPLE");
        CasiRel("tablero 1 PB con A1: D/C = 1.875/1.525 = 1.2295 (C41)", Num(la, "ld_rv_rec"), 1.875 / 1.525, 1e-12);
        Igual("tablero 1 PB con A1: estado global NO CUMPLE", Txt(la, "ld_estado"), "NO CUMPLE");

        // Un muro de 2.26 t paralelo al lado corto (la hoja del libro, C59 a C70: 2.79 × 3 × 0.15 × 1 800 = 2 259.9 kg): 2 259.9/(3.70·4.25)
        // = 143.71 kg/m² por el factor de la tabla 3.4.4.2 en m = 0.8706, 1.5 + 0.1·(0.0706/0.2) = 1.53529 (C69): 220.64 kg/m².
        var (lm, _) = LdComparar("tablero 1 PB con muro", d with { Muros = new[] { (2.2599, "CORTO"), (0.0, "CORTO"), (0.0, "CORTO") } });
        CasiRel("tablero 1 PB con muro: factor de la tabla 3.4.4.2 = 1.535294 (C69)", Num(lm, "ld_mur1_f"), 1.5 + 0.1 * ((370.0 / 425 - 0.8) / 0.2), 1e-12);
        CasiRel("tablero 1 PB con muro: carga equivalente = 2 259.9/(3.70·4.25)·1.535294 = 220.64 kg/m²", Num(lm, "ld_cmur"),
            2259.9 / (3.70 * 4.25) * (1.5 + 0.1 * ((370.0 / 425 - 0.8) / 0.2)), 1e-12);
    }

    [Seccion(82, "Losa en dos direcciones: los siete tipos de tablero y los dos aproximados (bordes opuestos), casos I y II")]
    private static void LdTipos()
    {
        // Todos los bordes con lecho superior (#3 @ 20) y el refuerzo de esquina: así el motor hace todas sus revisiones y la hoja
        // tiene que decir lo mismo. Dos geometrías: 4 × 5 m en caso I (claros libres 3.75 × 4.75, m = 0.789) y 3.5 × 6 m en caso II
        // con apoyos de 20 (a1 = mín(350, 330 + 26) = 350, a2 = 600, m = 0.583).
        var todo = new DatosLd().ConArmado(("ls", 3, 20), ("li", 3, 20), ("ci", 3, 20), ("cd", 3, 20));
        var tipos = new (string Nombre, string Ls, string Li, string Ci, string Cd, TipoDeTablero Tipo, bool Aprox)[]
        {
            ("interior", LdCont, LdCont, LdCont, LdCont, TipoDeTablero.Interior, false),
            ("de borde, corto izquierdo discontinuo", LdCont, LdCont, LdDisc, LdCont, TipoDeTablero.BordeConLadoCortoDiscontinuo, false),
            ("de borde, corto derecho discontinuo", LdCont, LdCont, LdCont, LdDisc, TipoDeTablero.BordeConLadoCortoDiscontinuo, false),
            ("de borde, largo superior discontinuo", LdDisc, LdCont, LdCont, LdCont, TipoDeTablero.BordeConLadoLargoDiscontinuo, false),
            ("de borde, largo inferior discontinuo", LdCont, LdDisc, LdCont, LdCont, TipoDeTablero.BordeConLadoLargoDiscontinuo, false),
            ("de esquina, superior derecha", LdDisc, LdCont, LdCont, LdDisc, TipoDeTablero.Esquina, false),
            ("extremo con el largo superior continuo", LdCont, LdDisc, LdDisc, LdDisc, TipoDeTablero.ExtremoConLadoLargoContinuo, false),
            ("extremo con el corto derecho continuo", LdDisc, LdDisc, LdDisc, LdCont, TipoDeTablero.ExtremoConLadoCortoContinuo, false),
            ("aislado", LdDisc, LdDisc, LdDisc, LdDisc, TipoDeTablero.Aislado, false),
            ("bordes cortos opuestos discontinuos (aproximado)", LdCont, LdCont, LdDisc, LdDisc, TipoDeTablero.ExtremoConLadoLargoContinuo, true),
            ("bordes largos opuestos discontinuos (aproximado)", LdDisc, LdDisc, LdCont, LdCont, TipoDeTablero.ExtremoConLadoCortoContinuo, true)
        };

        foreach (var (nombre, ls, li, ci, cd, tipo, aprox) in tipos)
        {
            foreach (var (geo, d0) in new[]
                     {
                         ("caso I", todo with { A1 = 4.0, A2 = 5.0 }),
                         ("caso II", todo with { A1 = 3.5, A2 = 6.0, B = 20, Mono = "NO", H = 12 })
                     })
            {
                var caso = $"{nombre}, {geo}";
                var (l, r) = LdComparar(caso, d0.ConBordes(ls, li, ci, cd));
                Igual($"{caso}: el tipo de tablero es «{tipo}»", r.Momentos.Tipo, tipo);
                Igual($"{caso}: la hoja dice el número {(int)tipo + 1}", (int)Num(l, "ld_tipo"), (int)tipo + 1);
                Check($"{caso}: {(aprox ? "avisa" : "no avisa")} el tablero aproximado como el motor",
                    Txt(l, "ld_aprox").StartsWith(aprox ? "SI" : "NO", StringComparison.Ordinal) == true
                    && r.Avisos.Any(a => a.Contains("dos bordes opuestos discontinuos", StringComparison.Ordinal)) == aprox, Txt(l, "ld_aprox"));
            }
        }

        // A mano, el aproximado de bordes cortos opuestos (caso I, 4 × 5): el tablero «extremo con un lado largo continuo» con su
        // negativo de borde continuo en los DOS bordes largos (m = 375/475 = 0.78947: 882 + 0.8947·(730 − 882) = 745.995).
        var (la, _) = LdComparar("aproximado a mano", (todo with { A1 = 4.0, A2 = 5.0 }).ConBordes(LdCont, LdCont, LdDisc, LdDisc));
        var mA = 375.0 / 475;
        var coef = 882 + ((730 - 882) * (mA - 0.7) / 0.1);
        CasiRel("aproximado a mano: coeficiente negativo continuo corto = 745.995", Num(la, "ld_coef_ncc"), coef, 1e-9);
        CasiRel("aproximado a mano: el mismo negativo en los dos bordes largos", Num(la, "ld_mu_li"), Num(la, "ld_mu_ls"), 1e-15);
        CasiRel("aproximado a mano: M− = coef·10⁻⁴·wu·a1²", Num(la, "ld_mu_ls") * 1e5, coef * 1e-4 * 885.6 * 3.75 * 3.75 * 100, 1e-9);
    }

    [Seccion(83, "Losa en dos direcciones: muros sobre el tablero (3.4.4.2) y tableros vecinos (3.4.2.1 c y 3.4.3.1)")]
    private static void LdMurosYVecinos()
    {
        // Tres muros en el ejemplo: 1.8 t paralelo al corto, 1.2 t paralelo al largo y uno de 0 (no hay). m = 0.826:
        // factor corto 1.5 + 0.1·(0.026087/0.2) = 1.51304; largo 1.7 − 0.1·(0.026087/0.2) = 1.68696 (tabla 3.4.4.2).
        var conMuros = new DatosLd { Muros = new[] { (1.8, "CORTO"), (1.2, "LARGO"), (0.0, "CORTO") } };
        var (l, r) = LdComparar("dos muros", conMuros);
        var mE = 475.0 / 575;
        CasiRel("dos muros: factor del paralelo al corto = 1.5 + 0.1·(m − 0.8)/0.2", Num(l, "ld_mur1_f"), 1.5 + (0.1 * (mE - 0.8) / 0.2), 1e-12);
        CasiRel("dos muros: factor del paralelo al largo = 1.7 − 0.1·(m − 0.8)/0.2", Num(l, "ld_mur2_f"), 1.7 + (-0.1 * (mE - 0.8) / 0.2), 1e-12);
        CasiRel("dos muros: carga equivalente = Σ W·factor/(4.75·5.75)", Num(l, "ld_cmur"),
            (1800 * (1.5 + (0.1 * (mE - 0.8) / 0.2)) + 1200 * (1.7 + (-0.1 * (mE - 0.8) / 0.2))) / (4.75 * 5.75), 1e-12);
        Igual("dos muros: se revisa 3.4.4.3 y cumple", Txt(l, "ld_rv_muros_est"), "CUMPLE");
        _ = r;

        // Factores fuera de 0.5 a 1.0: con m < 0.5 se usa el de 0.5 (1.3 y 1.8); un tablero alargado de 3 × 7 m (m = 0.407).
        var (lc, _) = LdComparar("muros con m < 0.5", new DatosLd { A1 = 3.0, A2 = 7.0, Muros = new[] { (1.0, "CORTO"), (1.0, "LARGO"), (0.5, "LARGO") } }
            .ConArmado(("ls", 3, 15)));
        CasiRel("muros con m < 0.5: factor del paralelo al corto = 1.3", Num(lc, "ld_mur1_f"), 1.3, 1e-12);
        CasiRel("muros con m < 0.5: factor del paralelo al largo = 1.8", Num(lc, "ld_mur2_f"), 1.8, 1e-12);
        // Y un tablero cuadrado: m = 1, factor 1.6 en los dos sentidos.
        var (lq, _) = LdComparar("muros con m = 1", new DatosLd { A1 = 5.0, A2 = 5.0, Muros = new[] { (1.0, "CORTO"), (2.0, "LARGO"), (0.0, "CORTO") } });
        CasiRel("muros con m = 1: factor 1.6", Num(lq, "ld_mur2_f"), 1.6, 1e-12);

        // Vecino en el borde largo superior (continuo): su negativo 1.0 t·m/m con d = 10.5 cm y a1 = 4.75 m. La diferencia
        // |1.28723 − 1.0| = 0.28723 ≤ 0.5·1.0 (3.4.2.1 c). Monolíticos: se distribuyen 2/3 del desequilibrio con k = d³/a1:
        // k propio = 10.365³/475 = 2.34431, k vecino = 10.5³/475 = 2.43726; el propio queda en 1.28723 − (2/3)(0.28723)(2.34431/4.78157)
        // = 1.19335 y el vecino en 1.0 + (2/3)(0.28723)(2.43726/4.78157) = 1.09761; el borde se diseña con el mayor, 1.19335.
        var conVecino = new DatosLd().ConVecino("ls", 1.0, 10.5, 4.75);
        var (lv, rv) = LdComparar("vecino en el borde largo superior", conVecino);
        var mP = 128_723.33 / 1e5;
        var kP = Math.Pow(13 - 2 - 0.635, 3) / 475;
        var kV = Math.Pow(10.5, 3) / 475;
        var propio = mP - ((2.0 / 3.0) * (mP - 1.0) * kP / (kP + kV));
        CasiRel("vecino: rigidez propia d³/a1 = 10.365³/475", Num(lv, "ld_kp"), kP, 1e-12);
        CasiRel("vecino: el negativo propio tras distribuir 2/3 del desequilibrio = 1.1934 t·m/m", Num(lv, "ld_mp_ls"), propio, 1e-6);
        Check("vecino: el borde se diseña con el mayor de los dos ya distribuidos (el propio)",
            Num(lv, "ld_mu_ls") == Math.Max(Num(lv, "ld_mp_ls"), Num(lv, "ld_mv_ls")) && Num(lv, "ld_mp_ls") > Num(lv, "ld_mv_ls"));
        var (p1, v1) = CoeficientesDeTablero.DistribuirDesequilibrio(rv.Momentos.NegativoLargoSuperior > 0 ? CoeficientesDeTablero.Momentos(LdMotor(conVecino).T).NegativoLargoSuperior : 0,
            kP, 1.0e5, kV, true);
        LdCasi("vecino: la distribución es la de CoeficientesDeTablero.DistribuirDesequilibrio (propio)", Num(lv, "ld_mp_ls") * 1e5, p1);
        LdCasi("vecino: y la del vecino", Num(lv, "ld_mv_ls") * 1e5, v1);
        Igual("vecino: 3.4.2.1 c) cumple", Txt(lv, "ld_rv_vec_ls_est"), "CUMPLE");

        // En el caso II (no monolítico) se distribuye todo el desequilibrio. Un vecino que pide más (2.0 t·m/m contra 1.556 del
        // borde corto derecho, en el caso II) sube el negativo propio; otro que pide menos en el largo superior lo baja.
        var (lv2, _) = LdComparar("vecino mayor, caso II", new DatosLd { Mono = "NO" }.ConVecino("cd", 2.0, 10.0, 4.0).ConVecino("ls", 1.5, 11.0, 5.0));
        Check("vecino mayor, caso II: el negativo de diseño del borde corto derecho sube con el vecino", Num(lv2, "ld_mu_cd") > Num(lv2, "ld_mt_cd"),
            $"{Num(lv2, "ld_mt_cd")} → {Num(lv2, "ld_mu_cd")}");
        CasiRel("vecino mayor, caso II: se distribuye todo el desequilibrio", Num(lv2, "ld_fdist"), 1, 1e-15);

        // Un vecino dado en un borde discontinuo no cuenta (el motor lo ignora): N/A y el negativo de la tabla.
        var (ld, _) = LdComparar("vecino en un borde discontinuo", new DatosLd().ConVecino("li", 0.9, 10.0, 4.5));
        Igual("vecino en un borde discontinuo: N/A", Txt(ld, "ld_rv_vec_li_est"), "N/A");
        CasiRel("vecino en un borde discontinuo: se queda el negativo de la tabla", Num(ld, "ld_mu_li"), Num(ld, "ld_mt_li"), 1e-15);

        // Vecinos en los cuatro bordes de un tablero interior.
        LdComparar("interior con cuatro vecinos", new DatosLd().ConBordes(LdCont, LdCont, LdCont, LdCont).ConArmado(("li", 3, 15), ("ci", 3, 15))
            .ConVecino("ls", 1.2, 10.4, 4.75).ConVecino("li", 0.95, 9.9, 4.2).ConVecino("ci", 0.7, 10.4, 4.75).ConVecino("cd", 0.8, 10.4, 5.0));
    }

    [Seccion(84, "Losa en dos direcciones: casos que NO cumplen (la hoja dice NO CUMPLE donde el motor falla)")]
    private static void LdNoCumple()
    {
        // Viva de 1 200 kg/m² (1 200/462 = 2.6 > 2.5): no se puede usar la tabla 3.4.2.1 (prueba 72).
        var (lp, rp) = LdComparar("viva pesada", new DatosLd { Wm = 1200, W = 600 });
        Check("viva pesada: el motor no deja usar la tabla (3.4.2.1 d)", !LdRev(rp, "Relación carga viva / carga muerta")!.Cumple);
        Igual("viva pesada: la hoja dice NO CUMPLE en 3.4.2.1 d)", Txt(lp, "ld_rv_vm_est"), "NO CUMPLE");
        CasiRel("viva pesada: D/C = (1 200/462)/2.5", Num(lp, "ld_rv_vm"), 1200.0 / 462 / 2.5, 1e-12);
        // En el caso II el límite es 1.5: con Wm = 700 (700/462 = 1.52) tampoco.
        var (lp2, _) = LdComparar("viva pesada, caso II", new DatosLd { Mono = "NO", Wm = 700, W = 300 });
        Igual("viva pesada, caso II: NO CUMPLE con 1.52 > 1.5", Txt(lp2, "ld_rv_vm_est"), "NO CUMPLE");

        // Sin el refuerzo superior de la esquina exterior (prueba 72).
        var (le, re) = LdComparar("sin refuerzo de esquina", new DatosLd().ConArmado(("es", 0, 20)));
        Check("sin refuerzo de esquina: el motor dice «no se colocó»", re.Fallas.Any(f => f.Concepto == "Refuerzo superior de esquina: no se colocó"));
        Igual("sin refuerzo de esquina: la hoja dice NO CUMPLE", Txt(le, "ld_rv_esq_sup_est"), "NO CUMPLE");
        Casi("sin refuerzo de esquina: D/C = 99", Num(le, "ld_rv_esq_sup"), 99, 0);
        Igual("sin refuerzo de esquina: la separación del refuerzo de esquina no aplica", Txt(le, "ld_rv_esq_sep_est"), "N/A");

        // Sin el lecho superior en el borde continuo largo superior (con momento): falta el lecho superior.
        var (ls, rs) = LdComparar("sin lecho superior", new DatosLd().ConArmado(("ls", 0, 15)));
        Check("sin lecho superior: el motor dice que falta", rs.Fallas.Any(f => f.Concepto.Contains("falta el lecho superior", StringComparison.Ordinal)));
        Igual("sin lecho superior: la hoja dice NO CUMPLE en la flexión del borde", Txt(ls, "ld_rv_flex_ls_est"), "NO CUMPLE");
        Igual("sin lecho superior: y N/A en su acero mínimo", Txt(ls, "ld_rv_amin_ls_est"), "N/A");
        // Sin el lecho superior de los bordes largos, los cortos bajan a d = h − r − db/2 (no hay varilla que cruce por fuera).
        CasiRel("sin lecho superior: el corto derecho sigue cruzando el #3 del largo inferior", Num(ls, "ld_d_cd"), 13 - 2 - 0.9525 - 0.47625, 1e-12);

        // Separación de 30 cm en el lecho inferior corto (> 2h = 26) y acero mínimo con h = 20 y #3 @ 25 (2.85 < 3.6 cm²/m).
        var (lsep, _) = LdComparar("separación grande", new DatosLd().ConArmado(("ic", 3, 30)));
        Igual("separación grande: NO CUMPLE la separación (6.7.7.2.2)", Txt(lsep, "ld_rv_sep_ic_est"), "NO CUMPLE");
        Igual("separación grande: y sí el acero mínimo (2.375 ≥ 2.34)", Txt(lsep, "ld_rv_amin_ic_est"), "CUMPLE");
        var (lmin, _) = LdComparar("acero mínimo", new DatosLd { H = 20 }.ConArmado(("ic", 3, 25), ("il", 3, 25), ("li", 3, 25), ("ci", 3, 25)));
        Igual("acero mínimo: NO CUMPLE 0.0018·b·h en el positivo corto", Txt(lmin, "ld_rv_amin_ic_est"), "NO CUMPLE");

        // Exposición C con f'c 250 (la tabla no tiene valor: se toma 70 mm): 0.75·7 = 5.25 cm > 2.
        var (lr, _) = LdComparar("exposición C", new DatosLd { Exp = "C" });
        CasiRel("exposición C: recubrimiento mínimo = 5.25 cm", Num(lr, "ld_rmin"), 5.25, 1e-12);
        Igual("exposición C: NO CUMPLE", Txt(lr, "ld_rv_rec_est"), "NO CUMPLE");

        // Un muro de 20 t: carga lineal 20 000/(4.75·5.75) = 732 kg/m² contra la total 312 + 150 + 732 + 190 = 1 384: 0.53 > 0.5.
        var (lmu, _) = LdComparar("muro pesado", new DatosLd { Muros = new[] { (20.0, "LARGO"), (0.0, "CORTO"), (0.0, "CORTO") } }.ConArmado(("ls", 4, 10), ("cd", 4, 12.5)));
        Igual("muro pesado: NO CUMPLE 3.4.4.3", Txt(lmu, "ld_rv_muros_est"), "NO CUMPLE");

        // Mucho acero arriba (#6 @ 10, 28.5 cm²/m en 13 cm): el acero no fluye (c de la cuadrática) y la sección no queda controlada
        // por tensión (FR < 0.9).
        var (lt, rt) = LdComparar("sección no controlada por tensión", new DatosLd().ConArmado(("ls", 6, 10)));
        Igual("sección no controlada por tensión: NO CUMPLE", Txt(lt, "ld_rv_et_ls_est"), "NO CUMPLE");
        Check("sección no controlada por tensión: FR < 0.9 en la hoja", Num(lt, "ld_fr_ls") < 0.9, Num(lt, "ld_fr_ls").ToString(CultureInfo.InvariantCulture));
        _ = rt;

        // Tablero de 10 cm con carga pesada de bodega: no alcanzan la flexión ni el cortante, y la flecha no cumple.
        var (lf, rf) = LdComparar("losa delgada y cargada", new DatosLd { H = 10, Cma = 400, Wm = 500, W = 300, Dana = "SI" });
        Check("losa delgada y cargada: el motor falla la flexión", rf.Fallas.Any(f => f.Concepto.StartsWith("Flexión", StringComparison.Ordinal)));
        Igual("losa delgada y cargada: la flecha NO CUMPLE", Txt(lf, "ld_rv_fl_est"), "NO CUMPLE");
        var (lv, rv) = LdComparar("cortante", new DatosLd { H = 10, Cma = 1500, Wm = 1000, W = 500 }.ConArmado(("ls", 4, 10), ("cd", 4, 10), ("ic", 4, 10)));
        Check("cortante: el motor falla el cortante", !LdRev(rv, "Cortante a d del paño")!.Cumple);
        Igual("cortante: la hoja dice NO CUMPLE", Txt(lv, "ld_rv_v_est"), "NO CUMPLE");

        // Diferencia de negativos con el vecino de más de 50 %: el propio 0.968 t·m/m en el corto derecho y el vecino 0.4.
        var (ln, _) = LdComparar("vecino muy distinto", new DatosLd().ConVecino("cd", 0.4, 9.0, 3.5));
        Igual("vecino muy distinto: NO CUMPLE 3.4.2.1 c)", Txt(ln, "ld_rv_vec_cd_est"), "NO CUMPLE");
    }

    [Seccion(85, "Losa en dos direcciones: espesor mínimo y flecha (αfm, vigas de borde, elementos que se dañan, Clase 2, fy, f'c de Clase 1B)")]
    private static void LdFlechas()
    {
        // h = 15 ≥ 13.49: el espesor exime de calcular la flecha y, sin elementos que se dañen, es informativa (N/A).
        var (le, re) = LdComparar("espesor que exime", new DatosLd { H = 15 });
        Check("espesor que exime: el motor no la revisa", !re.Revisiones.Any(x => x.Concepto.StartsWith("Flecha", StringComparison.Ordinal)));
        Igual("espesor que exime: la hoja dice N/A", Txt(le, "ld_rv_fl_est"), "N/A");
        Check("espesor que exime: la D/C de la flecha se ve (informativa)", Num(le, "ld_rv_fl") > 0 && Txt(le, "ld_tx_gob").Contains("flecha informativa", StringComparison.Ordinal),
            Txt(le, "ld_tx_gob"));
        // Con muros divisorios que se dañan, se revisa siempre (contra 0.3 + 500/480).
        var (ld, _) = LdComparar("espesor que exime, con elementos que se dañan", new DatosLd { H = 15, Dana = "SI" });
        Igual("con elementos que se dañan: se revisa", Txt(ld, "ld_revfl"), "SI");
        CasiRel("con elementos que se dañan: límite 0.3 + 500/480", Num(ld, "ld_fl_lim"), 0.3 + 500.0 / 480, 1e-12);

        // αfm ≤ 0.2: no hay espesor mínimo de la tabla 6.7.3.1.2 (aplica la 6.7.3.1.1 de losas planas): la flecha calculada rige.
        var (l02, _) = LdComparar("αfm = 0.2", new DatosLd { Afm = 0.2, H = 16 });
        Igual("αfm = 0.2: la flecha rige", Txt(l02, "ld_revfl"), "SI");
        // 0.2 < αfm ≤ 2: Ln(0.8 + fy/14 000)/(36 + 5β(αfm − 0.2)) ≥ 13 = 575·1.1/(36 + 5·1.21053·0.8) = 15.49 cm.
        var (l1, _) = LdComparar("αfm = 1.0", new DatosLd { Afm = 1.0 });
        CasiRel("αfm = 1.0: h mín = 575·1.1/(36 + 5β·0.8)", Num(l1, "ld_hmin"), 575 * 1.1 / (36 + 5 * (575.0 / 475) * 0.8), 1e-12);
        var (l13, _) = LdComparar("αfm = 1.5 con claros cortos (rige 13 cm)", new DatosLd { Afm = 1.5, A1 = 3.0, A2 = 3.5 });
        CasiRel("αfm = 1.5 con claros cortos: h mín = 13 cm", Num(l13, "ld_hmin"), 13, 1e-12);
        // Bordes discontinuos sin viga de borde con αf ≥ 0.8: +10 % (6.7.3.1.2.1).
        var (lb, _) = LdComparar("sin vigas de borde rígidas", new DatosLd { Vbr = "NO" });
        CasiRel("sin vigas de borde rígidas: h mín × 1.1", Num(lb, "ld_hmin"), 1.1 * 575 * 1.1 / (36 + 9 * 575.0 / 475), 1e-12);
        // Un tablero interior no tiene bordes discontinuos: el 10 % no aplica.
        var (li, _) = LdComparar("interior sin vigas de borde rígidas", new DatosLd { Vbr = "NO" }.ConBordes(LdCont, LdCont, LdCont, LdCont).ConArmado(("li", 3, 15), ("ci", 3, 15)));
        CasiRel("interior sin vigas de borde rígidas: sin el 10 %", Num(li, "ld_f10"), 1, 1e-15);

        // Concreto Clase 2 con agregado basáltico, fy = 5 000, 12 meses de carga sostenida: Ec = 8 000√f'c, ff = 0.9·1.4√f'c,
        // ξ = 2·1.4 = 2.8, εty = fy/Es y el factor 0.8 + fy/14 000.
        var (lc, _) = LdComparar("Clase 2, fy = 5 000, 12 meses", new DatosLd { Clase = "CLASE 2", Agr = "BASÁLTICO", Fy = 5000, Meses = 12, H = 14 });
        CasiRel("Clase 2: ξ = 2·1.4 = 2.8 (tabla 13.4.4.1 y 13.4.4.2)", Num(lc, "ld_fl_xi"), 2.8, 1e-12);
        CasiRel("Clase 2: Ec = 8 000√250", Num(lc, "ld_Ec"), 8000 * Math.Sqrt(250), 1e-12);
        CasiRel("fy = 5 000: εty = 0.0025", Num(lc, "ld_ety"), 0.0025, 1e-12);
        // Concreto de 450 kg/cm² (Clase 1B): β1 = 1.05 − 450/1 400, Ec = 8 500√f'c + 110 000, columna de 400 en la tabla 4.13.3.1; 8 meses.
        var (lb1, _) = LdComparar("f'c = 450 (Clase 1B), 8 meses", new DatosLd { Fc = 450, Meses = 8, Exp = "B1" });
        CasiRel("Clase 1B: β1 = 1.05 − 450/1 400", Num(lb1, "ld_b1"), 1.05 - 450.0 / 1400, 1e-12);
        CasiRel("8 meses: ξ = 1.2 + 0.2·2/6", Num(lb1, "ld_fl_xi"), 1.2 + 0.2 * 2 / 6, 1e-12);
        // Basalto en Clase 1A: Ec = 11 000√f'c; 3 meses o menos: ξ = 1.
        LdComparar("basalto, 2 meses", new DatosLd { Agr = "BASÁLTICO", Meses = 2 });
    }

    [Seccion(86, "Losa en dos direcciones: casos raros sin errores y la interpolación de la tabla 3.4.2.1 en m")]
    private static void LdRaros()
    {
        // m < 0.5 (3 × 7 m: m = 2.75/6.75 = 0.407): avisa que conviene diseñar en una dirección e interpola entre m = 0 y 0.5.
        var (lm, rm) = LdComparar("m < 0.5", new DatosLd { A1 = 3.0, A2 = 7.0 }.ConArmado(("ls", 3, 15)));
        Check("m < 0.5: avisa como el motor (6.6)", Txt(lm, "ld_av_m").Contains("una dirección", StringComparison.Ordinal)
            && rm.Avisos.Any(a => a.Contains("< 0.5", StringComparison.Ordinal)), Txt(lm, "ld_av_m"));
        // Un tablero muy alargado (1 × 10 m: m = 0.077) y uno cuadrado (m = 1).
        LdComparar("m muy chico", new DatosLd { A1 = 1.0, A2 = 10.0 });
        var (lq, _) = LdComparar("cuadrado", new DatosLd { A1 = 5.5, A2 = 5.5 });
        CasiRel("cuadrado: m = 1", Num(lq, "ld_m"), 1, 1e-15);

        // a1 > a2: la hoja no da errores y dice NO CUMPLE en a1 ≤ a2; el motor (que antes lanzaba ArgumentException)
        // también: devuelve esa sola revisión, que no cumple, y no revisa lo demás.
        var d = new DatosLd { A1 = 6.0, A2 = 5.0 };
        var l = LdLibro(d);
        var errores = l.ValoresDeFormulas(HojaLd).Concat(l.ValoresDeFormulas("FLECHAS")).Count(kv => kv.Value is ErrorExcel e && e.Texto != "#N/A");
        Check("a1 > a2: ninguna fórmula da error", errores == 0, $"{errores} con error");
        Igual("a1 > a2: NO CUMPLE a1 ≤ a2", Txt(l, "ld_rv_claros_est"), "NO CUMPLE");
        Igual("a1 > a2: estado global NO CUMPLE", Txt(l, "ld_estado"), "NO CUMPLE");
        var (tInv, aInv) = LdMotor(d);
        var rInv = DisenoDeLosaPerimetral.Revisar(tInv, aInv);
        Check("a1 > a2: el motor tampoco lo acepta (NO CUMPLE a1 ≤ a2, sin excepción)",
            !rInv.Cumple && rInv.Revisiones.Count == 1 && rInv.Revisiones[0].Concepto.StartsWith("Claro corto no mayor que el claro largo", StringComparison.Ordinal),
            string.Join("; ", rInv.Revisiones));
        CasiRel("a1 > a2: D/C del motor = a1/a2", rInv.Revisiones[0].Indice, tInv.ClaroCorto / tInv.ClaroLargo, 1e-12);
        Check("a1 > a2: Disenar tampoco lanza y dice lo mismo", !DisenoDeLosaPerimetral.Disenar(tInv).Cumple);

        // Sin carga viva, y con Wm sin la viva media (avisa que la diferida es solo con la muerta).
        LdComparar("sin carga viva", new DatosLd { Wm = 0, W = 0 });
        var (lw, rw) = LdComparar("sin viva media", new DatosLd { W = 0 });
        Check("sin viva media: avisa como el motor", Txt(lw, "ld_av_w").StartsWith("No se dio la carga viva media", StringComparison.Ordinal)
            && rw.Avisos.Any(a => a.StartsWith("No se dio la carga viva media", StringComparison.Ordinal)), Txt(lw, "ld_av_w"));

        // Caso II aislado sin lecho superior en ningún borde (todos los negativos son 0): no hay revisiones de los bordes.
        var (la, _) = LdComparar("aislado en caso II sin lecho superior", new DatosLd { Mono = "NO" }.ConBordes(LdDisc, LdDisc, LdDisc, LdDisc)
            .ConArmado(("ls", 0, 20), ("li", 0, 20), ("ci", 0, 20), ("cd", 0, 20)));
        Igual("aislado en caso II: N/A en la flexión de un borde sin momento ni acero", Txt(la, "ld_rv_flex_ci_est"), "N/A");
        Igual("aislado en caso II: cuatro esquinas exteriores", (int)Num(la, "ld_nesq"), 4);
        // Con un lecho superior en un borde sin momento (caso II): se revisa la flexión (0 ≤ MR), el mínimo y la separación, no εt.
        var (la2, _) = LdComparar("lecho superior sin momento", new DatosLd { Mono = "NO" }.ConBordes(LdDisc, LdDisc, LdDisc, LdDisc).ConArmado(("li", 3, 20)));
        Igual("lecho superior sin momento: εt N/A", Txt(la2, "ld_rv_et_li_est"), "N/A");
        Igual("lecho superior sin momento: la flexión cumple", Txt(la2, "ld_rv_flex_li_est"), "CUMPLE");

        // La varilla borrada (celda vacía) en un lecho superior: no lleva, como NINGUNA.
        var lvac = LdLibro(new DatosLd());
        Escribir(lvac, "ld_var_cd", "");
        Casi("varilla vacía: As del borde corto derecho = 0", Num(lvac, "ld_as_cd"), 0, 1e-15);
        Igual("varilla vacía: falta el lecho superior (hay momento)", Txt(lvac, "ld_rv_flex_cd_est"), "NO CUMPLE");
        Check("varilla vacía: ninguna fórmula da error",
            lvac.ValoresDeFormulas(HojaLd).Concat(lvac.ValoresDeFormulas("FLECHAS")).All(kv => kv.Value is not ErrorExcel e || e.Texto == "#N/A"));
        // Sin ninguna carga (ni peso propio): la hoja no da errores, y el motor (que antes dividía entre wu = 0 y daba
        // NaN en la relación viva/muerta y en la flecha, que así no cumplían) da lo mismo que la hoja.
        var lcero = LdLibro(new DatosLd { Gc = 0, Cma = 0, Wm = 0, W = 0 });
        Check("sin ninguna carga: ninguna fórmula da error",
            lcero.ValoresDeFormulas(HojaLd).Concat(lcero.ValoresDeFormulas("FLECHAS")).All(kv => kv.Value is not ErrorExcel e || e.Texto == "#N/A"));
        Casi("sin ninguna carga: Mu = 0", Num(lcero, "ld_mu_ic"), 0, 1e-15);
        var (_, rcero) = LdComparar("sin ninguna carga", new DatosLd { Gc = 0, Cma = 0, Wm = 0, W = 0 });
        Check("sin ninguna carga: el motor no da NaN", rcero.Revisiones.All(x => !double.IsNaN(x.Valor)) && rcero.Deflexion is { } fl && double.IsFinite(fl.Total),
            string.Join("; ", rcero.Revisiones.Where(x => double.IsNaN(x.Valor))));

        // Separación 0 en un lecho superior (el usuario la borra): sin lecho, sin #¡DIV/0!.
        var (ls0, _) = LdComparar("separación 0 arriba", new DatosLd().ConArmado(("cd", 3, 0)));
        Casi("separación 0 arriba: As = 0", Num(ls0, "ld_as_cd"), 0, 1e-15);
        // Esquinas no restringidas: no hay refuerzo de esquina que revisar.
        var (lnr, _) = LdComparar("esquinas no restringidas", new DatosLd { Esqr = "NO" }.ConArmado(("es", 0, 20)));
        Igual("esquinas no restringidas: N/A", Txt(lnr, "ld_rv_esq_sup_est"), "N/A");
        // Sin ancho de apoyos (claros de cálculo entre ejes), losa gruesa con λs < 1 (d > 25 cm), malla inferior adicional de esquina.
        LdComparar("sin ancho de apoyos", new DatosLd { B = 0 });
        var (lg, _) = LdComparar("losa gruesa", new DatosLd { H = 32, A1 = 8.0, A2 = 9.0, Wm = 500 }.ConArmado(("ic", 5, 15), ("il", 5, 15), ("ls", 6, 15), ("cd", 6, 15),
            ("li", 5, 20), ("ci", 5, 20), ("es", 5, 15), ("ei", 4, 20)));
        Check("losa gruesa: λs < 1", Num(lg, "ld_lams") < 1, Num(lg, "ld_lams").ToString(CultureInfo.InvariantCulture));
        // Varillas grandes que cambian los peraltes de cruce (#5 arriba en los bordes largos, #4 en los cortos).
        LdComparar("varillas distintas", new DatosLd().ConArmado(("ic", 4, 25), ("il", 3, 15), ("ls", 5, 25), ("li", 4, 20), ("ci", 4, 20), ("cd", 3, 12.5)));

        // La interpolación en m, en los siete tipos y los dos casos: sin ancho de apoyos (m = a1/a2 exacto), con m en los valores de
        // la tabla y entre ellos, los seis coeficientes de la hoja son los de CoeficientesDeTablero.Coeficiente.
        var configs = new[]
        {
            (LdCont, LdCont, LdCont, LdCont), (LdCont, LdCont, LdDisc, LdCont), (LdDisc, LdCont, LdCont, LdCont), (LdCont, LdDisc, LdDisc, LdCont),
            (LdCont, LdDisc, LdDisc, LdDisc), (LdDisc, LdDisc, LdCont, LdDisc), (LdDisc, LdDisc, LdDisc, LdDisc), (LdCont, LdCont, LdDisc, LdDisc), (LdDisc, LdDisc, LdCont, LdCont)
        };
        var lib = Calculo(LibroLosaDosDirecciones);
        Escribir(lib, "ld_b", 0.0);
        Escribir(lib, "ld_a2", 5.0);
        var malas = new List<string>();
        var n = 0;

        foreach (var (bls, bli, bci, bcd) in configs)
        {
            Escribir(lib, "ld_ls", bls);
            Escribir(lib, "ld_li", bli);
            Escribir(lib, "ld_ci", bci);
            Escribir(lib, "ld_cd", bcd);
            var disc = new List<BordeDeTablero>();
            if (bls == LdDisc) { disc.Add(BordeDeTablero.LargoSuperior); }
            if (bli == LdDisc) { disc.Add(BordeDeTablero.LargoInferior); }
            if (bci == LdDisc) { disc.Add(BordeDeTablero.CortoIzquierdo); }
            if (bcd == LdDisc) { disc.Add(BordeDeTablero.CortoDerecho); }
            var (tipo, _) = CoeficientesDeTablero.Clasificar(disc);

            foreach (var mono in new[] { "SI", "NO" })
            {
                Escribir(lib, "ld_mono", mono);

                foreach (var a1 in new[] { 0.5, 1.75, 2.5, 2.75, 3.0, 3.3, 3.5, 3.85, 4.0, 4.4, 4.5, 4.75, 4.99, 5.0 })
                {
                    Escribir(lib, "ld_a1", a1);
                    var m = a1 / 5.0;

                    for (var renglon = 0; renglon < 6; renglon++)
                    {
                        var motor = CoeficientesDeTablero.Coeficiente(tipo, (MomentoDeTablero)renglon, m, mono == "SI") ?? 0;
                        var hoja = Num(lib, $"ld_coef_{LdCoeficientes[renglon]}");
                        n++;

                        if (!(Math.Abs(hoja - motor) <= 1e-9 * Math.Max(1, Math.Abs(motor))))
                        {
                            malas.Add(string.Create(CultureInfo.InvariantCulture, $"{tipo}/{(MomentoDeTablero)renglon}/m={m}/{mono}: {hoja} y {motor}"));
                        }
                    }
                }
            }
        }

        Check($"interpolación en m: los {n} coeficientes de la hoja son los del motor (9 tableros × 2 casos × 14 valores de m × 6 renglones)",
            malas.Count == 0, string.Join("; ", malas.Take(6)));
    }
}
