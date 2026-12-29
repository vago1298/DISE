namespace CadLink.Memorias.Calculo;

// ============================================================================
//  DONDE VA CADA VARILLA, CADA ALAMBRE Y CADA ESTRIBO DEL MURO (LO QUE DIBUJA DibujoDeRefuerzo)
//
//  Las cuentas del dibujo del refuerzo, aparte del dibujo para probarlas con los datos del libro. En
//  cm, con x a lo largo del muro desde la cara de afuera de su castillo (o desde su orilla, en los de
//  concreto) y la altura desde la cara de arriba de la dala de abajo (o desde la base del muro).
//
//  MAMPOSTERIA CONFINADA (NTC-Mamposteria 2023):
//    - varillas en las juntas (6.5.3): una junta con varillas cada «hiladas» hiladas, desde la
//      primera, mientras quede al menos media hilada abajo de la dala; continuas de castillo a castillo,
//      sin traslapes (4.2.6.2.1 y 4.2.6.2.4), y ancladas en los castillos con dobleces a 90° colocados
//      verticalmente dentro del castillo, lo mas lejos posible de la cara en contacto con la mamposteria
//      sin afectar el recubrimiento del lado opuesto (4.2.6.2.2): el paño externo del doblez queda
//      junto al estribo de la cara de afuera (recubrimiento de 10 mm del estribo, 4.2.4.1.1). El doblez
//      estandar de 90° lleva un tramo recto de 12 db (4.2.5.1: tabla 14.3.1 de la NTC-Concreto). La
//      seccion critica para el desarrollo es la cara del castillo en contacto con la mamposteria
//      (4.2.6.2.5) y Ldh se calcula con 14.4 de la NTC-Concreto (4.2.6.1.2; 14.4.3.1: el mayor de
//      0.075 fy db/√f'c, 8 db y 150 mm, con los factores en 1). La hoja no revisa el anclaje: aqui
//      solo se compara con lo que da el castillo;
//    - malla electrosoldada (6.5.4): alambres a su separacion en las dos direcciones, como los pone
//      CadLink en Revit (CadLink.Revit.Nucleo/MallaDeMuro: centrada, con 5 cm libres en las orillas),
//      sobre todo el muro: pasa por encima de los castillos y las dalas, que la anclan (4.2.6.3.1), y
//      rodea los bordes verticales; si va en una cara, la parte que rodea el borde se extiende al menos
//      dos veces la separacion de los alambres (4.2.6.3.3). Fijadores a no mas de 450 mm (4.2.6.3.2),
//      en los cruces de alambres. Aplanado de mortero tipo I de 15 mm o mas (6.5.4.1.5);
//    - los estribos del castillo: el primero a 5 cm de la dala y a hc/2 (o la separacion de la hoja,
//      si es menor) en una longitud H0 = max(H/6, 400 mm) en cada extremo (6.2.3.2); en medio, a la
//      separacion de la hoja (6.2.2.3).
//
//  CONCRETO ARMADO (el libro MUROS DE CONCRETO ARMADO): los estribos encadenados de los elementos de
//  borde y sus grapas con la regla de ArregloDeBorde (CadLink.Diseno/Concreto/Muros/BordesDeMuros.cs),
//  que es la que revisa la hoja: k estribos cerrados de la primera a la ultima columna, cada uno
//  traslapado con el siguiente en un vano, y cada grapa en la columna libre que parte el mayor vano.
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>El anclaje de las varillas de las juntas en el castillo (NTC-Mamposteria 4.2.6.2), cm.</summary>
/// <param name="Gancho">El tramo recto del doblez a 90° (12 db, tabla 14.3.1 de la NTC-Concreto).</param>
/// <param name="EjeDelGancho">Del paño de afuera del castillo al eje del tramo vertical del doblez.</param>
/// <param name="Disponible">De la cara del castillo contra la mamposteria (la seccion critica, 4.2.6.2.5) al paño externo del doblez.</param>
/// <param name="Requerido">Ldh de 14.4.3.1 de la NTC-Concreto: el mayor de 0.075 fy db/√f'c, 8 db y 15 cm.</param>
public sealed record AnclajeEnCastillo(double Gancho, double EjeDelGancho, double Disponible, double Requerido)
{
    public bool Desarrolla => Disponible >= Requerido - 1e-9;
}

