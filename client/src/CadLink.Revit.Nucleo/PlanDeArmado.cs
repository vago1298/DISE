namespace CadLink.Revit.Nucleo;

// ============================================================================
//  DEL ARMADO DE LA TABLA A VARILLAS EN EL ESPACIO
//
//  Todo lo que se puede decidir sin Revit: los puntos de cada varilla, hacia donde dobla su
//  gancho y como se agrupan los estribos en juegos. El complemento solo convierte esto en
//  llamadas a la Revit API (Armador.cs).
//
//  Unidades: METROS en todo este archivo, en coordenadas del modelo. La conversion a pies
//  -las unidades internas de Revit- la hace el complemento, en Unidades.cs.
// ============================================================================

/// <summary>Un vector o un punto en metros.</summary>
public readonly record struct V3(double X, double Y, double Z)
{
    public static V3 operator +(V3 a, V3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);

    public static V3 operator -(V3 a, V3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);

    public static V3 operator -(V3 a) => new(-a.X, -a.Y, -a.Z);

    public static V3 operator *(V3 a, double k) => new(a.X * k, a.Y * k, a.Z * k);

    public double Punto(V3 b) => (X * b.X) + (Y * b.Y) + (Z * b.Z);

    public V3 Cruz(V3 b) => new((Y * b.Z) - (Z * b.Y), (Z * b.X) - (X * b.Z), (X * b.Y) - (Y * b.X));

    public double Largo => Math.Sqrt(Punto(this));

    public V3 Unitario()
    {
        var l = Largo;
        return l < 1e-12 ? this : this * (1 / l);
    }

    public static V3 Arriba => new(0, 0, 1);
}

/// <summary>
/// Donde esta la pieza: la esquina de su seccion y sus tres direcciones.
/// </summary>
/// <param name="Origen">
/// La esquina de abajo a la izquierda de la seccion en el ARRANQUE de la pieza. Es el (0, 0)
/// de las coordenadas de la tabla.
/// </param>
/// <param name="Eje">A lo largo de la pieza, unitario.</param>
/// <param name="Ex">Hacia donde crece la X de la seccion -su base-, unitario.</param>
/// <param name="Ey">Hacia donde crece la Y -su peralte-, unitario.</param>
/// <param name="LargoM">Lo que mide la pieza a lo largo de <paramref name="Eje"/>.</param>
public sealed record MarcoPieza(V3 Origen, V3 Eje, V3 Ex, V3 Ey, double LargoM)
{
    /// <summary>Un punto de la seccion, en cm, a <paramref name="sM"/> metros del arranque.</summary>
    public V3 En(double xCm, double yCm, double sM) =>
        Origen + (Ex * (xCm / 100)) + (Ey * (yCm / 100)) + (Eje * sM);

    /// <summary>
    /// El marco recortado a lo que mide la pieza DE VERDAD a lo largo de su eje: de cara a cara.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Es el «armadura totalmente fuera de su anfitrion».</b> La linea de una trabe se dibuja
    /// de centro a centro de columna, pero Revit recorta su solido en la CARA de la columna. Con
    /// el largo de la linea, el primer y el ultimo estribo -a 5 cm de la punta- caian DENTRO
    /// de la columna: fuera de la trabe. Y las corridas, los bastones y las zonas de estribos
    /// se median desde el centro de la columna y no desde su paño, como en el alzado.
    /// </para>
    /// <para>
    /// Con los puntos del solido proyectados en el eje se saca donde empieza y acaba la pieza.
    /// Sin puntos, o si dan algo absurdo, se queda como estaba.
    /// </para>
    /// </remarks>
    public MarcoPieza AlLargoDe(IEnumerable<V3> puntosDelSolido)
    {
        var s = puntosDelSolido.Select(p => (p - Origen).Punto(Eje)).ToList();

        if (s.Count < 2)
        {
            return this;
        }

        var (min, max) = (s.Min(), s.Max());

        // Una pieza de menos de 5 cm, o que se sale mas de un metro de su linea, no es una
        // trabe de verdad: mejor la linea.
        if (max - min < 0.05 || min < -1 || max > LargoM + 1)
        {
            return this;
        }

        return this with { Origen = Origen + (Eje * min), LargoM = max - min };
    }

