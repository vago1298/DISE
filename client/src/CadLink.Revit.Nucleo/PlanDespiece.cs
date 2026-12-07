namespace CadLink.Revit.Nucleo;

// ============================================================================
//  EL DESPIECE EN REVIT: LO QUE SE DECIDE SIN REVIT
//
//  Para cada seccion de CadLink que se armo:
//    * las PROPIEDADES DE TIPO que se escriben en su tipo de Revit -de ahi las lee la
//      etiqueta, asi que para cambiar lo que dice el plano se editan las propiedades de tipo-;
//    * el CORTE: donde va la vista de seccion, que encuadra y donde caen las llamadas de los
//      lechos («2 vars. #3C»), igual que en el plano de AutoCAD;
//    * y como se acomodan los cortes en la hoja, en renglones, como la fila de AutoCAD.
//
//  Metros en el modelo; en la hoja, metros de PAPEL.
// ============================================================================

/// <summary>Lo que se escribe en las propiedades de tipo de Revit.</summary>
/// <param name="CodigoDeMontaje">Las varillas, como en el rotulo de AutoCAD: <c>4 vars. #3C</c>.</param>
/// <param name="NotaClave"><c>CONCRETO</c>; en la contratrabe, <c>CONTRATRABE</c>.</param>
/// <param name="Modelo">Las medidas: <c>15 X 30 CM</c>.</param>
/// <param name="Descripcion">El ID de la seccion en CadLink: <c>T-04</c>.</param>
/// <param name="MarcaDeTipo">El elemento: <c>TRABE</c>, <c>CASTILLO</c>, <c>COLUMNA</c>…</param>
/// <param name="ComentariosDeTipo">El estribo: <c>Estr. #3C @15 cm</c>, para que la etiqueta lo pueda leer.</param>
public sealed record PropiedadesDeTipo(
    string CodigoDeMontaje, string NotaClave, string Modelo, string Descripcion, string MarcaDeTipo,
    string ComentariosDeTipo = "");

/// <summary>Un tramo de linea de una llamada, en metros de la vista.</summary>
public readonly record struct TramoDeCorte(double X1, double Y1, double X2, double Y2);

/// <summary>
/// La flecha rellena de una llamada: la punta toca la varilla y el triangulo queda del lado de
/// donde llega la linea.
/// </summary>
/// <param name="DesdeAbajo">La linea llega por debajo de la varilla: la flecha apunta hacia arriba.</param>
public readonly record struct FlechaDeCorte(double X, double Y, bool DesdeAbajo)
{
    /// <summary>Los tres vertices: la punta y los dos de la base.</summary>
    public (double X, double Y)[] Triangulo()
    {
        var lado = PlanDespiece.LadoFlecha;
        var alto = lado * Math.Sqrt(3) / 2;
        var yBase = DesdeAbajo ? Y - alto : Y + alto;
        return new[] { (X, Y), (X + (lado / 2), yBase), (X - (lado / 2), yBase) };
    }

    /// <summary>
    /// La flecha RELLENA con lineas: de la punta a puntos repartidos en su base. Son lineas de
    /// detalle, que se siguen viendo cuando una plantilla de vista apaga las regiones rellenas
    /// (Detail Items) y la flecha desaparecia.
    /// </summary>
    public List<TramoDeCorte> Relleno(int lineas = 24)
    {
        var t = Triangulo();
        var res = new List<TramoDeCorte>();

        for (var i = 0; i <= lineas; i++)
        {
            var k = (double)i / lineas;
            var bx = t[2].X + ((t[1].X - t[2].X) * k);
            var by = t[2].Y + ((t[1].Y - t[2].Y) * k);
            res.Add(new TramoDeCorte(t[0].X, t[0].Y, bx, by));
        }

        res.Add(new TramoDeCorte(t[1].X, t[1].Y, t[2].X, t[2].Y));
        return res;
    }
}

/// <summary>
/// Una llamada de lecho en el corte, como en AutoCAD: el texto a la izquierda de la seccion,
/// una espina horizontal hasta la ultima varilla del grupo y una linea con flecha a cada una.
/// En metros de la vista: X a la derecha, Y arriba, desde el centro de la seccion.
/// </summary>
/// <param name="X">El borde DERECHO del texto: ahi empieza la espina.</param>
/// <param name="Y">La altura de la espina; el texto va centrado en ella.</param>
public sealed record LlamadaDeCorte(
    string Texto, double X, double Y, List<TramoDeCorte> Lineas, List<FlechaDeCorte> Flechas);