/// <summary>Las cuentas del dibujo del refuerzo (ver el encabezado del archivo).</summary>
public static class GeometriaDeRefuerzo
{
    /// <summary>Recubrimiento libre de las barras longitudinales de castillos y dalas (4.2.4.1.1), cm.</summary>
    public const double RecubrimientoCastillo = 2.0;

    /// <summary>Recubrimiento libre de los estribos de castillos y dalas (4.2.4.1.1), cm.</summary>
    public const double RecubrimientoEstribo = 1.0;

    /// <summary>Lo que entra cada hilada alterna en el castillo (dentado, 10.2.4.3.1: al menos 30 mm), cm.</summary>
    public const double Dentado = 3.0;

    /// <summary>El primer estribo del castillo, sobre la dala, cm.</summary>
    public const double PrimerEstribo = 5.0;

    /// <summary>Lo que se queda la malla antes de sus orillas (como MallaDeMuro.LibreM de Revit), cm.</summary>
    public const double LibreDeMalla = 5.0;

    /// <summary>La separacion maxima de los fijadores de la malla (4.2.6.3.2), cm.</summary>
    public const double SeparacionDeFijadores = 45.0;

    // ---------------------------------------------------------------- mamposteria

    /// <summary>
    /// La altura de cada junta con varillas: la hilada «hiladas», la 2·hiladas… mientras quede al menos media
    /// hilada abajo de la dala (cm, desde la cara de arriba de la dala de abajo).
    /// </summary>
    public static IReadOnlyList<double> JuntasConVarillas(MuroDeMamposteriaTipico m)
    {
        var res = new List<double>();
        var paso = Math.Max(1, m.Hiladas) * m.Hilada;

        if (!(paso > 0) || !(m.H > 0))
        {
            return res;
        }

        for (var k = 1; k * paso < m.H - (m.Hilada / 2) - 1e-9 && res.Count < 500; k++)
        {
            res.Add(k * paso);
        }

        return res;
    }

    /// <summary>El anclaje de las varillas de las juntas en el castillo.</summary>
    public static AnclajeEnCastillo Anclaje(MuroDeMamposteriaTipico m)
    {
        var db = m.DbVarilla;
        var eje = RecubrimientoEstribo + m.DbEstribo + (db / 2);
        var disponible = Math.Max(0, m.Hc - (eje - (db / 2)));
        var requerido = Math.Max(Math.Max(0.075 * m.FyVarillas * db / Math.Sqrt(Math.Max(1, m.Fc)), 8 * db), 15);
        return new AnclajeEnCastillo(12 * db, eje, disponible, requerido);
    }

    /// <summary>
    /// La altura de cada estribo del castillo en el alto libre H (cm): a la menor de s y hc/2 en H0 = max(H/6, 40 cm)
    /// en cada extremo (6.2.3.2), y a s (o menos, repartidos) en medio.
    /// </summary>
    public static IReadOnlyList<double> EstribosDeCastillo(MuroDeMamposteriaTipico m, out double h0, out double s0)
    {
        h0 = Math.Max(m.H / 6, 40);
        s0 = Math.Min(m.SEstribo, m.Hc / 2);
        var s = m.SEstribo;
        var res = new List<double>();

        if (!(m.H > 2 * PrimerEstribo) || !(s0 > 0) || !(s > 0))
        {
            return res;
        }

        h0 = Math.Min(h0, m.H / 2);
        var abajo = new List<double>();

        for (var z = PrimerEstribo; z <= h0 + 1e-9 && abajo.Count < 200; z += s0)
        {
            abajo.Add(z);
        }

        var arriba = abajo.Select(z => m.H - z).Where(z => z > abajo[^1] + 1e-6).ToList();
        res.AddRange(abajo);

        if (arriba.Count > 0)
        {
            var desde = abajo[^1];
            var hasta = arriba.Min();
            var tramos = Math.Max(1, (int)Math.Ceiling(((hasta - desde) / s) - 1e-9));

            for (var i = 1; i < tramos; i++)
            {
                res.Add(desde + ((hasta - desde) * i / tramos));
            }

            res.AddRange(arriba.OrderBy(z => z));
        }

        return res;
    }

