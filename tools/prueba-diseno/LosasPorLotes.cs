using CadLink.Diseno;
using CadLink.Diseno.Concreto.Losas;

namespace CadLink.Pruebas.Diseno;

// ============================================================================
//  RONDA 27: LOS TABLEROS DE UN MODELO DISEÑADOS POR LOTES Y LA LOSA NERVADA DEL LIBRO DEL USUARIO
//
//  - La geometría: el rectángulo de un área, partir un área grande por sus trabes, la continuidad de los bordes.
//  - El lote de losa maciza: el tablero de esquina de 5 × 6 m de la hoja LOSA EN DOS DIRECCIONES (los valores que guardó
//    el libro «LOSA EN DOS DIRECCIONES - NTC 2023.xlsx» en C127 a C178), leído como parte de una cuadrícula de 2 × 2
//    tableros; la distribución del desequilibrio con un vecino distinto (3.4.3.1) y los tableros iguales.
//  - La losa nervada: el libro «LOSA NERVADA 2D SIN CAPITEL - NTC 2023.xlsx» con sus datos de ejemplo, comparado con lo que
//    Excel guardó en cada celda (GEOMETRIA, FLEXION, CORTANTE y el conteo de RESUMEN), y la propuesta de varillas.
// ============================================================================

internal static partial class Programa
{
    private static TableroEnPlanta LpRect(string id, double x0, double y0, double x1, double y1, string piso = "N1") =>
        new()
        {
            Id = id, Piso = piso, X0 = x0, Y0 = y0, X1 = x1, Y1 = y1, Espesor = 13,
            Poligono = new[] { new PuntoEnPlanta(x0, y0), new PuntoEnPlanta(x1, y0), new PuntoEnPlanta(x1, y1), new PuntoEnPlanta(x0, y1) },
        };

    private static readonly ParametrosDeTableros LpParametros = new() { AnchoDeApoyos = 25, Recubrimiento = 2, AlfaFm = 2.5 };

    private static List<TableroDelLote> LpLote(IReadOnlyList<TableroEnPlanta> ts)
    {
        var c = GeometriaDeTableros.Continuidad(ts);
        return ts.Select(t => new TableroDelLote
        {
            Planta = t,
            CargaMuerta = 150,
            CargaViva = 190,
            CargaVivaMedia = 80,
            Discontinuos = c[t.Id].Where(b => !b.Value.Continuo).Select(b => b.Key).ToHashSet(),
            Vecinos = c[t.Id].Where(b => b.Value.Continuo && b.Value.Vecino is not null).ToDictionary(b => b.Key, b => b.Value.Vecino!),
            Parametros = LpParametros,
        }).ToList();
    }