    /// <summary>
    /// El marco de una trabe <b>horizontal</b>: su linea en planta, y la cara de abajo.
    /// </summary>
    /// <param name="p1">Arranque de su linea de colocacion.</param>
    /// <param name="p2">Final.</param>
    /// <param name="zCaraInferior">La cota de su cara de abajo.</param>
    /// <param name="baseCm">El ancho, para centrar la seccion en la linea.</param>
    /// <remarks>
    /// La X de la seccion va a la IZQUIERDA del eje mirando del arranque al final, y la Y hacia
    /// arriba. Con secciones simetricas da igual el sentido, que es lo normal en una trabe.
    /// </remarks>
    public static MarcoPieza DeTrabe(V3 p1, V3 p2, double zCaraInferior, double baseCm)
    {
        var plano = new V3(p2.X - p1.X, p2.Y - p1.Y, 0);
        var eje = plano.Unitario();
        var ex = V3.Arriba.Cruz(eje).Unitario();
        var ancho = baseCm / 100;

        var origen = new V3(p1.X, p1.Y, zCaraInferior) - (ex * (ancho / 2));

        return new MarcoPieza(origen, eje, ex, V3.Arriba, plano.Largo);
    }

    /// <summary>
    /// El marco de una trabe INCLINADA: el eje sigue su linea con la pendiente, X de lado (siempre
    /// horizontal) e Y perpendicular al eje hacia arriba. La seccion se acomoda con su SOLIDO: la
    /// cara de abajo y el centro de lado salen de los puntos, porque la linea de Revit puede ir arriba,
    /// al centro o abajo de la pieza. Los estribos quedan perpendiculares al eje.
    /// </summary>
    /// <returns>Null si la linea es vertical o no hay solido que medir.</returns>
    public static MarcoPieza? DeTrabeInclinada(V3 p1, V3 p2, IReadOnlyList<V3> puntosDelSolido, double baseCm)
    {
        var d = p2 - p1;
        var eje = d.Unitario();
        var ex = V3.Arriba.Cruz(eje);

        if (d.Largo < 0.05 || ex.Largo < 1e-6 || puntosDelSolido.Count < 4)
        {
            return null;
        }

        ex = ex.Unitario();
        var ey = eje.Cruz(ex).Unitario();

        var lados = puntosDelSolido.Select(p => (p - p1).Punto(ex)).ToList();
        var alto = puntosDelSolido.Select(p => (p - p1).Punto(ey)).ToList();
        var centroLado = (lados.Min() + lados.Max()) / 2;
        var origen = p1 + (ex * (centroLado - (baseCm / 200))) + (ey * alto.Min());

        return new MarcoPieza(origen, eje, ex, ey, d.Largo).AlLargoDe(puntosDelSolido);
    }

    /// <summary>El marco de una columna vertical: su centro, sus caras y sus dos lados.</summary>
    /// <param name="centro">El centro de la seccion en planta, a cualquier cota.</param>
    /// <param name="ladoX">Hacia donde va su base -el lado X de la familia-.</param>
    /// <param name="ladoY">Hacia donde va su peralte.</param>
    public static MarcoPieza DeColumna(
        V3 centro, V3 ladoX, V3 ladoY, double zBase, double zTope, double baseCm, double alturaCm)
    {
        var ex = new V3(ladoX.X, ladoX.Y, 0).Unitario();
        var ey = new V3(ladoY.X, ladoY.Y, 0).Unitario();

        var origen = new V3(centro.X, centro.Y, zBase)
                     - (ex * (baseCm / 200)) - (ey * (alturaCm / 200));

        return new MarcoPieza(origen, V3.Arriba, ex, ey, zTope - zBase);
    }