/// <summary>
/// La vista de corte de una seccion: su sistema -origen y direcciones, en el modelo- y su caja
/// en coordenadas de la vista. La X de la vista es la base de la seccion y la Y su peralte, asi
/// que se ve como en el plano de AutoCAD.
/// </summary>
/// <param name="YCotaBase">A que altura de la vista va la cota de la base: encima de la seccion.</param>
/// <param name="XCotaAltura">Y la del peralte: a la derecha, porque a la izquierda van las llamadas.</param>
/// <param name="PuntoDeEtiqueta">Donde va lo de ARRIBA y al centro de la etiqueta: pegada debajo de la seccion, como el rotulo de AutoCAD.</param>
public sealed record CorteDeSeccion(
    string Nombre, V3 Origen, V3 EjeX, V3 EjeY, V3 EjeZ,
    V3 Min, V3 Max, List<LlamadaDeCorte> Llamadas, V3 PuntoDeEtiqueta,
    double YCotaBase = 0, double XCotaAltura = 0);

public static class PlanDespiece
{
    /// <summary>La escala de los cortes: 1:10, la del plano de AutoCAD.</summary>
    public const int Escala = 10;

    /// <summary>Aire alrededor de la seccion en el corte, en m: llamadas a la izquierda y etiqueta abajo.</summary>
    public const double AireIzquierda = 0.32;
    public const double AireDerecha = 0.20;

    // Las medidas de las llamadas de AutoCAD (SeccionDrawer: LineaVerticalDist, LechoSepY,
    // LechoSepX, TamFlecha), en metros del modelo, que a 1:10 son las del plano.
    /// <summary>Lo que baja la espina desde el renglon de varillas.</summary>
    public const double BajadaEspina = 0.025;

    /// <summary>Cuanto se escalona el segundo diametro de un mismo renglon, en Y y en X.</summary>
    public const double EscalonY = 0.032;
    public const double EscalonX = 0.045;

    /// <summary>Del paño izquierdo de la seccion al final del texto.</summary>
    public const double AireTexto = 0.02;

    public const double LadoFlecha = 0.01;

    /// <summary>El hueco entre el final del texto de una llamada y su espina.</summary>
    public const double HuecoTexto = 0.005;

    /// <summary>Lo que va el numero del peralte a la derecha de su linea de cota.</summary>
    public const double TextoCotaAltura = 0.05;

    /// <summary>Del paño de abajo de la seccion a lo de ARRIBA de su etiqueta. En AutoCAD, 6 cm.</summary>
    public const double AireEtiqueta = 0.04;
    public const double AireArriba = 0.10;
    public const double AireAbajo = 0.40;

    /// <summary>Lo profundo que mira el corte, para que salga al menos un estribo detras.</summary>
    public const double Profundidad = 0.30;

    public static PropiedadesDeTipo Propiedades(ArmadoJson a)
    {
        var varillas = a.Rotulo.Where(l => l.Contains(" vars. ", StringComparison.Ordinal)).ToList();

        // Archivos sin rotulo: se cuentan las varillas como en el rotulo.
        if (varillas.Count == 0)
        {
            varillas = a.Varillas
                .Where(v => v.Lecho != "Baston")
                .GroupBy(v => v.Clave)
                .OrderByDescending(g => g.First().DiamCm)
                .Select(g => $"{g.Count()} vars. {g.Key}C")
                .ToList();
        }

        var elemento = a.Elemento.Trim().Length > 0 ? a.Elemento.Trim().ToUpperInvariant() : a.Tipo.ToUpperInvariant();

        var estribo = a.Rotulo.FirstOrDefault(l =>
            l.StartsWith("Estr.", StringComparison.Ordinal) || l.StartsWith("Zuncho", StringComparison.Ordinal))
            ?? EstriboComoAutoCad(a);

        return new PropiedadesDeTipo(
            string.Join(" + ", varillas),
            // La contratrabe se distingue en la nota clave: asi se pidio.
            a.Tipo == "Contratrabe" ? "CONTRATRABE" : "CONCRETO",
            $"{Cm(a.BaseCm)} X {Cm(a.AlturaCm)} CM",
            a.Id.Trim(),
            elemento,
            estribo);
    }

