using CadLink.Revit.Nucleo;

namespace CadLink.Pruebas;

// ============================================================================
//  LOS DOS BOTONES DEL PANEL «LARGUEROS»: TORNILLOS EN ANGULOS Y CONTRAFLAMBEO
//
//  Todo lo que deciden sin Revit: medir un angulo o un larguero de sus caras, la tornilleria
//  (gramiles, bordes, largos comerciales, empotres), que aprieta cada tornillo y como se
//  reparten los redondos entre largueros. Las piezas se arman aqui como prismas de seccion
//  poligonal, con sus caras y vertices como los daria Revit, giradas en el espacio para que nada
//  dependa de que vayan a lo largo de X.
// ============================================================================

internal static partial class Programa
{
    // ------------------------------------------------------------------
    //  Un prisma como lo daria Revit: caras planas con su normal hacia fuera y vertices
    // ------------------------------------------------------------------

    /// <summary>
    /// Las caras y vertices de un prisma: <paramref name="contorno"/> en el plano de
    /// <paramref name="e1"/> y <paramref name="e2"/>, extruido <paramref name="largo"/> a lo largo
    /// de e1 × e2. Con <paramref name="hueco"/>, un tubo.
    /// </summary>
    private static (List<CaraDeSolido> Caras, List<V3> Puntos, double Volumen) Prisma(
        IReadOnlyList<(double X, double Y)> contorno, V3 origen, V3 e1, V3 e2, double largo,
        IReadOnlyList<(double X, double Y)>? hueco = null)
    {
        var a = e1.Cruz(e2).Unitario();
        var caras = new List<CaraDeSolido>();
        var puntos = new List<V3>();

        V3 P(double x, double y, double z) => origen + (e1 * x) + (e2 * y) + (a * z);

        static double Area(IReadOnlyList<(double X, double Y)> c)
        {
            var s = 0.0;

            for (var i = 0; i < c.Count; i++)
            {
                var (x0, y0) = c[i];
                var (x1, y1) = c[(i + 1) % c.Count];
                s += (x0 * y1) - (x1 * y0);
            }

            return s / 2;
        }

        // Con el contorno en sentido antihorario la normal de cada lado es (dy, -dx): hacia fuera.
        // El hueco va en sentido horario, y la misma cuenta da la normal hacia dentro del hueco,
        // que es hacia fuera del acero.
        void Lados(IReadOnlyList<(double X, double Y)> c)
        {
            for (var i = 0; i < c.Count; i++)
            {
                var (x0, y0) = c[i];
                var (x1, y1) = c[(i + 1) % c.Count];
                var dx = x1 - x0;
                var dy = y1 - y0;
                var l = Math.Sqrt((dx * dx) + (dy * dy));
                caras.Add(new CaraDeSolido((e1 * (dy / l)) + (e2 * (-dx / l)), P((x0 + x1) / 2, (y0 + y1) / 2, largo / 2), l * largo));
                puntos.Add(P(x0, y0, 0));
                puntos.Add(P(x0, y0, largo));
            }
        }

        var fuera = Area(contorno) > 0 ? contorno : Enumerable.Reverse(contorno).ToList();
        Lados(fuera);
        var seccion = Math.Abs(Area(contorno));

        if (hueco is not null)
        {
            Lados(Area(hueco) < 0 ? hueco : Enumerable.Reverse(hueco).ToList());
            seccion -= Math.Abs(Area(hueco));
        }

        caras.Add(new CaraDeSolido(-a, P(fuera[0].X, fuera[0].Y, 0), seccion));
        caras.Add(new CaraDeSolido(a, P(fuera[0].X, fuera[0].Y, largo), seccion));

        return (caras, puntos, seccion * largo);
    }

    /// <summary>Un angulo con el talon en (0, 0): un ala a lo largo de X y la otra a lo largo de Y.</summary>
    private static List<(double X, double Y)> SeccionL(double b1, double b2, double t) =>
        new() { (0, 0), (b1, 0), (b1, t), (t, t), (t, b2), (0, b2) };

    /// <summary>Un monten: alma en X de 0 a t, patines hacia +X y pestañas de largo d.</summary>
    private static List<(double X, double Y)> SeccionC(double h, double b, double t, double d) =>
        new()
        {
            (0, 0), (b, 0), (b, d), (b - t, d), (b - t, t), (t, t), (t, h - t),
            (b - t, h - t), (b - t, h - d), (b, h - d), (b, h), (0, h)
        };