    /// <summary>
    /// La columna orientada por su SOLIDO: el giro de la pieza y cual de sus lados es la base.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Con solo el lado de la familia (HandOrientation) el armado salia girado 90° en las columnas
    /// cuyo tipo de Revit tiene los lados al reves que la fila de CadLink: un castillo «K 15X25» de
    /// Revit mide 25 a lo largo de su lado y la fila 15 x 25 pone la base de 15 ahi. La jaula quedaba
    /// atravesada, con media seccion fuera del concreto.
    /// </para>
    /// <para>
    /// Ahora se mide lo que ocupa el solido a lo largo de los dos lados de la pieza y la base de la
    /// fila se pone en el que mejor le cuadra. El centro tambien sale del solido, no del punto de
    /// insercion, que en algunas familias esta en una esquina. Sin puntos, se queda como antes.
    /// </para>
    /// </remarks>
    public static MarcoPieza DeColumnaMedida(
        IReadOnlyList<V3> puntos, V3 centro, V3 ladoX, V3 ladoY,
        double zBase, double zTope, double baseCm, double alturaCm)
    {
        var ex = new V3(ladoX.X, ladoX.Y, 0).Unitario();
        var ey = new V3(ladoY.X, ladoY.Y, 0).Unitario();

        if (puntos.Count < 4)
        {
            return DeColumna(centro, ex, ey, zBase, zTope, baseCm, alturaCm);
        }

        var ux = puntos.Select(p => p.Punto(ex)).ToList();
        var uy = puntos.Select(p => p.Punto(ey)).ToList();
        var anchoX = (ux.Max() - ux.Min()) * 100;
        var anchoY = (uy.Max() - uy.Min()) * 100;

        // El centro de la planta del solido.
        var c = (ex * ((ux.Max() + ux.Min()) / 2)) + (ey * ((uy.Max() + uy.Min()) / 2));
        var centroSolido = new V3(c.X, c.Y, centro.Z);

        var derecho = Math.Abs(baseCm - anchoX) + Math.Abs(alturaCm - anchoY);
        var girado = Math.Abs(baseCm - anchoY) + Math.Abs(alturaCm - anchoX);

        if (girado + 0.5 < derecho)
        {
            // La base va a lo largo de ey; ey nuevo = -ex, para que ex x ey siga apuntando arriba.
            (ex, ey) = (ey, -ex);
        }

        return DeColumna(centroSolido, ex, ey, zBase, zTope, baseCm, alturaCm);
    }
}

/// <summary>Si la columna sigue arriba o abajo, y el traslape en diametros de la varilla.</summary>
public sealed record ContinuidadColumna(bool Arriba, bool Abajo, double TraslapeDiametros = 40)
{
    /// <summary>
    /// Las varillas de la pieza de ARRIBA (su punto en la base y su diametro, en m), SOLO cuando su
    /// recubrimiento es otro -un dado de 5 cm bajo una columna de 3 cm-: entonces la varilla de abajo
    /// se desvia hasta quedar AL LADO de la de arriba, en vez de solo un diametro. Null = como siempre.
    /// </summary>
    public IReadOnlyList<(V3 Punto, double DiamM)>? BarrasArriba { get; init; }
}

/// <summary>Que clase de varilla es, para elegir el estilo de Revit.</summary>
public enum EstiloVarilla
{
    /// <summary>Longitudinal: corrida, lateral o baston.</summary>
    Longitudinal,

    /// <summary>Estribo.</summary>
    Estribo
}

/// <summary>El gancho que lleva cada punta.</summary>
public enum GanchoVarilla
{
    Ninguno,

    /// <summary>90°, de 12 diametros: el de las corridas y los bastones.</summary>
    De90,

    /// <summary>135°: el sismico del estribo.</summary>
    De135
}

/// <summary>
/// Hacia donde dobla un gancho, como lo pide Revit: a la izquierda o a la derecha de la
/// varilla mirandola con su normal hacia uno.
/// </summary>
public enum LadoGancho
{
    Izquierda,
    Derecha
}

/// <summary>Una varilla lista para crear en Revit.</summary>
/// <param name="Puntos">Su eje, como poligonal: dos puntos una recta, cinco un estribo.</param>
/// <param name="Normal">
/// La normal del plano de la varilla. En las longitudinales, la X de la seccion; en los
/// estribos, el eje de la pieza, que es tambien hacia donde se reparte el juego.
/// </param>
/// <param name="Cuenta">Cuantas iguales lleva el juego; 1 si va sola.</param>
/// <param name="PasoM">La separacion del juego.</param>
/// <param name="Que">Para el informe: <c>corrida</c>, <c>baston</c>, <c>estribo</c>.</param>
public sealed record VarillaArmada(
    string Clave, double DiamM, EstiloVarilla Estilo, List<V3> Puntos,
    GanchoVarilla GanchoIni, GanchoVarilla GanchoFin, LadoGancho LadoIni, LadoGancho LadoFin,
    V3 Normal, int Cuenta, double PasoM, string Que);

/// <summary>Un juego de estribos iguales a la misma separacion.</summary>
public readonly record struct JuegoDeEstribos(double InicioM, int Cuenta, double PasoM);