    /// <summary>
    /// El corte de una pieza ya armada: a media longitud en la trabe, a media altura en la
    /// columna, mirando la seccion como en el plano.
    /// </summary>
    /// <param name="enM">Donde va el corte a lo largo de la trabe, desde su paño; null = a la mitad.</param>
    public static CorteDeSeccion Corte(ArmadoJson a, MarcoPieza m, double? enM = null)
    {
        var b = a.BaseCm / 100;
        var h = a.AlturaCm / 100;

        var origen = m.En(a.BaseCm / 2, a.AlturaCm / 2, enM ?? (m.LargoM / 2));
        var z = m.Ex.Cruz(m.Ey).Unitario();

        var nombre = a.EsHorizontal
            ? $"Corte {a.Id.Trim()} - {m.LargoM:0.00}m"
            : $"Corte {a.Id.Trim()}";

        var min = new V3(-(b / 2) - AireIzquierda, -(h / 2) - AireAbajo, -Profundidad);
        var max = new V3((b / 2) + AireDerecha, (h / 2) + AireArriba, 0);

        return new CorteDeSeccion(
            nombre, origen, m.Ex, m.Ey, z, min, max,
            Llamadas(a),
            new V3(0, -(h / 2) - AireEtiqueta, 0),
            (h / 2) + 0.06,
            (b / 2) + 0.06);
    }

    /// <summary>La escala de los alzados de trabe: caben a lo largo en la hoja.</summary>
    public const int EscalaAlzado = 25;

    /// <summary>Si la seccion es de TRABE o CONTRATRABE (no cadena ni cabezal): las que llevan alzado.</summary>
    public static bool LlevaAlzado(ArmadoJson a)
    {
        if (!a.EsHorizontal)
        {
            return false;
        }

        var e = (a.Elemento ?? string.Empty).ToUpperInvariant();
        return !e.Contains("CADENA") && !e.Contains("CABEZAL");
    }

    /// <summary>
    /// EL ALZADO EN CORTE de una trabe: un corte A LO LARGO por la mitad de su ancho, mirando su
    /// armado de lado -corridas, bastones, estribos y el anclaje en las columnas-, con 60 cm de mas
    /// en cada punta para que se vean las columnas y aire arriba y abajo.
    /// </summary>
    /// <param name="vMin">Hasta donde baja lo dibujado, desde la cara de abajo (las cotas de estribos y el titulo); null = 20 cm.</param>
    /// <param name="vMax">Hasta donde sube, desde la cara de abajo (las cotas de varillas); null = 20 cm sobre la trabe.</param>
    public static CorteDeSeccion Alzado(ArmadoJson a, MarcoPieza m, double? vMin = null, double? vMax = null)
    {
        var b = a.BaseCm / 100;
        var h = a.AlturaCm / 100;
        var l = m.LargoM;

        var origen = m.En(a.BaseCm / 2, a.AlturaCm / 2, l / 2);
        var x = m.Eje.Unitario();
        var y = m.Ey.Unitario();
        var z = x.Cruz(y).Unitario();

        return new CorteDeSeccion(
            $"Alzado {a.Id.Trim()} - {l:0.00}m", origen, x, y, z,
            new V3(-(l / 2) - 0.60, vMin is { } v0 ? v0 - (h / 2) - 0.10 : -(h / 2) - 0.20, -(b / 2) - 0.02),
            new V3((l / 2) + 0.60, vMax is { } v1 ? v1 - (h / 2) + 0.05 : (h / 2) + 0.20, 0),
            new List<LlamadaDeCorte>(), new V3(0, -(h / 2) - 0.10, 0));
    }