    [Seccion(76, "Losas por lotes (ronda 27): la geometría de los tableros del modelo")]
    private static void LpGeometria()
    {
        var r = GeometriaDeTableros.Rectangulo(new[] { new PuntoEnPlanta(0, 0), new PuntoEnPlanta(6, 0), new PuntoEnPlanta(6, 5), new PuntoEnPlanta(0, 5) });
        Check("un rectángulo con los lados en X y Y es rectangular", r.Rectangular && r.X1 == 6 && r.Y1 == 5);
        var trapecio = GeometriaDeTableros.Rectangulo(new[] { new PuntoEnPlanta(0, 0), new PuntoEnPlanta(6, 0), new PuntoEnPlanta(5, 5), new PuntoEnPlanta(0, 5) });
        Check("un trapecio no es rectangular: se usa el rectángulo que lo contiene (6 × 5)", !trapecio.Rectangular && trapecio.X1 == 6 && trapecio.Y1 == 5);
        var ele = GeometriaDeTableros.Rectangulo(new[]
        {
            new PuntoEnPlanta(0, 0), new PuntoEnPlanta(6, 0), new PuntoEnPlanta(6, 2), new PuntoEnPlanta(3, 2), new PuntoEnPlanta(3, 5), new PuntoEnPlanta(0, 5),
        });
        Check("una L (lados en X y Y, 70 % de su caja) no es rectangular", !ele.Rectangular);

        // Un área de 12 × 10 m dibujada de un solo trazo sobre una trabe en x = 6 (de lado a lado) y otra en y = 5; una tercera que
        // no cruza toda el área (x = 3, de y = 0 a 4) no la parte.
        var grande = LpRect("A1", 0, 0, 12, 10);
        var trozos = GeometriaDeTableros.Partir(grande, new[]
        {
            new ApoyoEnPlanta(new PuntoEnPlanta(6, -0.2), new PuntoEnPlanta(6, 10.2), "N1"),
            new ApoyoEnPlanta(new PuntoEnPlanta(0, 5), new PuntoEnPlanta(12, 5), "N1"),
            new ApoyoEnPlanta(new PuntoEnPlanta(3, 0), new PuntoEnPlanta(3, 4), "N1"),
            new ApoyoEnPlanta(new PuntoEnPlanta(0, 0), new PuntoEnPlanta(12, 0), "N1"),
        });
        Igual("el área se parte en 4 tableros por las dos trabes que la cruzan (la del borde y la corta no cuentan)", trozos.Count, 4);
        Check("de 6 × 5 m cada uno, llamados A1-1 a A1-4", trozos.All(t => Math.Abs(t.LadoX - 6) < 1e-9 && Math.Abs(t.LadoY - 5) < 1e-9)
                                                          && string.Join(",", trozos.Select(t => t.Id)) == "A1-1,A1-2,A1-3,A1-4");

        // La continuidad: una cuadrícula de 2 × 2 y un tablero de otro piso encima (no cuenta).
        var ts = trozos.Append(LpRect("otro piso", 12, 0, 18, 5, "N2")).ToList();
        var c = GeometriaDeTableros.Continuidad(ts);
        var sw = c["A1-1"];
        Check("el tablero suroeste: sur y oeste discontinuos, norte y este continuos",
            !sw[LadoEnPlanta.Sur].Continuo && !sw[LadoEnPlanta.Oeste].Continuo && sw[LadoEnPlanta.Norte].Continuo && sw[LadoEnPlanta.Este].Continuo);
        Igual("su vecino al este es A1-2", sw[LadoEnPlanta.Este].Vecino, "A1-2");
        Check("el tablero de otro piso no hace continuo el borde este de A1-2", !c["A1-2"][LadoEnPlanta.Este].Continuo);

        // Medio borde compartido: continuo con la mitad; con menos de la mitad, discontinuo.
        var c2 = GeometriaDeTableros.Continuidad(new[] { LpRect("a", 0, 0, 6, 5), LpRect("b", 6, 0, 9, 2.6) });
        Check("un vecino que comparte 2.6 de 5 m (52 %) hace continuo el borde", c2["a"][LadoEnPlanta.Este].Continuo);
        var c3 = GeometriaDeTableros.Continuidad(new[] { LpRect("a", 0, 0, 6, 5), LpRect("b", 6, 0, 9, 2.4) });
        Check("con 2.4 de 5 m (48 %) el borde es discontinuo", !c3["a"][LadoEnPlanta.Este].Continuo);

        // Los bordes de la tabla 3.4.2.1 según el lado en planta.
        Igual("largo en X: el sur es el largo inferior", GeometriaDeTableros.Borde(true, LadoEnPlanta.Sur), BordeDeTablero.LargoInferior);
        Igual("largo en Y: el oeste es el largo superior", GeometriaDeTableros.Borde(false, LadoEnPlanta.Oeste), BordeDeTablero.LargoSuperior);
        Igual("y de regreso", GeometriaDeTableros.Lado(false, BordeDeTablero.CortoDerecho), LadoEnPlanta.Norte);
    }