/// <summary>
/// Arma las varillas de una pieza a partir de su armado y de donde esta.
/// </summary>
public static class PlanDeArmado
{
    /// <summary>
    /// Junta los estribos en juegos de separacion constante, que es como los reparte Revit:
    /// un juego por zona en vez de cien estribos sueltos.
    /// </summary>
    /// <remarks>
    /// Se corta un juego en cuanto la separacion cambia mas de 1 mm. Un estribo suelto -el de
    /// una frontera entre zonas, por ejemplo- queda como juego de uno.
    /// </remarks>
    public static List<JuegoDeEstribos> Juegos(IReadOnlyList<double> centros)
    {
        var res = new List<JuegoDeEstribos>();
        var orden = centros.OrderBy(c => c).ToList();
        var i = 0;

        while (i < orden.Count)
        {
            if (i == orden.Count - 1)
            {
                res.Add(new JuegoDeEstribos(orden[i], 1, 0));
                break;
            }

            var paso = orden[i + 1] - orden[i];
            var j = i + 1;

            while (j + 1 < orden.Count && Math.Abs((orden[j + 1] - orden[j]) - paso) <= 0.001)
            {
                j++;
            }

            res.Add(new JuegoDeEstribos(orden[i], j - i + 1, paso));
            i = j + 1;
        }

        return res;
    }

    /// <summary>
    /// De que lado queda el gancho para Revit, a partir de hacia donde tiene que doblar.
    /// </summary>
    /// <param name="normal">La normal de la varilla.</param>
    /// <param name="tangente">La direccion de la varilla en esa punta, del arranque al final.</param>
    /// <param name="haciaDonde">Hacia donde tiene que ir el gancho.</param>
    /// <remarks>
    /// <b>Es la suposicion mas delicada de todo el armado</b>, porque no se ha podido comprobar
    /// en Revit: la izquierda se toma como <c>normal x tangente</c>. Si en la primera prueba los
    /// ganchos salen hacia fuera de la pieza, se invierte aqui y en ningun otro sitio.
    /// </remarks>
    public static LadoGancho Lado(V3 normal, V3 tangente, V3 haciaDonde) =>
        normal.Cruz(tangente).Punto(haciaDonde) >= 0 ? LadoGancho.Izquierda : LadoGancho.Derecha;

    /// <summary>
    /// Cuanto se mete hacia dentro cada varilla de ESQUINA para quedar asentada en el doblez del
    /// estribo, en cm por cada lado.
    /// </summary>
    /// <remarks>
    /// <para>
    /// En el plano de AutoCAD el estribo da la vuelta ABRAZANDO la varilla de la esquina. En
    /// Revit el doblez del estribo lo pone el tipo de armadura -su «Diametro de curvatura de
    /// estribo/tirante», 4 db por norma- y es mas abierto que la varilla: con la varilla puesta
    /// como si la esquina fuera en escuadra, quedaba un hueco entre la varilla y el doblez y
    /// el estribo no la abrazaba.
    /// </para>
    /// <para>
    /// Asentada, la varilla toca el doblez por dentro: su centro va sobre la diagonal, a
    /// <c>R − r</c> del centro del doblez. Medido desde las caras interiores del estribo eso da
    /// <c>R − (R − r)/√2</c>, en lugar de <c>r</c>. Con un doblez que no pasa de la varilla no se
    /// mueve nada.
    /// </para>
    /// </remarks>
    /// <param name="radioInteriorCm">El radio interior del doblez del estribo.</param>
    /// <param name="radioVarillaCm">El radio de la varilla de la esquina.</param>
    public static double AsientoEnElDoblez(double radioInteriorCm, double radioVarillaCm) =>
        radioInteriorCm > radioVarillaCm
            ? (radioInteriorCm - radioVarillaCm) * (1 - (1 / Math.Sqrt(2)))
            : 0;