    /// <summary>
    /// La seccion con los BASTONES que pasan por el corte (a media trabe), como varillas de lecho
    /// «Baston», para que salgan con su llamada: el «1 var. #5C» del baston al centro. Los de los
    /// extremos no llegan a media trabe y no se ponen. Sin bastones, la misma seccion.
    /// </summary>
    public static ArmadoJson ConBastonesDelCorte(ArmadoJson a, double largoM, double? enM = null)
    {
        if (!a.EsHorizontal || a.Bastones.Count == 0 || largoM <= 0)
        {
            return a;
        }

        var s = enM ?? (largoM / 2);
        var pasan = a.Bastones
            .Where(b => RecetaArmado.Tramos(b.Ubicacion, b.DistanciaM, largoM, a.MargenBastonesM)
                .Any(t => t.Ini <= s + 0.01 && t.Fin >= s - 0.01))
            .ToList();

        if (pasan.Count == 0)
        {
            return a;
        }

        var c = System.Text.Json.JsonSerializer.Deserialize<ArmadoJson>(System.Text.Json.JsonSerializer.Serialize(a)) ?? a;

        foreach (var b in pasan)
        {
            foreach (var x in b.XsCm)
            {
                c.Varillas.Add(new VarillaJson { Clave = b.Clave, DiamCm = b.DiamCm, XCm = x, YCm = b.YCm, Lecho = "Baston" });
            }
        }

        return c;
    }

    /// <summary>«1 var. #5C», «3 vars. #6C».</summary>
    private static string Texto(int n, string clave) => $"{n} {(n == 1 ? "var." : "vars.")} {clave}C";

    /// <summary>
    /// Las llamadas de los lechos, a la izquierda de la seccion: una por renglon de varillas
    /// del mismo diametro, con su cantidad -«2 vars. #3C»-, a la altura de su renglon.
    /// </summary>
    public static List<LlamadaDeCorte> Llamadas(ArmadoJson a)
    {
        var b = a.BaseCm / 100;
        var h = a.AlturaCm / 100;
        var res = new List<LlamadaDeCorte>();

        // Un renglon por altura; dentro de el, un grupo por diametro -el mas grueso primero-,
        // escalonados como en AutoCAD para que no se encimen.
        var renglones = a.Varillas
            .GroupBy(v => Math.Round(v.YCm, 1))
            .OrderByDescending(g => g.Key)
            .ToList();

        for (var r = 0; r < renglones.Count; r++)
        {
            var yBarra = (renglones[r].Key / 100) - (h / 2);

            // El de arriba escalona hacia ARRIBA, y su segundo grupo queda por encima de las
            // varillas; los demas hacia abajo. Es el LeaderLecho de AutoCAD.
            var haciaArriba = r == 0 && renglones.Count > 1;

            // El baston va en SU llamada aunque comparta diametro y altura con una corrida.
            var grupos = renglones[r]
                .GroupBy(v => (v.Clave, Baston: v.Lecho == "Baston"))
                .OrderByDescending(g => g.First().DiamCm)
                .ToList();

            for (var i = 0; i < grupos.Count; i++)
            {
                var g = grupos[i];
                var yEspina = yBarra - BajadaEspina + ((haciaArriba ? 1 : -1) * i * EscalonY);
                var xTexto = -(b / 2) - AireTexto - (i * EscalonX);

                var lineas = new List<TramoDeCorte>();
                var flechas = new List<FlechaDeCorte>();

                var xs = g.Select(v => (X: (v.XCm / 100) - (b / 2), R: v.DiamCm / 200))
                    .GroupBy(v => Math.Round(v.X, 4))
                    .Select(v => v.First())
                    .OrderBy(v => v.X)
                    .ToList();

                lineas.Add(new TramoDeCorte(xTexto, yEspina, xs.Max(v => v.X), yEspina));

                foreach (var (x, radio) in xs)
                {
                    var desdeAbajo = yEspina < yBarra;
                    var punta = desdeAbajo ? yBarra - radio : yBarra + radio;
                    var flecha = new FlechaDeCorte(x, punta, desdeAbajo);
                    var alto = LadoFlecha * Math.Sqrt(3) / 2;

                    lineas.Add(new TramoDeCorte(x, yEspina, x, desdeAbajo ? punta - alto : punta + alto));
                    flechas.Add(flecha);
                }

                res.Add(new LlamadaDeCorte(Texto(g.Count(), g.Key.Clave), xTexto, yEspina, lineas, flechas));
            }
        }

        return res;
    }