    [Seccion(77, "Losas por lotes (ronda 27): 2 × 2 tableros de 6 × 5 m contra la hoja LOSA EN DOS DIRECCIONES")]
    private static void LpLoteMacizo()
    {
        var ts = new[] { LpRect("SO", 0, 0, 6, 5), LpRect("SE", 6, 0, 12, 5), LpRect("NO", 0, 5, 6, 10), LpRect("NE", 6, 5, 12, 10) };
        var res = DisenoDeTableros.Disenar(LpLote(ts));
        var so = res.First(r => r.Datos.Planta.Id == "SO");
        var m = so.Resultado.Momentos;

        // El libro (datos de ejemplo: 5 × 6 m, b = 25, h = 13, caso I, bordes largo inferior y corto izquierdo discontinuos, CM 150,
        // Wm 190): C101 wu = 885.6; C127 a C178 en t-m/m.
        Check("el suroeste es el tablero de esquina de la hoja (largo inferior y corto izquierdo discontinuos)",
            so.Tablero.EsDiscontinuo(BordeDeTablero.LargoInferior) && so.Tablero.EsDiscontinuo(BordeDeTablero.CortoIzquierdo) && so.Tablero.BordesDiscontinuos.Count == 2);
        CasiRel("wu = 885.6 kg/m² (C101)", m.CargaUltima, 885.6, 1e-9);
        CasiRel("M+ corto = 0.658690 t-m/m (C173)", m.PositivoCorto / 1e5, 0.6586895465217392, 1e-9);
        CasiRel("M+ largo = 0.568165 t-m/m (C174)", m.PositivoLargo / 1e5, 0.5681653434782609, 1e-9);
        CasiRel("M− borde largo superior (continuo) = 1.287233 t-m/m (C175; el vecino NO da lo mismo: no hay desequilibrio)", m.NegativoLargoSuperior / 1e5, 1.287233317173913, 1e-9);
        CasiRel("M− borde largo inferior (discontinuo) = 0.483375 t-m/m (C176)", m.NegativoLargoInferior / 1e5, 0.48337491913043484, 1e-9);
        CasiRel("M− borde corto izquierdo (discontinuo) = 0.524380 t-m/m (C177)", m.NegativoCortoIzquierdo / 1e5, 0.5243801243478261, 1e-9);
        CasiRel("M− borde corto derecho (continuo, vecino SE igual) = 0.968140 t-m/m (C178)", m.NegativoCortoDerecho / 1e5, 0.9681398452173913, 1e-9);
        Check("revisa 3.4.2.1 c) con sus dos vecinos (diferencia 0)",
            so.Resultado.Revisiones.Count(r => r.Concepto.StartsWith("Diferencia de negativos con el tablero vecino", StringComparison.Ordinal)) == 2
            && so.Resultado.Revisiones.Where(r => r.Concepto.StartsWith("Diferencia", StringComparison.Ordinal)).All(r => Math.Abs(r.Valor) < 1e-6));
        // El d del lecho inferior corto con el #3 que propone: 13 − 2 − 0.476 = 10.524 (C203).
        Casi("d del lecho inferior corto = 10.524 cm (C203)", so.Resultado.DCortoInferior, 10.52375, 1e-9);
        Check("los cuatro cumplen (la flecha no cuenta: va en la hoja FLECHAS)", res.All(r => r.Cumple), string.Join("; ", res.SelectMany(r => r.Revisiones.Where(x => !x.Cumple))));
        // h = 13 < h mín = 13.488 (tabla 6.7.3.1.2): hay que revisar la flecha en la hoja FLECHAS.
        Check("h = 13 cm < h mín 13.49: pide revisar la flecha en la hoja FLECHAS", res.All(r => r.RequiereFlecha));
        Check("y la flecha no entra en las revisiones del lote", res.All(r => r.Revisiones.All(x => !x.Concepto.StartsWith("Flecha", StringComparison.Ordinal))));

        // Un vecino distinto: el SE de 4 × 5 m (m = 0.8) tiene otro negativo en el borde común; 3.4.3.1 reparte 2/3 del desequilibrio
        // con rigideces d³/a1 y cada borde queda con el mayor de los dos.
        var ts2 = new[] { LpRect("SO", 0, 0, 6, 5), LpRect("SE", 6, 0, 10, 5) };
        var lote2 = LpLote(ts2);
        var res2 = DisenoDeTableros.Disenar(lote2);
        var tSo = lote2[0].Tablero();
        var tSe = lote2[1].Tablero();
        var mSo = CoeficientesDeTablero.Momentos(tSo);
        var mSe = CoeficientesDeTablero.Momentos(tSe);
        // En SO el borde común es el este (corto derecho, el largo va en X); en SE, de 4 × 5, el largo va en Y: su oeste es el largo superior.
        var bSo = GeometriaDeTableros.Borde(true, LadoEnPlanta.Este);
        var bSe = GeometriaDeTableros.Borde(false, LadoEnPlanta.Oeste);
        Igual("en SE (4 × 5, largo en Y) el borde común es el largo superior", bSe, BordeDeTablero.LargoSuperior);
        var d = 13 - 2 - 0.635;
        var (p, v) = CoeficientesDeTablero.DistribuirDesequilibrio(mSo.Negativo(bSo), d * d * d / tSo.A1, mSe.Negativo(bSe), d * d * d / tSe.A1, true);
        CasiRel("SO diseña el borde común con el mayor de los dos negativos distribuidos (3.4.3.1)", res2[0].Resultado.Momentos.Negativo(bSo), Math.Max(p, v), 1e-9);
        Check("y lo avisa", res2[0].Resultado.Avisos.Any(a => a.Contains("3.4.3.1", StringComparison.Ordinal)));

        // Los iguales: una fila de 4 tableros de 6 × 5; el segundo y el tercero son iguales (norte y sur discontinuos, este y oeste
        // continuos, los mismos vecinos); los de las puntas son espejo y van aparte.
        var fila = Enumerable.Range(0, 4).Select(i => LpRect("F" + (i + 1), 6 * i, 0, 6 * (i + 1), 5)).ToList();
        var grupos = DisenoDeTableros.Agrupar(DisenoDeTableros.Disenar(LpLote(fila)));
        Igual("4 tableros en fila: 3 tipos", grupos.Count, 3);
        Check("F2 y F3 en el mismo tipo", grupos.Any(g => g.Tableros.Select(t => t.Datos.Planta.Id).SequenceEqual(new[] { "F2", "F3" })));

        // Lo que cambia el usuario: un espesor de 15 cm ya no pide flecha y da otro grupo; las varillas solo del #4.
        var conH = LpLote(ts).Select(t => t.Planta.Id == "SO" ? t with { Parametros = LpParametros with { Espesor = 15, Varillas = new[] { 4.0 } } } : t).ToList();
        var r15 = DisenoDeTableros.Disenar(conH).First(r => r.Datos.Planta.Id == "SO");
        Check("con h = 15 cm (≥ 13.49) ya no pide revisar la flecha", !r15.RequiereFlecha);
        Check("y con solo #4 todas sus mallas son #4", new[] { r15.Resultado.Armado.InferiorCorto, r15.Resultado.Armado.InferiorLargo }.All(x => x.Varilla.Octavos == 4));
    }