    private static bool Paralelo(V3 a, V3 b, int signo) => (a.Unitario() - (b.Unitario() * signo)).Largo < 1e-6;

    // ==================================================================
    //  TORNILLOS EN ANGULOS
    // ==================================================================
    private static void TornillosEnAngulos()
    {
        Console.WriteLine();
        Console.WriteLine("-- Largueros: tornillos y anclas en angulos --");

        const double p = Tornilleria.Pulgada;

        // ---- La tornilleria ----
        Igual("el diametro se dice como en obra", Tornilleria.Nombre(p / 2), "1/2\"");
        Igual("y en la lista del cuadro con sus milimetros", Tornilleria.ConMilimetros(p / 2), "1/2\" (12.7 mm)");
        Check("se ofrecen de 3/8\" a 1\"",
            Math.Abs(Tornilleria.Diametros[0] - (0.375 * p)) < 1e-12 && Math.Abs(Tornilleria.Diametros[^1] - p) < 1e-12);
        Casi("el gramil usual de un ala de 3\" es 1 3/4\" (AISC 1-7A)", Tornilleria.GramilUsual(3 * p), 1.75 * p);
        Casi("un ala de 76 mm es la de 3\"", Tornilleria.GramilUsual(0.076), 1.75 * p);
        Casi("un ala que no esta en la tabla se interpola: 2 1/4\" da 1 1/4\"", Tornilleria.GramilUsual(2.25 * p), 1.25 * p);
        Casi("el largo comercial sube al cuarto de pulgada", Tornilleria.LargoComercial(1.1 * p), 1.25 * p, 1e-12);
        Casi("nunca menos de 1\"", Tornilleria.LargoComercial(0.5 * p), p, 1e-12);
        Casi("pasando de 6\", a la media pulgada", Tornilleria.LargoComercial(6.3 * p), 6.5 * p, 1e-12);

        var m12 = Tornilleria.Medidas(p / 2);
        Casi("1/2\": cabeza pesada de 7/8\" entre caras", m12.EntreCarasM, 0.875 * p, 1e-12);
        Casi("y 3/4\" al borde (AISC J3.4)", m12.BordeMinimoM, 0.75 * p, 1e-12);
        Casi("y un ancla de 1/2\" se empotra 3 1/4\"", m12.EmpotreM, 3.25 * p, 1e-12);

        Casi("en un L 1 1/2 x 1/8 se propone 3/8\": el de 1/2\" no deja su borde",
            Tornilleria.Sugerido(new[] { (1.5 * p, 0.125 * p) }), 0.375 * p, 1e-12);
        Casi("en un L 3 x 1/4, 1/2\"", Tornilleria.Sugerido(new[] { (3 * p, 0.25 * p) }), 0.5 * p, 1e-12);
        Casi("con varios, manda el ala mas angosta",
            Tornilleria.Sugerido(new[] { (3 * p, 0.25 * p), (1.5 * p, 0.125 * p) }), 0.375 * p, 1e-12);
        var problemas = Tornilleria.Problemas(1.5 * p, 0.125 * p, Tornilleria.Medidas(0.625 * p));
        Check("un 5/8\" en un ala de 1 1/2\" no cumple su borde, y se dice",
            problemas.Count > 0 && problemas[0].Contains("del borde", StringComparison.Ordinal), string.Join("; ", problemas));

        // ---- De que es lo que toca ----
        Igual("concreto, en español", Tornilleria.ClaseDeMaterial(new[] { "Concreto - Colado en sitio" }), ClaseApoyo.Concreto);
        Igual("block de mamposteria", Tornilleria.ClaseDeMaterial(new[] { "Masonry - Concrete Block" }), ClaseApoyo.Concreto);
        Igual("acero de la plantilla", Tornilleria.ClaseDeMaterial(new[] { "Metal - Steel 345 MPa" }), ClaseApoyo.Acero);
        Igual("madera", Tornilleria.ClaseDeMaterial(new[] { "Madera de pino" }), ClaseApoyo.Madera);
        Igual("una losa con lamina lleva anclas: el concreto manda",
            Tornilleria.ClaseDeMaterial(new[] { "Metal Deck", "Concrete, Cast-in-Place" }), ClaseApoyo.Concreto);
        Igual("lo que no se sabe que es", Tornilleria.ClaseDeMaterial(new[] { "Vidrio", null }), ClaseApoyo.Nada);

        // ---- Mismo eje: un par de angulos espalda con espalda lleva UN tornillo ----
        var o = new V3(0, 0, 0);
        var z = new V3(0, 0, 1);
        Check("un tornillo en el eje de otro es el mismo (aunque mire al reves)",
            Tornilleria.MismoEje(o, z, -0.01, 0.03, new V3(0.003, 0, 0.02), -z, 0.00635));
        Check("a 2 cm del eje ya es otro", !Tornilleria.MismoEje(o, z, -0.01, 0.03, new V3(0.02, 0, 0.02), z, 0.00635));
        Check("cruzado tampoco", !Tornilleria.MismoEje(o, z, -0.01, 0.03, new V3(0, 0, 0.02), new V3(1, 0, 0), 0.00635));
        Check("ni pasando su punta", !Tornilleria.MismoEje(o, z, -0.01, 0.03, new V3(0, 0, 0.05), z, 0.00635));

        // ---- Los tornillos a lo largo del angulo ----
        var avisos = new List<string>();
        var al = TornillosEnAngulo.AlLargo(0.30, m12, 0, 0.075, avisos);
        Check("en 30 cm caben cuatro a 7.5 cm, centrados",
            al.Count == 4 && Math.Abs(al[0] - 0.0375) < 1e-9 && Math.Abs(al[3] - 0.2625) < 1e-9 && avisos.Count == 0,
            string.Join(", ", al));
        al = TornillosEnAngulo.AlLargo(0.30, m12, 2, 0.075, avisos);
        Check("los que se pidan, centrados", al.Count == 2 && Math.Abs(al[0] - 0.1125) < 1e-9 && Math.Abs(al[1] - 0.1875) < 1e-9);
        al = TornillosEnAngulo.AlLargo(0.30, m12, 0, 0.03, avisos);
        Check("una separacion de menos de tres diametros se sube, y se avisa",
            Math.Abs(al[1] - al[0] - (3 * 0.5 * p)) < 1e-9 && avisos.Count == 1, string.Join("; ", avisos));
        avisos.Clear();
        al = TornillosEnAngulo.AlLargo(0.03, m12, 0, 0.075, avisos);
        Check("en un clip de 3 cm, uno al centro y se avisa", al.Count == 1 && Math.Abs(al[0] - 0.015) < 1e-12 && avisos.Count == 1);

        // ---- Que aprieta cada tornillo ----
        var nada = Array.Empty<TramoProbado>();
        var monten = TornillosEnAngulo.Apoyo(new[]
        {
            new TramoProbado(0, 0.00266, ClaseApoyo.Acero, 10),
            new TramoProbado(0.148, 0.15066, ClaseApoyo.Acero, 10)
        }, nada);
        Check("el ala sobre el alma del monten: tornillo que aprieta solo el alma, no el patin de abajo",
            monten.Lado == LadoDelApoyo.Atras && !monten.EsAncla && Math.Abs(monten.AceroM - 0.00266) < 1e-12
            && monten.Piezas.SequenceEqual(new long[] { 10 }));

        var muro = TornillosEnAngulo.Apoyo(new[] { new TramoProbado(0.001, 0.15, ClaseApoyo.Concreto, 20) }, nada);
        Check("el ala contra el muro: ancla",
            muro.Lado == LadoDelApoyo.Atras && muro.EsAncla && Math.Abs(muro.ConcretoDesdeM - 0.001) < 1e-12
            && Math.Abs(muro.ConcretoM - 0.149) < 1e-12);

        var espalda = TornillosEnAngulo.Apoyo(new[]
        {
            new TramoProbado(0, 0.0064, ClaseApoyo.Acero, 30),
            new TramoProbado(0.0064, 0.0164, ClaseApoyo.Acero, 40)
        }, nada);
        Check("espalda con espalda con otro angulo y una placa: aprieta los dos",
            !espalda.EsAncla && Math.Abs(espalda.AceroM - 0.0164) < 1e-12 && espalda.Piezas.SequenceEqual(new long[] { 30, 40 }));

        var dentro = TornillosEnAngulo.Apoyo(
            new[] { new TramoProbado(0.01, 0.2, ClaseApoyo.Concreto, 50) },
            new[] { new TramoProbado(0.002, 0.008, ClaseApoyo.Acero, 60) });
        Check("si detras queda a 1 cm, lo que se aprieta es lo de dentro",
            dentro.Lado == LadoDelApoyo.Dentro && !dentro.EsAncla && Math.Abs(dentro.AceroM - 0.008) < 1e-12);

        var placaYMuro = TornillosEnAngulo.Apoyo(new[]
        {
            new TramoProbado(0, 0.005, ClaseApoyo.Acero, 70),
            new TramoProbado(0.006, 0.2, ClaseApoyo.Concreto, 80)
        }, nada);
        Check("una placa pegada al muro: el ancla la atraviesa y se mete en el concreto",
            placaYMuro.EsAncla && Math.Abs(placaYMuro.AceroM - 0.005) < 1e-12 && Math.Abs(placaYMuro.ConcretoDesdeM - 0.006) < 1e-12
            && Math.Abs(placaYMuro.ConcretoM - 0.194) < 1e-12);

        var yaHay = TornillosEnAngulo.Apoyo(new[] { new TramoProbado(-0.0032, 0.03, ClaseApoyo.Tornillo, 90) }, nada);
        Check("un tornillo de CadLink que ya pasa por ahi se reconoce", yaHay.YaHayTornillo);

        Check("solo en acero: el ancla no va", !TornillosEnAngulo.Lleva(muro, AlasConTornillos.SoloAcero)
                                              && TornillosEnAngulo.Lleva(monten, AlasConTornillos.SoloAcero));
        Check("solo en concreto: el tornillo no va", !TornillosEnAngulo.Lleva(monten, AlasConTornillos.SoloConcreto)
                                                    && TornillosEnAngulo.Lleva(muro, AlasConTornillos.SoloConcreto));

        // ---- El tornillo y el ancla completos ----
        var op = new OpcionesTornillos();
        avisos.Clear();
        var tornillo = TornillosEnAngulo.Armar(monten, 0.00635, m12, op, avisos);
        Igual("tornillo de 1/2\" en un ala de 1/4\" sobre un monten calibre 12: 1 1/4\"",
            tornillo.Rotulo, "tornillo A307 Ø 1/2\" × 1 1/4\"");
        Check("con su cabeza contra el ala, y la rondana y la tuerca del otro lado",
            tornillo.Piezas.Count(x => x.Parte == ParteDePerno.Cabeza) == 1
            && tornillo.Piezas.Single(x => x.Parte == ParteDePerno.Cabeza).Hasta == 0
            && Math.Abs(tornillo.Piezas.Single(x => x.Parte == ParteDePerno.Rondana).Desde - (0.00635 + 0.00266)) < 1e-12
            && Math.Abs(tornillo.Extension.Desde + m12.CabezaM) < 1e-12);

        var ancla = TornillosEnAngulo.Armar(muro with { ConcretoDesdeM = 0, ConcretoM = 0.15 }, 0.00635, m12, op, avisos);
        Igual("ancla de 1/2\" en un muro de 15 cm", ancla.Rotulo, "ancla Ø 1/2\" × 4 1/2\", empotre 8.3 cm");
        Check("con la tuerca del lado del angulo y la punta dentro del muro",
            ancla.EsAncla && avisos.Count == 0
            && ancla.Piezas.Single(x => x.Parte == ParteDePerno.Tuerca).Hasta <= 0
            && Math.Abs(ancla.Extension.Hasta - (0.00635 + (3.25 * p))) < 1e-12);

        var delgado = TornillosEnAngulo.Armar(muro with { ConcretoDesdeM = 0, ConcretoM = 0.10 }, 0.00635, m12, op, avisos);
        Check("en un muro de 10 cm se mete lo que cabe dejando 2.5 cm, y se avisa",
            Math.Abs(delgado.EmpotreM - 0.075) < 1e-12 && avisos.Count == 1, string.Join("; ", avisos));

        avisos.Clear();
        var alAire = TornillosEnAngulo.Armar(TornillosEnAngulo.Apoyo(nada, nada), 0.00635, m12, op, avisos);
        Check("un ala que no toca nada lleva su tornillo con dos espesores de agarre, y se avisa",
            !alAire.EsAncla && Math.Abs(alAire.AgarreM - 0.0127) < 1e-12 && avisos.Count == 1);

        // ---- El angulo, medido de su geometria ----
        var e1 = new V3(1, 2, 0.5).Unitario();
        var e2 = (z - (e1 * z.Punto(e1))).Unitario();
        var eje = e1.Cruz(e2).Unitario();
        var origen = new V3(10, -3, 4);
        var l = Prisma(SeccionL(0.102, 0.076, 0.0064), origen, e1, e2, 0.3);
        var ang = Angulos.Medir(l.Caras, l.Puntos, l.Volumen);
        Check("un angulo se reconoce de su geometria, girado en el espacio", ang is not null);

        if (ang is not null)
        {
            Igual("y se rotula como en el catalogo", ang.Rotulo, "L 102×76×6.4 mm");
            Casi("su largo", ang.Largo, 0.3);
            Check("el talon es la esquina de fuera, en una de sus puntas",
                Math.Min((ang.Talon - origen).Largo, (ang.Talon - (origen + (eje * 0.3))).Largo) < 1e-9);
            var ancha = ang.AlaA.Ancho > ang.AlaB.Ancho ? ang.AlaA : ang.AlaB;
            var corta = ang.AlaA.Ancho > ang.AlaB.Ancho ? ang.AlaB : ang.AlaA;
            Check("el ala de 102 va hacia e1 y su cara de fuera mira hacia -e2",
                Paralelo(ancha.Hacia, e1, 1) && Paralelo(ancha.Fuera, e2, -1) && Math.Abs(ancha.Espesor - 0.0064) < 1e-9);
            Check("la de 76 va hacia e2 y su cara de fuera mira hacia -e1",
                Paralelo(corta.Hacia, e2, 1) && Paralelo(corta.Fuera, e1, -1) && Math.Abs(corta.Ancho - 0.076) < 1e-9);
        }

        var placa = Prisma(new List<(double X, double Y)> { (0, 0), (0.1, 0), (0.1, 0.012), (0, 0.012) }, origen, e1, e2, 0.3);
        Check("una placa no es un angulo", Angulos.Medir(placa.Caras, placa.Puntos, placa.Volumen) is null);
        var canal = Prisma(new List<(double X, double Y)>
        {
            (0, 0), (0.05, 0), (0.05, 0.003), (0.003, 0.003), (0.003, 0.147), (0.05, 0.147), (0.05, 0.15), (0, 0.15)
        }, origen, e1, e2, 0.3);
        Check("una canal tampoco", Angulos.Medir(canal.Caras, canal.Puntos, canal.Volumen) is null);
        var te = Prisma(new List<(double X, double Y)>
        {
            (0.0468, 0), (0.0532, 0), (0.0532, 0.09), (0.1, 0.09), (0.1, 0.1), (0, 0.1), (0, 0.09), (0.0468, 0.09)
        }, origen, e1, e2, 0.3);
        Check("ni una te", Angulos.Medir(te.Caras, te.Puntos, te.Volumen) is null);
        Check("y si el volumen no es el de una L, no se acepta",
            Angulos.Medir(l.Caras, l.Puntos, l.Volumen * 2) is null);
    }