    /// <summary>
    /// Donde va cada corte, en metros de papel desde la esquina de abajo a la izquierda de su
    /// hoja: en renglones de izquierda a derecha, empezando arriba, y cuando la hoja se llena,
    /// en la siguiente. Devuelve la hoja -0, 1, 2...- y el CENTRO de cada corte, que es lo que
    /// pide Revit para colocar la vista.
    /// </summary>
    /// <param name="tamanos">Lo que mide cada corte en el papel: ancho y alto.</param>
    public static List<(int Hoja, double X, double Y)> Acomodo(
        IReadOnlyList<(double Ancho, double Alto)> tamanos, double anchoHoja, double altoHoja,
        double margen = 0.03, double aire = 0.01)
    {
        var res = new List<(int, double, double)>();
        var hoja = 0;
        var x = margen;
        var arriba = altoHoja - margen;
        var altoRenglon = 0.0;
        var enLaHoja = 0;

        foreach (var (w, hh) in tamanos)
        {
            // No cabe en el renglon: al siguiente. El primero de un renglon va siempre.
            if (x > margen && x + w > anchoHoja - margen)
            {
                x = margen;
                arriba -= altoRenglon + aire;
                altoRenglon = 0;
            }

            // No cabe en la hoja: a la siguiente. El primero de una hoja va siempre.
            if (enLaHoja > 0 && arriba - hh < margen)
            {
                hoja++;
                x = margen;
                arriba = altoHoja - margen;
                altoRenglon = 0;
                enLaHoja = 0;
            }

            res.Add((hoja, x + (w / 2), arriba - (hh / 2)));
            x += w + aire;
            altoRenglon = Math.Max(altoRenglon, hh);
            enLaHoja++;
        }

        return res;
    }

    /// <summary>
    /// El corte acomodado a como Revit DE VERDAD orienta la vista: su derecha y su arriba.
    /// </summary>
    /// <remarks>
    /// <para>
    /// En los cortes de columna Revit puede dejar la vista girada media vuelta (o un cuarto) respecto
    /// a lo pedido: las cotas salian abajo y a la izquierda, las llamadas a la derecha y la etiqueta
    /// arriba, al reves que en AutoCAD. Como los textos siempre se leen derechos, no se notaba que la
    /// vista estaba girada.
    /// </para>
    /// <para>
    /// Aqui se cambia el plan a los ejes de la vista y la seccion se gira igual -las varillas y, si
    /// hace falta, base por peralte-, para que las llamadas apunten a sus varillas y todo quede como en
    /// AutoCAD: cotas arriba y a la derecha, llamadas a la izquierda y la etiqueta abajo.
    /// </para>
    /// </remarks>
    public static (CorteDeSeccion Plan, ArmadoJson Armado) ALaVista(CorteDeSeccion plan, ArmadoJson a, V3 derecha, V3 arriba)
    {
        int S(double v) => Math.Abs(v) > 0.9 ? Math.Sign(v) : 0;

        // La pantalla en ejes del plan: X' = rx*x + ry*y, Y' = ux*x + uy*y.
        var (rx, ry) = (S(derecha.Punto(plan.EjeX)), S(derecha.Punto(plan.EjeY)));
        var (ux, uy) = (S(arriba.Punto(plan.EjeX)), S(arriba.Punto(plan.EjeY)));

        if (Math.Abs(rx) + Math.Abs(ry) != 1 || Math.Abs(ux) + Math.Abs(uy) != 1 || (rx == 1 && uy == 1))
        {
            return (plan, a);
        }

        var cambia = ry != 0;
        var b = a.BaseCm;
        var h = a.AlturaCm;
        var (b2, h2) = cambia ? (h, b) : (b, h);

        var girado = new ArmadoJson
        {
            Id = a.Id, Tipo = a.Tipo, BaseCm = b2, AlturaCm = h2, RecubrimientoCm = a.RecubrimientoCm,
            ClaveEstribo = a.ClaveEstribo, DiamEstriboCm = a.DiamEstriboCm, Elemento = a.Elemento, Rotulo = a.Rotulo,
            SeparacionesCm = a.SeparacionesCm, Bastones = a.Bastones, QuitarEstribosExtremos = a.QuitarEstribosExtremos,
            MargenBastonesM = a.MargenBastonesM,
            Varillas = a.Varillas.Select(v =>
            {
                var (x, y) = (v.XCm - (b / 2), v.YCm - (h / 2));
                return new VarillaJson
                {
                    Clave = v.Clave, DiamCm = v.DiamCm, Lecho = v.Lecho,
                    XCm = (rx * x) + (ry * y) + (b2 / 2),
                    YCm = (ux * x) + (uy * y) + (h2 / 2)
                };
            }).ToList()
        };

        var bm = b2 / 100;
        var hm = h2 / 100;

        var nuevo = plan with
        {
            EjeX = derecha.Unitario(),
            EjeY = arriba.Unitario(),
            Min = new V3(-(bm / 2) - AireIzquierda, -(hm / 2) - AireAbajo, plan.Min.Z),
            Max = new V3((bm / 2) + AireDerecha, (hm / 2) + AireArriba, plan.Max.Z),
            Llamadas = Llamadas(girado),
            PuntoDeEtiqueta = new V3(0, -(hm / 2) - AireEtiqueta, 0),
            YCotaBase = (hm / 2) + 0.06,
            XCotaAltura = (bm / 2) + 0.06
        };

        return (nuevo, girado);
    }