    private static readonly TableroNervado LpNervadaDelLibro = new();

    [Seccion(78, "Losa nervada (ronda 27): el libro LOSA NERVADA 2D SIN CAPITEL con sus datos de ejemplo, celda por celda")]
    private static void LpNervada()
    {
        var r = DisenoDeLosaNervada.Revisar(LpNervadaDelLibro);
        // Lo que guardó Excel en el libro (la plantilla de Plantillas/Hojas).
        var esperado = new (string Celda, string Que, double Valor)[]
        {
            ("GEOMETRIA!C28", "teq", 14.64), ("GEOMETRIA!C31", "h de igual inercia", 21.673412757977719), ("GEOMETRIA!C55", "h mín", 36.363636363636367),
            ("GEOMETRIA!C60", "peso propio", 353.36), ("GEOMETRIA!C68", "wu", 1341.3679999999999), ("GEOMETRIA!C69", "Δw maciza", 368.64),
            ("X.Mo", "Mo en X (FLEXION C23)", 176162.61060608004), ("X.colNeg.Mu", "Mu nervadura de columna, negativo X (C33)", 11323.743759291143),
            ("X.colNeg.DC", "su D/C (C40: no resiste)", 99), ("X.colPos.Mu", "C42", 4877.920388617722), ("X.colPos.MR", "MR T (C47)", 3998.1533718494111),
            ("X.colPos.DC", "C49", 1.2266259879104222), ("X.cenNeg.Mu", "C51", 2398.3264262305634), ("X.cenNeg.DC", "C58", 0.66262164414057279),
            ("X.cenPos.Mu", "C60", 2066.250459521716), ("X.cenPos.DC", "C67", 0.51680119979137717), ("X.maciza.Mu", "C74", 85879.272670464023),
            ("X.maciza.MR", "C79", 27886.792159839006), ("X.maciza.DC", "C81", 3.284936223363343), ("Y.Mo", "Mo en Y (C87)", 228891.03552),
            ("Y.colNeg.Mu", "C97", 14713.13025), ("Y.colPos.Mu", "C106", 6337.9637999999995), ("Y.colPos.DC", "C113", 1.7171148486095389),
            ("Y.cenNeg.Mu", "C115", 4904.3767500000004), ("Y.cenNeg.DC", "C122", 3.1577896987974001), ("Y.cenPos.Mu", "C124", 4225.3091999999997),
            ("Y.cenPos.DC", "C131", 1.1276940076178288), ("Y.maciza.Mu", "C138", 111584.379816), ("Y.maciza.DC", "C145", 4.7838485696597663),
            ("CORTANTE!C11", "Vcol", 162057.36748799999), ("CORTANTE!C12", "Msc estimado", 13789.708800000004), ("CORTANTE!C32", "vu al paño", 39.723288051162932),
            ("CORTANTE!C34", "vcR al paño", 10.135485605986988), ("CORTANTE!C52", "vu en la zona maciza", 15.575213368867487), ("CORTANTE!C54", "vcR en la zona maciza", 7.251492170162809),
            ("CORTANTE!C62", "As por γf·Msc", 8.2716838021828831), ("CORTANTE!C64", "As req sobre la columna", 45.759161591451367), ("CORTANTE!C65", "As sobre la columna", 8.0647368421052636),
            ("CORTANTE!C72", "Vu por nervadura", 2152.8537222500004), ("CORTANTE!C75", "VcR de la nervadura", 1971.2865262977991),
            ("CORTANTE!C84", "vu del firme", 9.615384615384615), ("CORTANTE!C85", "vcR del firme", 11.858541225631422),
        };

        foreach (var (celda, que, valor) in esperado)
        {
            CasiRel($"nervada {celda}: {que} = {valor:0.####} (el del libro)", r.V(celda), valor, 1e-9);
        }

        Igual("30 revisiones, como la hoja RESUMEN", r.Revisiones.Count, 30);
        Igual("12 NO CUMPLEN (RESUMEN C2)", r.Revisiones.Count(x => x.Estado == "NO CUMPLE"), 12);
        Igual("1 por revisar: el espesor de igual inercia (RESUMEN E2)", r.Revisiones.Count(x => x.Estado == "REVISAR"), 1);
        Igual("17 CUMPLEN (RESUMEN C3)", r.Revisiones.Count(x => x.Estado == "CUMPLE"), 17);
        CasiRel("punzonamiento a d/2 del paño: D/C 3.919 (CORTANTE C35)", r.Revisiones.First(x => x.Concepto.StartsWith("Punzonamiento a d/2 del paño", StringComparison.Ordinal)).DC, 3.9192288949331204, 1e-9);
        Check("pide revisar las flechas (h de igual inercia 21.7 < 36.4)", r.RequiereFlecha);

        // El tipo del libro por los bordes discontinuos en planta.
        Igual("sin bordes discontinuos: interior", DisenoDeLosaNervada.TipoDe(new HashSet<LadoEnPlanta>())?.Tipo, TipoDeTableroNervado.Interior);
        Igual("el oeste discontinuo: de borde, sin girar", DisenoDeLosaNervada.TipoDe(new HashSet<LadoEnPlanta> { LadoEnPlanta.Oeste }), (TipoDeTableroNervado.DeBorde, false));
        Igual("el sur discontinuo: de borde, girado (el claro extremo del libro va en X)", DisenoDeLosaNervada.TipoDe(new HashSet<LadoEnPlanta> { LadoEnPlanta.Sur }), (TipoDeTableroNervado.DeBorde, true));
        Igual("sur y oeste: de esquina", DisenoDeLosaNervada.TipoDe(new HashSet<LadoEnPlanta> { LadoEnPlanta.Sur, LadoEnPlanta.Oeste })?.Tipo, TipoDeTableroNervado.DeEsquina);
        Check("norte y sur (opuestos): no es del método directo", DisenoDeLosaNervada.TipoDe(new HashSet<LadoEnPlanta> { LadoEnPlanta.Sur, LadoEnPlanta.Norte }) is null);
    }