    /// <summary>
    /// Las posiciones de los alambres de una malla a lo largo de <paramref name="total"/> cm: centrada, con
    /// <see cref="LibreDeMalla"/> libres en cada orilla (como CadLink.Revit.Nucleo/MallaDeMuro.Alambres).
    /// </summary>
    public static IReadOnlyList<double> Alambres(double total, double separacion)
    {
        var res = new List<double>();
        var util = total - (2 * LibreDeMalla);

        if (!(util > 0) || !(separacion > 0))
        {
            return res;
        }

        var n = (int)Math.Floor((util / separacion) + 1e-9);
        var inicio = LibreDeMalla + ((util - (n * separacion)) / 2);

        for (var i = 0; i <= n && i < 2000; i++)
        {
            res.Add(inicio + (i * separacion));
        }

        return res;
    }

    /// <summary>Cada cuantos alambres va un fijador para no pasar de 45 cm (4.2.6.3.2).</summary>
    public static int CadaCuantosAlambres(double separacion) =>
        separacion > 0 ? Math.Max(1, (int)Math.Floor((SeparacionDeFijadores / separacion) + 1e-9)) : 1;

    /// <summary>Lo que rodea la malla el borde del muro si va en una cara: dos veces la separacion de los alambres (4.2.6.3.3), cm.</summary>
    public static double Rodeo(MuroDeMamposteriaTipico m) => 2 * m.SeparacionMalla;

    /// <summary>
    /// El largo de una pieza en el aparejo (cm, con su junta): tabique de 28 cm, o bloque de 40 cm si la
    /// hilada pasa de 15 cm.
    /// </summary>
    public static double ModuloDePieza(MuroDeMamposteriaTipico m) => (m.Hilada >= 15 ? 40 : 28) + m.Junta;

    // ---------------------------------------------------------------- concreto armado

    /// <summary>
    /// Los estribos cerrados de un elemento de borde: de que columna a que columna va cada uno (desde 0), k
    /// estribos encadenados de la primera a la ultima de n columnas, cada uno traslapado con el siguiente en
    /// un vano y los vanos repartidos por igual (ArregloDeBorde.Tramos).
    /// </summary>
    public static IReadOnlyList<(int Desde, int Hasta)> EstribosEncadenados(int columnas, int estribos)
    {
        var n = Math.Max(2, columnas);
        var k = Math.Clamp(estribos, 1, n - 1);
        var vanos = n + k - 2;
        var basico = vanos / k;
        var resto = vanos % k;
        var res = new List<(int, int)>();
        var i = 0;

        for (var h = 0; h < k; h++)
        {
            var j = Math.Min(n - 1, i + basico + (h < resto ? 1 : 0));
            res.Add((i, j));
            i = j - 1;
        }

        return res;
    }