    /// <summary>Todas las varillas de una pieza.</summary>
    /// <param name="radioInteriorEstriboCm">
    /// El radio interior del doblez del estribo en Revit -medio «Diametro de curvatura de
    /// estribo/tirante» de su tipo de armadura-. Con el, las varillas de esquina se asientan en
    /// el doblez, como en el plano de AutoCAD. Cero: como estan en la tabla.
    /// </param>
    /// <param name="continuidad">
    /// En columnas: si sigue otra columna ARRIBA, las longitudinales suben rectas y pasan el traslape
    /// (40 diametros) a la de arriba, sin gancho; si viene otra DEBAJO, arrancan rectas (ahi traslapan
    /// las de la columna de abajo). Null = como siempre, con gancho en las dos puntas.
    /// </param>
    public static List<VarillaArmada> Armar(
        ArmadoJson a, ArmadoBarraJson ab, MarcoPieza m, double radioInteriorEstriboCm = 0,
        ContinuidadColumna? continuidad = null, (double IniM, double FinM)? anclaje = null,
        (bool Ini, bool Fin)? bajarEnColumna = null)
    {
        // TRABES: cuanto entra el armado en la columna de cada punta, desde el PAÑO hasta la cara de
        // atras menos el recubrimiento. Cero = sin columna: acaba en su recubrimiento, como antes.
        var (anIni, anFin) = a.EsHorizontal && anclaje is { } an ? (Math.Max(0, an.IniM), Math.Max(0, an.FinM)) : (0.0, 0.0);
        var res = new List<VarillaArmada>();
        var rec = a.RecubrimientoCm / 100;
        var horizontal = a.EsHorizontal;

        // Las esquinas: la X mas chica o mas grande Y la Y mas chica o mas grande de todas.
        var xs = a.Varillas.Select(v => v.XCm).DefaultIfEmpty().ToList();
        var ys = a.Varillas.Select(v => v.YCm).DefaultIfEmpty().ToList();
        var (xMin, xMax, yMin, yMax) = (xs.Min(), xs.Max(), ys.Min(), ys.Max());

        // ---------- Las longitudinales ----------
        //
        // De recubrimiento a recubrimiento a lo largo de la pieza, TODAS con su gancho de 90° al
        // inicio y al final, doblado hacia el centro de la seccion: se pidio asi, para que sea real
        // (antes la columna y las laterales iban rectas).
        var cxSec = a.BaseCm / 2;
        var cySec = a.AlturaCm / 2;
        foreach (var v in a.Varillas)
        {
            var (x, y) = (v.XCm, v.YCm);

            var izq = Math.Abs(x - xMin) < 0.5;
            var der = Math.Abs(x - xMax) < 0.5;
            var aba = Math.Abs(y - yMin) < 0.5;
            var arr = Math.Abs(y - yMax) < 0.5;

            if (a.EstriboXsCm is null
                && a.DiamEstriboCm > 0 && (izq || der) && (aba || arr) && xMax - xMin > 1 && yMax - yMin > 1)
            {
                var d = AsientoEnElDoblez(radioInteriorEstriboCm, v.DiamCm / 2);
                x += izq ? d : -d;
                y += aba ? d : -d;
            }

            var p1 = m.En(x, y, anIni > 0 ? -anIni : rec);
            var p2 = m.En(x, y, anFin > 0 ? m.LargoM + anFin : m.LargoM - rec);

            // Hacia el centro: en la trabe, arriba/abajo como antes; si no, hacia el centro de la seccion.
            V3 hacia;

            if (horizontal && v.Lecho is "Superior" or "Inferior")
            {
                hacia = v.Lecho == "Superior" ? m.Ey * -1 : m.Ey;
            }
            else
            {
                var dx = cxSec - x;
                var dy = cySec - y;
                hacia = Math.Abs(dx) + Math.Abs(dy) < 0.5 ? m.Ey : ((m.Ex * dx) + (m.Ey * dy)).Unitario();
            }

            var tan = (p2 - p1).Unitario();
            var normal = tan.Cruz(hacia).Unitario();
            // Las LATERALES de la trabe (las del medio de los costados) van RECTAS, sin gancho.
            var lateral = horizontal && v.Lecho == "Lateral";
            var ganchoIni = !lateral;
            var ganchoFin = !lateral;

            // CONTINUIDAD DE COLUMNAS: un TRASLAPE DE VERDAD, no una varilla corrida. La de abajo
            // sube, se desvia un diametro hacia dentro con la pendiente 1:6 de norma justo antes de la
            // cara de arriba de su columna y entra 40 diametros en la de arriba, AL LADO de la varilla
            // de esa columna (que arranca en su base en su lugar). Asi se ven las dos varillas
            // empalmadas los 40d, como en el detalle estructural.
            List<V3>? conDesvio = null;
            var desvioEn = new V3(0, 0, 0);

            if (!horizontal && continuidad is { } cc)
            {
                if (cc.Arriba)
                {
                    var db = v.DiamCm / 100;
                    var corrido = hacia * db;

                    // RECUBRIMIENTOS DISTINTOS (dado bajo columna): un diametro no alcanza, la varilla
                    // de abajo quedaba lejos de la de arriba. Se lleva hasta pegarse a la varilla de
                    // arriba mas cercana, por su lado de dentro.
                    if (cc.BarrasArriba is { Count: > 0 } arriba)
                    {
                        var tope = m.En(x, y, m.LargoM);
                        var eje = m.Eje.Unitario();

                        V3 EnPlanta(V3 d) => d - (eje * d.Punto(eje));

                        var (bp, bd) = arriba.OrderBy(b => EnPlanta(b.Punto - tope).Largo).First();
                        var aLa = EnPlanta(bp - tope);

                        if (aLa.Largo < 0.25)
                        {
                            corrido = aLa + (hacia * ((db + bd) / 2));
                        }
                    }

                    var subida = 6 * Math.Max(db, corrido.Largo);

                    // UN TRAMO RECTO ABAJO QUE ALCANCE PARA EL GANCHO. Con el desvio grande de las
                    // esquinas del dado (en diagonal hasta la varilla de la columna), el 1:6 pedia mas
                    // altura que la del dado: el desvio arrancaba a un diametro del fondo, junto al
                    // gancho de 90°, el doblez no cabia y Revit BORRABA la varilla. Se deja abajo al
                    // menos 12 diametros (y 15 cm) rectos; si entonces no cabe el 1:6, se empina.
                    var recto = rec + Math.Max(12 * db, 0.15);
                    var z0 = Math.Max(rec + db, m.LargoM - subida);

                    if (z0 < recto)
                    {
                        z0 = Math.Min(recto, m.LargoM - Math.Max(2 * corrido.Largo, 4 * db));
                        z0 = Math.Max(z0, rec + (4 * db));
                    }
                    var desvio0 = m.En(x, y, z0);
                    var desvio1 = m.En(x, y, m.LargoM) + corrido;
                    var punta = m.En(x, y, m.LargoM + (cc.TraslapeDiametros * db)) + corrido;

                    conDesvio = new List<V3> { p1, desvio0, desvio1, punta };
                    desvioEn = corrido;
                    ganchoFin = false;
                }

                if (cc.Abajo)
                {
                    p1 = m.En(x, y, 0);
                    ganchoIni = false;
                }
            }

            if (conDesvio is not null)
            {
                conDesvio[0] = p1;

                // EL PLANO DE LA VARILLA ES EL DE SU DESVIO. Con recubrimientos distintos el desvio va
                // hacia la varilla de arriba, que no siempre esta en la direccion del centro (en las
                // esquinas, si dado y columna no son concentricos o no son cuadrados): con la normal
                // de antes la varilla no era plana, Revit no la aceptaba y las 4 esquinas se perdian.
                // El gancho de abajo va en ese mismo plano, del lado de dentro.
                var hPlano = hacia;
                var nPlano = normal;

                if (desvioEn.Largo > 1e-6)
                {
                    var dp = desvioEn.Unitario();
                    hPlano = dp.Punto(hacia) >= 0 ? dp : dp * -1;
                    nPlano = tan.Cruz(hPlano).Unitario();
                }

                var lado = Lado(nPlano, tan, hPlano);
                res.Add(new VarillaArmada(v.Clave, v.DiamCm / 100, EstiloVarilla.Longitudinal, conDesvio,
                    ganchoIni ? GanchoVarilla.De90 : GanchoVarilla.Ninguno, GanchoVarilla.Ninguno,
                    lado, lado, nPlano, 1, 0, "traslape"));
                continue;
            }

            // CRUCE EN LA COLUMNA: si otra trabe llega a la misma columna de lado, las de arriba
            // de ESTA bajan un diametro (y las de abajo suben uno) dentro de la columna, con su
            // desvio 1:6 justo antes del paño, para no chocar con las de la otra direccion.
            if (horizontal && bajarEnColumna is { } bj && v.Lecho is "Superior" or "Inferior"
                && ((bj.Ini && anIni > 0) || (bj.Fin && anFin > 0)))
            {
                var db = v.DiamCm / 100;
                var o = hacia * db;
                var rampa = 6 * db;
                var pts = new List<V3>();
                var bIni = bj.Ini && anIni > 0;
                var bFin = bj.Fin && anFin > 0;

                if (m.LargoM > (bIni ? rampa : 0) + (bFin ? rampa : 0) + 0.10)
                {
                    if (bIni)
                    {
                        pts.Add(p1 + o);
                        pts.Add(m.En(x, y, 0) + o);
                        pts.Add(m.En(x, y, rampa));
                    }
                    else
                    {
                        pts.Add(p1);
                    }

                    if (bFin)
                    {
                        pts.Add(m.En(x, y, m.LargoM - rampa));
                        pts.Add(m.En(x, y, m.LargoM) + o);
                        pts.Add(p2 + o);
                    }
                    else
                    {
                        pts.Add(p2);
                    }

                    var ladoB = Lado(normal, tan, hacia);
                    res.Add(new VarillaArmada(v.Clave, db, EstiloVarilla.Longitudinal, pts,
                        ganchoIni ? GanchoVarilla.De90 : GanchoVarilla.Ninguno,
                        ganchoFin ? GanchoVarilla.De90 : GanchoVarilla.Ninguno,
                        ladoB, ladoB, normal, 1, 0, "corrida"));
                    continue;
                }
            }

            res.Add(Longitudinal(v.Clave, v.DiamCm, p1, p2, ganchoIni, ganchoFin, hacia, normal,
                v.Lecho == "Lateral" ? "lateral" : "corrida"));
        }

        // ---------- Los bastones ----------
        //
        // Ya vienen colocados: CadLink calculo sus tramos con la longitud de esta pieza, con la
        // misma cuenta del alzado.
        foreach (var t in ab.Bastones)
        {
            var hacia = t.Lecho == "Superior" ? m.Ey * -1 : m.Ey;

            // El baston de la punta entra en la columna igual que las corridas, con su gancho.
            var ini = anIni > 0 && t.IniM <= a.MargenBastonesM + 0.02 ? -anIni : t.IniM;
            var fin = anFin > 0 && t.FinM >= m.LargoM - a.MargenBastonesM - 0.02 ? m.LargoM + anFin : t.FinM;

            foreach (var x in t.XsCm)
            {
                res.Add(Longitudinal(t.Clave, t.DiamCm,
                    m.En(x, t.YCm, ini), m.En(x, t.YCm, fin),
                    t.GanchoIni, t.GanchoFin, hacia, m.Ex, "baston"));
            }
        }

        // ---------- Los estribos, en juegos ----------
        //
        // Por el eje del alambre: medio diametro por dentro del recubrimiento. Arranca y acaba
        // en la esquina de arriba a la derecha, que es donde CadLink pone el gancho sismico, y
        // da la vuelta por arriba, la izquierda y abajo.
        var de = a.DiamEstriboCm;

        if (de > 0 && ab.EstribosM.Count > 0)
        {
            var c = a.RecubrimientoCm + (de / 2);
            var x1 = c;
            var x2 = a.BaseCm - c;
            var y1 = c;
            var y2 = a.AlturaCm - c;

            // EL ESTRIBO QUE SIGUE LA FORMA (cumbrera): el contorno real, cerrado, con sus 135°.
            if (a.EstriboXsCm is { Count: >= 3 } fx && a.EstriboYsCm is { } fy && fy.Count == fx.Count)
            {
                var cxE = fx.Average();
                var cyE = fy.Average();

                foreach (var j in Juegos(ab.EstribosM))
                {
                    var s = j.InicioM;
                    var puntos = fx.Select((xx, k) => m.En(xx, fy[k], s)).ToList();
                    puntos.Add(puntos[0]);

                    var haciaDentro = (m.En(cxE, cyE, s) - puntos[0]).Unitario();
                    var tIni = (puntos[1] - puntos[0]).Unitario();
                    var tFin = (puntos[^1] - puntos[^2]).Unitario();

                    res.Add(new VarillaArmada(
                        a.ClaveEstribo, de / 100, EstiloVarilla.Estribo, puntos,
                        GanchoVarilla.De135, GanchoVarilla.De135,
                        Lado(m.Eje, tIni, haciaDentro), Lado(m.Eje, tFin, haciaDentro),
                        m.Eje, j.Cuenta, j.PasoM, "estribo"));
                }
            }
            else if (x2 > x1 && y2 > y1)
            {
                foreach (var j in Juegos(ab.EstribosM))
                {
                    var s = j.InicioM;

                    var puntos = new List<V3>
                    {
                        m.En(x2, y2, s), m.En(x1, y2, s), m.En(x1, y1, s),
                        m.En(x2, y1, s), m.En(x2, y2, s)
                    };

                    // El gancho de 135° va hacia el centro de la seccion, en las dos puntas.
                    var centro = m.En(a.BaseCm / 2, a.AlturaCm / 2, s);
                    var haciaDentro = (centro - puntos[0]).Unitario();

                    var tIni = (puntos[1] - puntos[0]).Unitario();
                    var tFin = (puntos[4] - puntos[3]).Unitario();

                    res.Add(new VarillaArmada(
                        a.ClaveEstribo, de / 100, EstiloVarilla.Estribo, puntos,
                        GanchoVarilla.De135, GanchoVarilla.De135,
                        Lado(m.Eje, tIni, haciaDentro), Lado(m.Eje, tFin, haciaDentro),
                        m.Eje, j.Cuenta, j.PasoM, "estribo"));

                    // EL DIAMANTE Y LAS GRAPAS, en cada estribo y pegados a el: formas de estribo de
                    // Revit (StirrupTie) con su gancho de 135°, el diamante cerrado y la grapa abierta.
                    var corre = 0.0;

                    foreach (var ex in a.Extras)
                    {
                        if (ex.XsCm.Count < 2 || ex.XsCm.Count != ex.YsCm.Count || ex.DiamCm <= 0)
                        {
                            continue;
                        }

                        corre += ((de + ex.DiamCm) / 2) / 100;
                        var se = s + corre;
                        var pe = ex.XsCm.Select((xx, k) => m.En(xx, ex.YsCm[k], se)).ToList();

                        if (ex.Cerrado)
                        {
                            pe.Add(pe[0]);
                        }

                        var ce = m.En(a.BaseCm / 2, a.AlturaCm / 2, se);
                        var t0 = (pe[1] - pe[0]).Unitario();
                        var t1 = (pe[^1] - pe[^2]).Unitario();
                        var h0 = (ce - pe[0]).Unitario();
                        var h1 = (ce - pe[^1]).Unitario();

                        if (!ex.Cerrado)
                        {
                            // La grapa: los dos ganchos hacia el mismo lado, hacia dentro de la seccion.
                            var perp = m.Eje.Cruz(t0).Unitario();
                            h0 = perp.Punto(ce - pe[0]) >= 0 ? perp : perp * -1;
                            h1 = h0;
                        }

                        res.Add(new VarillaArmada(
                            ex.Clave, ex.DiamCm / 100, EstiloVarilla.Estribo, pe,
                            GanchoVarilla.De135, GanchoVarilla.De135,
                            Lado(m.Eje, t0, h0), Lado(m.Eje, t1, h1),
                            m.Eje, j.Cuenta, j.PasoM, ex.Que));
                    }
                }
            }
        }

        return res;
    }