    /// <summary>
    /// Todas las secciones en UNA vista de dibujo: el centro de cada una, en metros del modelo, en
    /// renglones de izquierda a derecha y de arriba abajo, como la fila de secciones de AutoCAD.
    /// </summary>
    /// <remarks>
    /// Se pidio asi: un corte por seccion llenaba el navegador de vistas. Cada una ocupa su seccion
    /// mas el aire de las llamadas, las cotas y la etiqueta; el renglon mide lo que cabe en un A1 a 1:10.
    /// </remarks>
    public static List<(double X, double Y)> EnUnaVista(IReadOnlyList<ArmadoJson> armados, double anchoRenglonM = 7.5)
    {
        var tam = armados.Select(a => ((a.BaseCm / 100) + AireIzquierda + AireDerecha, (a.AlturaCm / 100) + AireArriba + AireAbajo)).ToList();
        var lugar = Acomodo(tam, anchoRenglonM, 1e6, 0, 0.10);

        // El centro de la CAJA de cada una pasado al centro de su SECCION, que tiene mas aire a la
        // izquierda y abajo.
        return armados.Select((a, i) => (
            lugar[i].X - (tam[i].Item1 / 2) + AireIzquierda + (a.BaseCm / 200),
            lugar[i].Y - 1e6 + (tam[i].Item2 / 2) - AireArriba - (a.AlturaCm / 200))).ToList();
    }

    /// <summary>Lo que mide el corte en el papel, a su escala.</summary>
    public static (double Ancho, double Alto) EnPapel(CorteDeSeccion c) =>
        ((c.Max.X - c.Min.X) / Escala, (c.Max.Y - c.Min.Y) / Escala);

    /// <summary>
    /// El nombre de un corte nuevo que no choque con las vistas que ya hay: «Corte T-01», y si
    /// existe, «Corte T-01 (2)», «(3)»…
    /// </summary>
    public static string NombreLibre(string deseado, ICollection<string> existentes)
    {
        var nombre = deseado.Trim().Length == 0 ? "Corte" : deseado.Trim();
        var res = nombre;

        for (var i = 2; existentes.Contains(res); i++)
        {
            res = $"{nombre} ({i})";
        }

        return res;
    }

    /// <summary>
    /// El renglon del estribo como lo rotula AutoCAD -«Estr. #3C @15 cm», o «@10-15-10 cm» si
    /// las zonas van distintas-, para archivos cuyo rotulo no lo trae.
    /// </summary>
    public static string EstriboComoAutoCad(ArmadoJson a)
    {
        var clave = a.ClaveEstribo.Trim();

        if (clave.Length == 0 || a.SeparacionesCm is not { Count: > 0 } sep)
        {
            return string.Empty;
        }

        var texto = sep.Distinct().Count() == 1
            ? Cm(sep[0])
            : string.Join("-", sep.Select(Cm));

        return $"Estr. {clave}C @{texto} cm";
    }

    private static string Cm(double v) =>
        v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
}