    /// <summary>
    /// Las columnas intermedias que llevan grapa a traves del espesor: cada una en la columna libre que parte
    /// el mayor vano entre columnas soportadas (ArregloDeBorde.De), con <paramref name="posiciones"/> la de cada columna, cm.
    /// </summary>
    public static IReadOnlyList<int> ColumnasConGrapa(IReadOnlyList<double> posiciones, IReadOnlyList<(int Desde, int Hasta)> estribos, int grapas)
    {
        var n = posiciones.Count;
        var soportadas = new SortedSet<int>(estribos.SelectMany(t => new[] { t.Desde, t.Hasta }));
        var res = new List<int>();

        for (var g = 0; g < Math.Clamp(grapas, 0, Math.Max(0, n - 2)); g++)
        {
            var libres = Enumerable.Range(1, Math.Max(0, n - 2)).Where(i => !soportadas.Contains(i)).ToList();

            if (libres.Count == 0)
            {
                break;
            }

            var mejor = libres.MaxBy(i =>
            {
                var antes = soportadas.Where(j => j < i).DefaultIfEmpty(0).Max();
                var despues = soportadas.Where(j => j > i).DefaultIfEmpty(n - 1).Min();
                return Math.Min(posiciones[i] - posiciones[antes], posiciones[despues] - posiciones[i]);
            });
            soportadas.Add(mejor);
            res.Add(mejor);
        }

        res.Sort();
        return res;
    }

    /// <summary>
    /// Las filas intermedias que llevan grapa a lo largo (las de ReglasDeColumnas.IntermediasSoportadas, desde 1),
    /// de <paramref name="filas"/> filas con <paramref name="grapas"/> grapas.
    /// </summary>
    public static IReadOnlyList<int> FilasConGrapa(int filas, int grapas) =>
        Diseno.Concreto.Columnas.ReglasDeColumnas.IntermediasSoportadas(Math.Max(0, filas - 2), Math.Clamp(grapas, 0, Math.Max(0, filas - 2)))
            .Select(i => i + 1).ToList();

    /// <summary>
    /// Las columnas de barras de un elemento de borde (las x distintas de sus varillas, del lado izquierdo,
    /// cm) y sus filas (las y de la columna de la orilla). Si la hoja no trae varillas, las de la regla de la
    /// hoja (las barras a rec + de + db/2 de las caras, repartidas).
    /// </summary>
    public static (IReadOnlyList<double> Columnas, IReadOnlyList<double> Filas) BarrasDelBorde(MuroDeConcretoArmado m)
    {
        var propias = m.Varillas.Where(v => v.DeBorde && v.X < m.Lw / 2).ToList();
        var columnas = Distintas(propias.Select(v => v.X));
        var orilla = columnas.Count > 0 ? propias.Where(v => Math.Abs(v.X - columnas[0]) < 0.5).Select(v => v.Y) : Enumerable.Empty<double>();
        var filas = Distintas(orilla);

        if (columnas.Count >= 2 && filas.Count >= 2)
        {
            return (columnas, filas);
        }

        var c = m.CentroBorde;
        var cols = Enumerable.Range(0, m.Nx).Select(i => c + ((m.Lb - (2 * c)) * i / Math.Max(1, m.Nx - 1))).ToList();
        var fil = Enumerable.Range(0, m.Ny).Select(i => c + ((m.Espesor - (2 * c)) * i / Math.Max(1, m.Ny - 1))).ToList();
        return (cols, fil);
    }

    /// <summary>Las coordenadas distintas (a medio centimetro), en orden.</summary>
    public static List<double> Distintas(IEnumerable<double> valores)
    {
        var res = new List<double>();

        foreach (var v in valores.OrderBy(x => x))
        {
            if (res.Count == 0 || v - res[^1] > 0.5)
            {
                res.Add(v);
            }
        }

        return res;
    }

    /// <summary>
    /// Las alturas de los estribos del elemento de borde o de las horizontales del alma en el entrepiso H: el
    /// primero a 5 cm de la base, luego cada <paramref name="separacion"/> (cm).
    /// </summary>
    public static IReadOnlyList<double> Cada(double separacion, double alto, double primero = PrimerEstribo)
    {
        var res = new List<double>();

        if (!(separacion > 0))
        {
            return res;
        }

        for (var z = primero; z < alto - 1 && res.Count < 1000; z += separacion)
        {
            res.Add(z);
        }

        return res;
    }
}