    // ==================================================================
    //  CONTRAFLAMBEO ENTRE LARGUEROS
    // ==================================================================
    private static void ContraflambeoEntreLargueros()
    {
        Console.WriteLine();
        Console.WriteLine("-- Largueros: contraflambeo --");

        const double p = Tornilleria.Pulgada;
        var x = new V3(1, 0, 0);
        var y = new V3(0, 1, 0);
        var z = new V3(0, 0, 1);
        var ceroEje = default(V3);
        var c = SeccionC(0.152, 0.051, 0.0027, 0.018);

        // Un monten de 6" a lo largo de X, con el alma vertical: e1 = Y (la normal del alma), e2 = Z.
        LargueroMedido? Monten(long id, double enY, double enZ, double largo = 6.0, V3 eje = default)
        {
            var pr = Prisma(c, new V3(0, enY, enZ), y, z, largo);
            return Contraflambeo.Medir(id, pr.Caras, pr.Puntos, eje);
        }

        // ---- La llave y que se quita al volver a poner ----
        var llave = Contraflambeo.Llave(new long[] { 101, 102 });
        Igual("la llave lleva los dos largueros", llave, "CadLink|Contraflambeo|101,102");
        Check("y se leen de vuelta, con el numero del redondo detras",
            Contraflambeo.IdsDeLlave(llave + "|0").SequenceEqual(new long[] { 101, 102 }));
        var elegidos = new HashSet<long> { 3, 4 };
        Check("al volver a poner 3 y 4 se quita su redondo", Contraflambeo.SeQuita(Contraflambeo.Llave(new long[] { 3, 4 }) + "|0", elegidos));
        Check("pero no el del claro de 2 a 3", !Contraflambeo.SeQuita(Contraflambeo.Llave(new long[] { 2, 3 }) + "|0", elegidos));
        Check("y si uno corrido para por 3 y 4, se quita entero",
            Contraflambeo.SeQuita(Contraflambeo.Llave(new long[] { 1, 2, 3, 4, 5 }) + "|0", elegidos));
        Check("lo que no es contraflambeo no se toca", !Contraflambeo.SeQuita("CadLink|Placa|3", elegidos));

        Igual("6 m de claro: una linea", Contraflambeo.Lineas(6.0, LineasDeContraflambeo.Automatico), 1);
        Igual("un poco mas: dos, a los tercios", Contraflambeo.Lineas(6.01, LineasDeContraflambeo.Automatico), 2);
        Igual("pasando 9 m: tres", Contraflambeo.Lineas(9.5, LineasDeContraflambeo.Automatico), 3);
        Igual("o las que se pidan", Contraflambeo.Lineas(4.0, LineasDeContraflambeo.Tres), 3);
        Casi("dos barrenos de 1/2\" uno arriba del otro: a 4 cm", Contraflambeo.SeparacionDeBarrenos(Tornilleria.Medidas(p / 2)), 0.040, 1e-12);
        Casi("de 3/8\": a 3 cm", Contraflambeo.SeparacionDeBarrenos(Tornilleria.Medidas(0.375 * p)), 0.030, 1e-12);

        // ---- El larguero, medido de su geometria ----
        var m0 = Monten(1, 0, 0);
        Check("un monten se mide de sus caras", m0 is not null);

        if (m0 is null)
        {
            return;
        }

        Check("el alma mira a lo ancho (Y) y su arriba es +Z",
            Math.Abs(Math.Abs(m0.Normal.Y) - 1) < 1e-9 && Paralelo(m0.Arriba, z, 1) && Paralelo(m0.Eje, x, 1));
        Casi("peralte de 152 mm", m0.Peralte, 0.152);
        Check("el alma libre va de cara a cara de dentro de los patines, no a las pestañas",
            Math.Abs(m0.LibreAbajo - 0.0027) < 1e-9 && Math.Abs(m0.LibreArriba - 0.1493) < 1e-9,
            $"{m0.LibreAbajo} a {m0.LibreArriba}");
        Check("es abierto y su alma mide 2.7 mm", !m0.Cerrado && Math.Abs(m0.CaraMas - m0.CaraMenos - 0.0027) < 1e-9);
        Check("el origen esta en el plano medio del alma, en el fondo, al arranque",
            (m0.Origen - new V3(0, 0.00135, 0)).Largo < 1e-9);

        var acostado = Prisma(c, new V3(0, 0, 0), z, -y, 6);
        var mAcostado = Contraflambeo.Medir(9, acostado.Caras, acostado.Puntos, ceroEje);
        Check("el monten acostado: su alma mira hacia arriba", mAcostado is not null && Math.Abs(Math.Abs(mAcostado.Normal.Z) - 1) < 1e-9);

        // ---- Una cubierta plana: cinco montenes a 1.20 m, de 6 m ----
        var plana = new[] { 0.0, 1.2, 2.4, 3.6, 4.8 }.Select((enY, k) => Monten(100 + k, enY, 0)!).ToList();
        var avisos = new List<string>();
        var porClaro = Contraflambeo.Armar(plana, new OpcionesContraflambeo(), avisos);
        Check("uno por claro: cuatro redondos a la mitad del claro", porClaro.Count == 4 && avisos.Count == 0
            && porClaro.All(r => Math.Abs(r.Desde.X - 3.0) < 1e-9), string.Join("; ", avisos));

        if (porClaro.Count == 4)
        {
            var r1 = porClaro.Single(r => r.Largueros.SequenceEqual(new long[] { 101, 102 }));
            Igual("cada uno con cuatro tuercas y cuatro rondanas", r1.Rotulo,
                "contraflambeo: redondo liso Ø 1/2\" × 1.25 m, 4 tuercas y 4 rondanas");
            var hasta = r1.Desde + (r1.Direccion * (1.2 / r1.Direccion.Y));
            Check("en el de en medio el que llega entra 2 cm abajo de la mitad y el que sale 2 cm arriba",
                Math.Abs(r1.Desde.Z - 0.096) < 1e-9 && Math.Abs(hasta.Z - 0.056) < 1e-6, $"{r1.Desde.Z} a {hasta.Z}");
            var r0 = porClaro.Single(r => r.Largueros[0] == 100);
            Check("el del alero sale de la mitad del alma", Math.Abs(r0.Desde.Z - 0.076) < 1e-9);
            Check("las tuercas van pegadas a las caras del alma",
                r0.Piezas.Count(q => q.Parte == ParteDePerno.Tuerca) == 4
                && r0.Piezas.Where(q => q.Parte == ParteDePerno.Rondana).Min(q => Math.Abs(q.Apoyo)) < 0.0014);
        }

        avisos.Clear();
        var corrido = Contraflambeo.Armar(plana, new OpcionesContraflambeo { Arreglo = ArregloDeContraflambeo.Corrido }, avisos);
        Check("corrido: uno solo que atraviesa los cinco", corrido.Count == 1 && corrido[0].Largueros.Count == 5);

        if (corrido.Count == 1)
        {
            Igual("con rondana y tuerca en las dos caras de cada alma", corrido[0].Rotulo,
                "contraflambeo: redondo liso Ø 1/2\" × 4.85 m, corrido por 5 largueros, 10 tuercas y 10 rondanas");
        }

        // En desorden y uno dibujado al reves: da lo mismo.
        var revuelta = new List<LargueroMedido> { plana[3], plana[0], Monten(102, 2.4, 0, 6, new V3(-1, 0, 0))!, plana[4], plana[1] };
        avisos.Clear();
        var otra = Contraflambeo.Armar(revuelta, new OpcionesContraflambeo(), avisos);
        Check("elegidos en desorden y uno dibujado al reves, salen los mismos",
            otra.Count == 4 && otra.All(r => Math.Abs(r.Desde.X - 3.0) < 1e-9)
            && otra.Select(r => string.Join(",", r.Largueros)).OrderBy(s => s)
                .SequenceEqual(porClaro.Select(r => string.Join(",", r.Largueros)).OrderBy(s => s)));

        // ---- Las lineas segun el claro ----
        var ocho = new[] { 0.0, 1.2 }.Select((enY, k) => Monten(200 + k, enY, 0, 8.0)!).ToList();
        var dos = Contraflambeo.Armar(ocho, new OpcionesContraflambeo(), avisos);
        Check("8 m: dos lineas, a los tercios",
            dos.Count == 2 && dos.Any(r => Math.Abs(r.Desde.X - (8.0 / 3)) < 1e-9) && dos.Any(r => Math.Abs(r.Desde.X - (16.0 / 3)) < 1e-9));
        var diez = new[] { 0.0, 1.2 }.Select((enY, k) => Monten(300 + k, enY, 0, 10.0)!).ToList();
        Igual("10 m: tres, a los cuartos", Contraflambeo.Armar(diez, new OpcionesContraflambeo(), avisos).Count, 3);
        var unaSola = Contraflambeo.Armar(diez, new OpcionesContraflambeo { Lineas = LineasDeContraflambeo.Una }, avisos);
        Check("o una, si se pide", unaSola.Count == 1 && Math.Abs(unaSola[0].Desde.X - 5.0) < 1e-9);

        var arriba = Contraflambeo.Armar(ocho, new OpcionesContraflambeo { Altura = AlturaEnElAlma.CercaDeArriba }, avisos);
        Check("cerca del patin de arriba: a un cuarto del peralte", arriba.All(r => Math.Abs(r.Desde.Z - (0.75 * 0.152)) < 1e-9));

        // ---- A dos aguas, al 10 %: la cumbrera tambien se amarra ----
        var dosAguas = new List<LargueroMedido>();

        for (var k = 0; k < 5; k++)
        {
            dosAguas.Add(Monten(400 + k, 1.2 * k, 0.1 * 1.2 * k)!);
            dosAguas.Add(Monten(500 + k, 6.0 + (1.2 * k), 0.1 * (4.8 - (1.2 * k)))!);
        }

        avisos.Clear();
        var aguas = Contraflambeo.Armar(dosAguas, new OpcionesContraflambeo { Arreglo = ArregloDeContraflambeo.Corrido }, avisos);
        Check("a dos aguas, corrido: uno por agua y el de la cumbrera",
            aguas.Count == 3 && aguas.Count(r => r.Largueros.Count == 5) == 2
            && aguas.Any(r => r.Largueros.SequenceEqual(new long[] { 404, 500 })), string.Join(" | ", aguas.Select(r => string.Join(",", r.Largueros))));
        Igual("uno por claro: nueve", Contraflambeo.Armar(dosAguas, new OpcionesContraflambeo(), avisos).Count, 9);

        // ---- Lo que no se puede, y se dice ----
        avisos.Clear();
        var falta = new[] { 0.0, 1.2, 3.6, 4.8 }.Select((enY, k) => Monten(600 + k, enY, 0)!).ToList();
        Contraflambeo.Armar(falta, new OpcionesContraflambeo(), avisos);
        Check("si entre dos hay el doble que entre los demas, se pregunta si falta uno",
            avisos.Any(a => a.Contains("falta elegir", StringComparison.Ordinal)), string.Join("; ", avisos));

        avisos.Clear();
        var corto = new List<LargueroMedido> { Monten(700, 0, 0)!, Monten(701, 1.2, 0, 2.5)!, Monten(702, 2.4, 0)! };
        var conCorto = Contraflambeo.Armar(corto, new OpcionesContraflambeo(), avisos);
        Check("un larguero que no llega a la linea se salta, y se dice",
            conCorto.Count == 0 && avisos.Any(a => a.Contains("«larguero 701»: no llega", StringComparison.Ordinal)),
            string.Join("; ", avisos));

        avisos.Clear();
        var solo = Contraflambeo.Armar(new List<LargueroMedido> { m0 }, new OpcionesContraflambeo(), avisos);
        Check("uno solo no lleva, y se dice", solo.Count == 0 && avisos.Count == 1);

        avisos.Clear();
        var acostados = new List<LargueroMedido>
        {
            Contraflambeo.Medir(800, acostado.Caras, acostado.Puntos, ceroEje)!,
            Contraflambeo.Medir(801, Prisma(c, new V3(0, 1.2, 0), z, -y, 6).Caras, Prisma(c, new V3(0, 1.2, 0), z, -y, 6).Puntos, ceroEje)!
        };
        Check("con el alma acostada no se atraviesa, y se dice",
            Contraflambeo.Armar(acostados, new OpcionesContraflambeo(), avisos).Count == 0
            && avisos.Any(a => a.Contains("no mira hacia el otro", StringComparison.Ordinal)), string.Join("; ", avisos));

        // ---- PTR: el redondo se suelda a su cara ----
        var ptr = new List<(double X, double Y)> { (0, 0), (0.051, 0), (0.051, 0.102), (0, 0.102) };
        var hueco = new List<(double X, double Y)> { (0.0032, 0.0032), (0.0478, 0.0032), (0.0478, 0.0988), (0.0032, 0.0988) };
        LargueroMedido? Ptr(long id, double enY)
        {
            var pr = Prisma(ptr, new V3(0, enY, 0), y, z, 6, hueco);
            return Contraflambeo.Medir(id, pr.Caras, pr.Puntos, ceroEje);
        }

        var p0 = Ptr(900, 0);
        Check("un PTR se reconoce cerrado", p0 is not null && p0.Cerrado && Math.Abs(p0.CaraMas - 0.0255) < 1e-9);
        avisos.Clear();
        var soldado = Contraflambeo.Armar(new List<LargueroMedido> { p0!, Ptr(901, 1.2)! }, new OpcionesContraflambeo(), avisos);
        Check("entre dos PTR el redondo va de cara a cara, soldado y sin tuercas",
            soldado.Count == 1 && soldado[0].Rotulo == "contraflambeo: redondo liso Ø 1/2\" × 1.15 m, soldado a los dos largueros"
            && soldado[0].Piezas.Count == 1, soldado.Count == 1 ? soldado[0].Rotulo : string.Join("; ", avisos));
    }
}