    [Seccion(79, "Losa nervada (ronda 27): la propuesta de varillas de un tablero de 8 × 8 m")]
    private static void LpNervadaPropuesta()
    {
        // Un tablero interior de 8 × 8 m con columnas de 60 × 60, h = 35, firme 6, nervaduras de 15 a cada 75; CM 300, Wm 250.
        var t = new TableroNervado
        {
            L1 = 8, L2 = 8, C1 = 60, C2 = 60, Peralte = 35, Firme = 6, AnchoNervadura = 15, Separacion = 75, ZonaMaciza = 120, PesoCaseton = 0,
            CargaMuerta = 300, CargaViva = 250,
        };
        var (d, r) = DisenoDeLosaNervada.Proponer(t);
        var flexion = r.Revisiones.Where(x => x.Hoja == "FLEXION").ToList();
        Check("con las varillas propuestas cumplen todas las de flexión", flexion.All(x => x.Cumple), string.Join("; ", flexion.Where(x => !x.Cumple).Select(x => x.Concepto + " " + x.DC.ToString("0.00"))));
        Check("y no pasan de 6 por nervadura", new[] { d.NColumnaNegX, d.NColumnaPosX, d.NCentralNegX, d.NCentralPosX, d.NColumnaNegY, d.NColumnaPosY, d.NCentralNegY, d.NCentralPosY }.All(n => n is >= 1 and <= 6));
        // Cada sección con una varilla menos ya no cumple (es la menor que cumple), salvo las que llegaron con una.
        var menos = DisenoDeLosaNervada.Revisar(d with { NColumnaNegX = Math.Max(1, d.NColumnaNegX - 1) });
        Check("la nervadura de columna negativa en X es la menor que cumple", d.NColumnaNegX == 1 || !menos.Revisiones.First(x => x.Concepto == "Nervadura de franja de columna, negativo (X)").Cumple);
        var fijo = DisenoDeLosaNervada.Proponer(t, porNervadura: 2).Datos;
        Check("con «2 por nervadura» del usuario, todas llevan 2", new[] { fijo.NColumnaNegX, fijo.NCentralPosY, fijo.NCentralNegY }.All(n => n == 2));
    }
}