    /// <summary>
    /// Donde quedan las longitudinales de una seccion en la base de su pieza (con el asiento de las
    /// de esquina en el doblez del estribo, igual que en <see cref="Armar"/>), y su diametro, en m.
    /// </summary>
    public static List<(V3 Punto, double DiamM)> BarrasEnLaBase(ArmadoJson a, MarcoPieza m, double radioInteriorEstriboCm = 0)
    {
        var xs = a.Varillas.Select(v => v.XCm).DefaultIfEmpty().ToList();
        var ys = a.Varillas.Select(v => v.YCm).DefaultIfEmpty().ToList();
        var (xMin, xMax, yMin, yMax) = (xs.Min(), xs.Max(), ys.Min(), ys.Max());
        var res = new List<(V3, double)>();

        foreach (var v in a.Varillas)
        {
            var (x, y) = (v.XCm, v.YCm);
            var izq = Math.Abs(x - xMin) < 0.5;
            var der = Math.Abs(x - xMax) < 0.5;
            var aba = Math.Abs(y - yMin) < 0.5;
            var arr = Math.Abs(y - yMax) < 0.5;

            if (a.DiamEstriboCm > 0 && (izq || der) && (aba || arr) && xMax - xMin > 1 && yMax - yMin > 1)
            {
                var d = AsientoEnElDoblez(radioInteriorEstriboCm, v.DiamCm / 2);
                x += izq ? d : -d;
                y += aba ? d : -d;
            }

            res.Add((m.En(x, y, 0), v.DiamCm / 100));
        }

        return res;
    }

    private static VarillaArmada Longitudinal(
        string clave, double diamCm, V3 p1, V3 p2, bool ganchoIni, bool ganchoFin,
        V3 hacia, V3 normal, string que)
    {
        var t = (p2 - p1).Unitario();
        var lado = Lado(normal, t, hacia);

        return new VarillaArmada(
            clave, diamCm / 100, EstiloVarilla.Longitudinal, new List<V3> { p1, p2 },
            ganchoIni ? GanchoVarilla.De90 : GanchoVarilla.Ninguno,
            ganchoFin ? GanchoVarilla.De90 : GanchoVarilla.Ninguno,
            lado, lado, normal, 1, 0, que);
    }
}
