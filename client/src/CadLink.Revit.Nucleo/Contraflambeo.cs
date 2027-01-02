using System.Globalization;

namespace CadLink.Revit.Nucleo;

// ============================================================================
//  CONTRAFLAMBEO ENTRE LARGUEROS
//
//  Se eligen largueros en Revit -montenes, polines, IR, PTR- y entre cada dos vecinos se ponen
//  redondos lisos que atraviesan sus almas, con rondana y tuerca en las dos caras de cada alma.
//  Aqui se decide todo lo que no necesita Revit:
//
//    1. COMO ES CADA LARGUERO. Se mide de su geometria, como los angulos: cada familia llama
//       distinto a sus parametros y un larguero modelado como forma generica no tiene ninguno.
//       El ALMA es la placa delgada con mas cara de la seccion; el PERALTE, lo que mide la
//       seccion en el plano del alma; el ALMA LIBRE, lo que queda entre las caras de dentro de
//       los patines, que es donde cabe una rondana. Si en esa direccion hay DOS placas delgadas
//       iguales es un PTR o un cajon: por dentro no se puede apretar una tuerca, y el redondo se
//       suelda a su cara.
//
//    2. QUIEN ES VECINO DE QUIEN. Los largueros paralelos que se enciman a lo largo forman un
//       grupo, y se ordenan de un extremo de la cubierta al otro; cada dos seguidos son un claro.
//       Una cubierta a dos aguas elegida completa lleva tambien el redondo de la cumbrera, el que
//       amarra los dos largueros de arriba: el contraflambeo se lleva hasta la cumbrera y se
//       equilibra con el del otro lado, que es lo que pide la buena practica.
//
//    3. DONDE VAN LAS LINEAS. A la mitad del claro si mide hasta 6 m, a los tercios hasta 9 m y a
//       los cuartos si es mas largo, o las que se pidan. El claro es el largo comun de los
//       largueros del grupo (la mediana, para que uno corto no lo cambie), asi cada linea queda
//       derecha de un larguero al otro, como se dibuja en planta.
//
//    4. COMO VA CADA REDONDO. Uno por claro, de larguero a larguero, roscado en sus dos puntas;
//       o corrido, uno solo por linea que atraviesa todos los largueros seguidos. En un larguero
//       de en medio, el redondo que llega y el que sale no pueden pasar por el mismo barreno:
//       el que llega entra por un barreno y el que sale por otro, uno arriba del otro, a tres
//       diametros. Asi cada redondo tiene sus tuercas y en planta siguen viendose en linea.
//
//  Todo en METROS, en coordenadas del modelo.
// ============================================================================

/// <summary>Un larguero medido de su geometria: su eje, su alma y su peralte.</summary>
/// <remarks>
/// Las alturas se miden desde el FONDO de la seccion -la cara de fuera del patin de abajo- a lo
/// largo de <see cref="Arriba"/>; las caras, a lo largo de <see cref="Normal"/> desde el plano
/// medio del alma, que es donde esta <see cref="Origen"/>.
/// </remarks>
/// <param name="Id">El id del elemento de Revit.</param>
/// <param name="Origen">En el arranque del larguero, en el plano medio del alma, a la altura del fondo.</param>
/// <param name="Eje">Unitario, a lo largo del larguero.</param>
/// <param name="Normal">Unitario, perpendicular al alma.</param>
/// <param name="Arriba">Unitario, en el plano del alma y perpendicular al eje, hacia arriba.</param>
/// <param name="Peralte">De la cara de fuera de un patin a la del otro.</param>
/// <param name="LibreAbajo">Desde el fondo: donde empieza el alma libre (la cara de dentro del patin de abajo).</param>
/// <param name="LibreArriba">Desde el fondo: donde termina (la cara de dentro del patin de arriba).</param>
/// <param name="Cerrado">PTR o cajon: el redondo no lo atraviesa, se suelda a su cara.</param>
/// <param name="CaraMenos">Del plano medio a la cara del lado de -Normal: en un perfil abierto, medio espesor del alma; en uno cerrado, su cara de fuera.</param>
/// <param name="CaraMas">Lo mismo del lado de +Normal.</param>
public sealed record LargueroMedido(
    long Id, V3 Origen, V3 Eje, double Largo, V3 Normal, V3 Arriba, double Peralte,
    double LibreAbajo, double LibreArriba, bool Cerrado, double CaraMenos, double CaraMas)
{
    /// <summary>El punto del plano medio del alma a <paramref name="s"/> del arranque y <paramref name="altura"/> del fondo.</summary>
    public V3 Punto(double s, double altura) => Origen + (Eje * s) + (Arriba * altura);

    /// <summary>El mismo larguero visto desde su otra punta: para que todos los de un grupo corran hacia el mismo lado.</summary>
    public LargueroMedido Volteado() => this with { Origen = Origen + (Eje * Largo), Eje = -Eje };
}

/// <summary>A que altura del alma pasa el redondo.</summary>
public enum AlturaEnElAlma
{
    /// <summary>A la mitad del peralte: lo usual.</summary>
    Mitad,

    /// <summary>A un cuarto del peralte desde arriba, cerca del patin de arriba.</summary>
    CercaDeArriba,

    /// <summary>A un cuarto del peralte desde abajo.</summary>
    CercaDeAbajo
}

/// <summary>Cuantas lineas de contraflambeo lleva cada claro.</summary>
public enum LineasDeContraflambeo
{
    /// <summary>Una hasta 6 m de claro, dos hasta 9 m, tres si es mas largo.</summary>
    Automatico,

    Una,

    Dos,

    Tres
}

/// <summary>Un redondo por claro, o uno corrido por linea.</summary>
public enum ArregloDeContraflambeo
{
    /// <summary>De larguero a larguero, roscado en sus dos puntas, con cuatro tuercas.</summary>
    PorClaro,

    /// <summary>Uno solo por linea, que atraviesa todos los largueros seguidos.</summary>
    Corrido
}

/// <summary>Las opciones del cuadro del contraflambeo, con los valores usuales por omision.</summary>
public sealed class OpcionesContraflambeo
{
    /// <summary>El redondo liso: 1/2" por omision.</summary>
    public double DiametroM { get; set; } = Tornilleria.DiametroPorOmisionM;

    public LineasDeContraflambeo Lineas { get; set; } = LineasDeContraflambeo.Automatico;

    public AlturaEnElAlma Altura { get; set; } = AlturaEnElAlma.Mitad;

    public ArregloDeContraflambeo Arreglo { get; set; } = ArregloDeContraflambeo.PorClaro;
}

/// <summary>
/// Un redondo de contraflambeo con sus rondanas y tuercas: las piezas se miden a lo largo de
/// <see cref="Direccion"/> desde <see cref="Desde"/>, que es donde cruza el alma del primer larguero.
/// </summary>
/// <param name="Largueros">Los ids de los largueros que amarra, en orden.</param>
public sealed record RedondoDeContraflambeo(
    V3 Desde, V3 Direccion, double LargoM, IReadOnlyList<PiezaDePerno> Piezas,
    IReadOnlyList<long> Largueros, string Rotulo);

/// <summary>Las cuentas del contraflambeo entre largueros.</summary>
public static class Contraflambeo
{
    /// <summary>
    /// Mas lejos que esto dos largueros ya no son vecinos: entre ellos hay un hueco, un tragaluz o
    /// otra cubierta, y un redondo de punta a punta no es lo que se quiere.
    /// </summary>
    public const double SeparacionMaximaM = 3.0;

    /// <summary>Lo minimo que una linea de contraflambeo queda de la punta de un larguero.</summary>
    public const double MargenM = 0.05;

    /// <summary>Lo mas grueso que puede ser un alma, o la pared de un PTR.</summary>
    private const double EspesorMaximoM = 0.03;

    /// <summary>Lo que se acepta entre dos caras para decir que estan en el mismo plano.</summary>
    private const double Tolerancia = 0.0008;

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>La llave de lo que se pone, sin sus largueros: «CadLink|Contraflambeo|».</summary>
    public static string Prefijo => $"{LlaveDetalle.Aplicacion}|{ClaseDetalle.Contraflambeo}|";

    /// <summary>
    /// La llave de un redondo: lleva los ids de TODOS los largueros que amarra,
    /// «CadLink|Contraflambeo|101,102». Cada redondo le agrega su numero, «|0», «|1».
    /// </summary>
    /// <remarks>
    /// Las demas piezas de CadLink van sobre UNA pieza del modelo y su llave lleva ese id. Un
    /// redondo va entre dos o mas largueros, y para saber que quitar al volver a ponerlo hace
    /// falta saber cuales: ver <see cref="SeQuita"/>.
    /// </remarks>
    public static string Llave(IEnumerable<long> largueros) =>
        Prefijo + string.Join(",", largueros.Select(id => id.ToString(Inv)));

    /// <summary>Los largueros de una llave de contraflambeo; vacio si la llave es de otra cosa.</summary>
    public static List<long> IdsDeLlave(string? llave)
    {
        var res = new List<long>();

        if (string.IsNullOrEmpty(llave) || !llave.StartsWith(Prefijo, StringComparison.Ordinal))
        {
            return res;
        }

        var resto = llave.Substring(Prefijo.Length);
        var corte = resto.IndexOf('|');

        if (corte >= 0)
        {
            resto = resto.Substring(0, corte);
        }

        foreach (var p in resto.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            if (long.TryParse(p, NumberStyles.Integer, Inv, out var id))
            {
                res.Add(id);
            }
        }

        return res;
    }

    /// <summary>
    /// ¿Se quita este redondo al volver a poner contraflambeo en los largueros elegidos? Si amarra
    /// por lo menos DOS de ellos: estaba en un claro que se vuelve a hacer.
    /// </summary>
    /// <remarks>
    /// Con uno solo no basta: al poner el contraflambeo de los largueros 3 y 4, el redondo del claro
    /// de 2 a 3 tambien toca el 3 y se tiene que quedar. Un redondo corrido que pasa por 3 y 4 si se
    /// quita entero, porque el nuevo iria encimado en ese claro; el informe lo dice.
    /// </remarks>
    public static bool SeQuita(string? llave, ICollection<long> elegidos) =>
        IdsDeLlave(llave).Distinct().Count(elegidos.Contains) >= 2;

    /// <summary>Cuantas lineas lleva un claro de ese largo.</summary>
    public static int Lineas(double claroM, LineasDeContraflambeo lineas) => lineas switch
    {
        LineasDeContraflambeo.Una => 1,
        LineasDeContraflambeo.Dos => 2,
        LineasDeContraflambeo.Tres => 3,
        _ => claroM <= 6.0 + 1e-6 ? 1 : claroM <= 9.0 + 1e-6 ? 2 : 3
    };

    /// <summary>
    /// De centro a centro de los dos barrenos de un larguero de en medio: tres diametros, y que las
    /// dos rondanas no se toquen; redondeado a los 5 mm de arriba.
    /// </summary>
    public static double SeparacionDeBarrenos(MedidasTornillo m)
    {
        var minimo = Math.Max(3 * m.DiametroM, m.RondanaM + 0.006);
        return Math.Ceiling((minimo / 0.005) - 1e-9) * 0.005;
    }

    // ======================================================================
    //  EL LARGUERO, MEDIDO DE SU GEOMETRIA
    // ======================================================================

    /// <summary>El larguero que forma ese solido, o null si no tiene un alma que atravesar.</summary>
    /// <param name="caras">Sus caras PLANAS, en metros.</param>
    /// <param name="puntos">Sus vertices, en metros.</param>
    /// <param name="ejeAproximado">La direccion de su linea de Revit, si la tiene; si no, cero y se saca de las caras.</param>
    public static LargueroMedido? Medir(long id, IReadOnlyList<CaraDeSolido> caras, IReadOnlyList<V3> puntos, V3 ejeAproximado)
    {
        var planas = caras
            .Where(c => c.Area > 1e-9 && c.Normal.Largo > 0.5)
            .Select(c => c with { Normal = c.Normal.Unitario() })
            .ToList();

        if (planas.Count < 4 || puntos.Count < 8)
        {
            return null;
        }

        // ---- El eje: el de la linea de Revit o, si no hay, el que dejan las dos direcciones con mas cara ----
        V3 a;

        if (ejeAproximado.Largo > 1e-9)
        {
            a = ejeAproximado.Unitario();
        }
        else
        {
            var todas = Direcciones(planas);
            var maximo = 0.0;
            a = default;

            for (var i = 0; i < todas.Count; i++)
            {
                for (var j = i + 1; j < todas.Count; j++)
                {
                    var suma = todas[i].Area + todas[j].Area;

                    if (Math.Abs(todas[i].D.Punto(todas[j].D)) < 0.02 && suma > maximo)
                    {
                        maximo = suma;
                        a = todas[i].D.Cruz(todas[j].D).Unitario();
                    }
                }
            }

            if (a.Largo < 0.5)
            {
                return null;
            }
        }

        // ---- Las dos direcciones de la seccion: la de mas cara y su perpendicular ----
        var deSeccion = Direcciones(planas.Where(c => Math.Abs(c.Normal.Punto(a)) < 0.02));

        if (deSeccion.Count == 0)
        {
            return null;
        }

        var u0 = deSeccion.OrderByDescending(d => d.Area).First().D;
        var u = (u0 - (a * a.Punto(u0))).Unitario();
        var v = a.Cruz(u).Unitario();

        (double Min, double Max) Rango(V3 eje) => (puntos.Min(p => p.Punto(eje)), puntos.Max(p => p.Punto(eje)));

        var ra = Rango(a);
        var ru = Rango(u);
        var rv = Rango(v);

        if (ra.Max - ra.Min < 0.3 || ru.Max - ru.Min < 0.01 || rv.Max - rv.Min < 0.01)
        {
            return null;
        }

        // ---- El alma: la placa delgada con mas cara, en la direccion que la tenga ----
        // En una C, una Z o una I el alma mide el peralte y los patines solo su ancho, asi que su
        // placa es la de mas cara. Se busca en las dos direcciones y gana la mayor.
        var placasU = Placas(planas, u, ru.Max - ru.Min);
        var placasV = Placas(planas, v, rv.Max - rv.Min);
        var areaU = placasU.Count > 0 ? placasU[0].Area : 0;
        var areaV = placasV.Count > 0 ? placasV[0].Area : 0;

        if (areaU <= 0 && areaV <= 0)
        {
            return null;
        }

        var (n, m, placas, rn, rm) = areaU >= areaV ? (u, v, placasU, ru, rv) : (v, u, placasV, rv, ru);

        // Arriba es hacia +Z. En un larguero de muro el alma va acostada y su «arriba» es
        // horizontal: ahi se toma un lado fijo para que dos corridas den lo mismo.
        if (m.Z < -0.05 || (Math.Abs(m.Z) <= 0.05 && (m.X < -1e-9 || (Math.Abs(m.X) <= 1e-9 && m.Y < 0))))
        {
            m = -m;
            rm = (-rm.Max, -rm.Min);
        }

        var alma = placas[0];
        var t = alma.Hasta - alma.Desde;

        // Dos placas delgadas casi iguales, separadas: las dos paredes de un PTR o de un cajon. Las
        // pestañas de una C tambien son delgadas, pero miden un cuarto de lo que mide el alma.
        var cerrado = placas.Count >= 2
                      && placas[1].Area >= 0.5 * alma.Area
                      && Math.Abs(placas[1].Desde - alma.Desde) > 2 * t;

        var medio = cerrado ? (rn.Min + rn.Max) / 2 : (alma.Desde + alma.Hasta) / 2;
        var caraMenos = cerrado ? rn.Min - medio : alma.Desde - medio;
        var caraMas = cerrado ? rn.Max - medio : alma.Hasta - medio;
        var peralte = rm.Max - rm.Min;

        if (peralte < 0.03)
        {
            return null;
        }

        // ---- El alma libre: entre las caras de dentro de los patines ----
        // La cara de arriba del patin de abajo mira hacia +Arriba y esta en la mitad de abajo; la de
        // abajo del patin de arriba, al reves. De las que haya, la de mas cara: el patin, no la punta
        // de la pestaña.
        double? Interior(double signo)
        {
            var mitad = (rm.Min + rm.Max) / 2;

            return Agrupar(planas.Where(c => c.Normal.Punto(m) * signo > 0.999), m)
                .Where(g => signo > 0
                    ? g.Pos < mitad && g.Pos > rm.Min + 1e-4
                    : g.Pos > mitad && g.Pos < rm.Max - 1e-4)
                .OrderByDescending(g => g.Area)
                .Select(g => (double?)g.Pos)
                .FirstOrDefault();
        }

        var libreAbajo = Interior(1) is double ia ? ia - rm.Min : t;
        var libreArriba = Interior(-1) is double ib ? ib - rm.Min : peralte - t;

        if (libreArriba - libreAbajo < 0.01)
        {
            libreAbajo = t;
            libreArriba = peralte - t;
        }

        var origen = (a * ra.Min) + (n * medio) + (m * rm.Min);

        return new LargueroMedido(id, origen, a, ra.Max - ra.Min, n, m, peralte,
            libreAbajo, libreArriba, cerrado, caraMenos, caraMas);
    }

    /// <summary>Las direcciones de las caras, sin signo, con el area que suman.</summary>
    private static List<(V3 D, double Area)> Direcciones(IEnumerable<CaraDeSolido> caras)
    {
        var res = new List<(V3 D, double Area)>();

        foreach (var c in caras)
        {
            var k = res.FindIndex(x => Math.Abs(x.D.Punto(c.Normal)) > 0.9995);

            if (k < 0)
            {
                res.Add((c.Normal, c.Area));
            }
            else
            {
                res[k] = (res[k].D, res[k].Area + c.Area);
            }
        }

        return res;
    }

    /// <summary>Las caras agrupadas por donde estan a lo largo de <paramref name="eje"/>, con su area.</summary>
    private static List<(double Pos, double Area)> Agrupar(IEnumerable<CaraDeSolido> caras, V3 eje)
    {
        var grupos = new List<(double Pos, double Area)>();

        foreach (var c in caras)
        {
            var pos = c.Punto.Punto(eje);
            var k = grupos.FindIndex(g => Math.Abs(g.Pos - pos) < Tolerancia);

            if (k < 0)
            {
                grupos.Add((pos, c.Area));
            }
            else
            {
                grupos[k] = (grupos[k].Pos, grupos[k].Area + c.Area);
            }
        }

        return grupos;
    }

    /// <summary>
    /// Las placas delgadas de la seccion en esa direccion, de la de mas cara a la de menos: una cara
    /// que mira hacia -dir y la primera que mira hacia +dir despues de ella, a no mas de 3 cm.
    /// </summary>
    /// <remarks>
    /// Las normales miran hacia fuera del material, asi que entre una cara que mira hacia atras y la
    /// siguiente que mira hacia delante hay acero: el alma, una pared o una pestaña.
    /// </remarks>
    private static List<(double Desde, double Hasta, double Area)> Placas(List<CaraDeSolido> planas, V3 dir, double ancho)
    {
        var menos = Agrupar(planas.Where(c => c.Normal.Punto(dir) < -0.999), dir);
        var mas = Agrupar(planas.Where(c => c.Normal.Punto(dir) > 0.999), dir).OrderBy(g => g.Pos).ToList();
        var limite = Math.Min(EspesorMaximoM, 0.35 * ancho);
        var res = new List<(double Desde, double Hasta, double Area)>();

        foreach (var (p1, a1) in menos)
        {
            foreach (var (p2, a2) in mas)
            {
                if (p2 <= p1 + 1e-5)
                {
                    continue;
                }

                if (p2 - p1 >= 0.0004 && p2 - p1 <= limite)
                {
                    res.Add((p1, p2, a1 + a2));
                }

                break;
            }
        }

        return res.OrderByDescending(p => p.Area).ToList();
    }

    // ======================================================================
    //  LOS REDONDOS
    // ======================================================================

    /// <summary>Los redondos de contraflambeo entre los largueros medidos.</summary>
    /// <param name="avisos">Lo que hay que decir: largueros sin vecino, que no llegan a una linea, almas que no se miran.</param>
    public static List<RedondoDeContraflambeo> Armar(
        IReadOnlyList<LargueroMedido> largueros, OpcionesContraflambeo o, List<string> avisos)
    {
        var res = new List<RedondoDeContraflambeo>();
        var dichos = new List<string>();
        var med = Tornilleria.Medidas(o.DiametroM);

        foreach (var grupo in Grupos(largueros))
        {
            if (grupo.Count < 2)
            {
                dichos.Add($"«larguero {grupo[0].Id}»: no tiene junto otro larguero paralelo de los elegidos; el contraflambeo va entre dos");
                continue;
            }

            Huecos(grupo, dichos);

            var eje = grupo[0].Eje;
            var s0 = Mediana(grupo.Select(l => l.Origen.Punto(eje)));
            var s1 = Mediana(grupo.Select(l => l.Origen.Punto(eje) + l.Largo));
            var claro = s1 - s0;
            var n = Lineas(claro, o.Lineas);

            for (var i = 1; i <= n; i++)
            {
                var aLo = claro * i / (n + 1);
                res.AddRange(EnLaLinea(grupo, s0 + aLo, aLo, med, o, dichos));
            }
        }

        avisos.AddRange(dichos.Distinct());

        return res;
    }

    /// <summary>
    /// Los grupos de largueros vecinos: paralelos, que se enciman a lo largo por lo menos la mitad
    /// del mas corto, todos con el eje hacia el mismo lado y ordenados de un extremo de la cubierta
    /// al otro.
    /// </summary>
    private static List<List<LargueroMedido>> Grupos(IReadOnlyList<LargueroMedido> largueros)
    {
        var porDireccion = new List<List<LargueroMedido>>();

        foreach (var l in largueros)
        {
            var g = porDireccion.FirstOrDefault(x => Math.Abs(x[0].Eje.Punto(l.Eje)) > 0.995);

            if (g is null)
            {
                porDireccion.Add(new List<LargueroMedido> { l });
            }
            else
            {
                g.Add(g[0].Eje.Punto(l.Eje) < 0 ? l.Volteado() : l);
            }
        }

        var res = new List<List<LargueroMedido>>();

        foreach (var g in porDireccion)
        {
            var eje = g[0].Eje;
            var padre = Enumerable.Range(0, g.Count).ToArray();

            int Raiz(int i) => padre[i] == i ? i : (padre[i] = Raiz(padre[i]));

            for (var i = 0; i < g.Count; i++)
            {
                for (var j = i + 1; j < g.Count; j++)
                {
                    var a0 = g[i].Origen.Punto(eje);
                    var b0 = g[j].Origen.Punto(eje);
                    var encima = Math.Min(a0 + g[i].Largo, b0 + g[j].Largo) - Math.Max(a0, b0);

                    if (encima >= 0.5 * Math.Min(g[i].Largo, g[j].Largo))
                    {
                        padre[Raiz(i)] = Raiz(j);
                    }
                }
            }

            foreach (var grupo in g.Select((l, i) => (l, Raiz: Raiz(i))).GroupBy(x => x.Raiz))
            {
                res.Add(Ordenados(grupo.Select(x => x.l).ToList(), eje));
            }
        }

        return res;
    }

    /// <summary>
    /// Ordenados de un extremo al otro: a lo largo de la recta entre los dos mas lejanos. En una
    /// cubierta a dos aguas son los de los aleros, y el orden pasa por la cumbrera; en un muro, el
    /// de abajo y el de arriba.
    /// </summary>
    private static List<LargueroMedido> Ordenados(List<LargueroMedido> grupo, V3 eje)
    {
        if (grupo.Count < 2)
        {
            return grupo;
        }

        var centros = grupo.Select(l => Centro(l, eje)).ToList();
        var (i0, j0, lejos) = (0, 1, -1.0);

        for (var i = 0; i < centros.Count; i++)
        {
            for (var j = i + 1; j < centros.Count; j++)
            {
                var d = (centros[j] - centros[i]).Largo;

                if (d > lejos)
                {
                    (i0, j0, lejos) = (i, j, d);
                }
            }
        }

        var hacia = (centros[j0] - centros[i0]).Unitario();

        return grupo
            .Select((l, k) => (l, x: centros[k].Punto(hacia)))
            .OrderBy(p => p.x)
            .Select(p => p.l)
            .ToList();
    }

    /// <summary>El centro de la seccion, sin lo que tiene a lo largo del eje: donde esta en el corte de la cubierta.</summary>
    private static V3 Centro(LargueroMedido l, V3 eje)
    {
        var c = l.Punto(l.Largo / 2, l.Peralte / 2);
        return c - (eje * c.Punto(eje));
    }

    /// <summary>
    /// Avisa si entre dos largueros seguidos hay casi el doble que entre los demas: lo mas seguro es
    /// que falte elegir el de en medio, y el redondo lo atravesaria sin tuercas.
    /// </summary>
    private static void Huecos(List<LargueroMedido> grupo, List<string> avisos)
    {
        if (grupo.Count < 3)
        {
            return;
        }

        var eje = grupo[0].Eje;
        var huecos = Enumerable.Range(0, grupo.Count - 1)
            .Select(k => (Centro(grupo[k + 1], eje) - Centro(grupo[k], eje)).Largo)
            .ToList();
        var tipico = Mediana(huecos);

        for (var k = 0; k < huecos.Count; k++)
        {
            if (huecos[k] > 1.75 * tipico && huecos[k] <= SeparacionMaximaM)
            {
                avisos.Add($"«largueros {grupo[k].Id} y {grupo[k + 1].Id}»: estan a {M(huecos[k])} m y los demas a {M(tipico)} m; ¿falta elegir el de en medio?");
            }
        }
    }

    /// <summary>Los redondos de una linea de contraflambeo, a <paramref name="estacion"/> a lo largo del eje del grupo.</summary>
    /// <param name="aLo">De donde arranca el claro a la linea: para decirlo en los avisos.</param>
    private static List<RedondoDeContraflambeo> EnLaLinea(
        List<LargueroMedido> g, double estacion, double aLo, MedidasTornillo med, OpcionesContraflambeo o,
        List<string> avisos)
    {
        var eje = g[0].Eje;
        var n = g.Count;
        var radio = (med.RondanaM / 2) + 0.001;
        var llega = new bool[n];
        var s = new double[n];
        var y = new double[n];

        // ---- Lo de cada larguero en esta linea: si llega a ella y a que altura pasa el redondo ----
        for (var k = 0; k < n; k++)
        {
            s[k] = estacion - g[k].Origen.Punto(eje);
            llega[k] = s[k] >= MargenM && s[k] <= g[k].Largo - MargenM;

            if (!llega[k])
            {
                avisos.Add($"«larguero {g[k].Id}»: no llega a la linea de contraflambeo a {M(aLo)} m; ahi no se le puso");
            }

            var (altura, cabe) = Altura(g[k], o.Altura, radio);
            y[k] = altura;

            if (!cabe)
            {
                avisos.Add($"«larguero {g[k].Id}»: su alma libre mide {Tornilleria.Mm(g[k].LibreArriba - g[k].LibreAbajo)} mm y no cabe la rondana de un redondo de {med.Nombre}; se puso a la mitad");
            }
        }

        // ---- Los claros que si llevan: los dos llegan, estan cerca y sus almas se miran ----
        var va = new bool[n - 1];
        var dir = new V3[n - 1];

        for (var k = 0; k < n - 1; k++)
        {
            if (!llega[k] || !llega[k + 1])
            {
                continue;
            }

            var entre = g[k + 1].Punto(s[k + 1], y[k + 1]) - g[k].Punto(s[k], y[k]);

            if (entre.Largo > SeparacionMaximaM)
            {
                avisos.Add($"«largueros {g[k].Id} y {g[k + 1].Id}»: estan a {M(entre.Largo)} m, mas de {M(SeparacionMaximaM)} m; entre ellos no se puso contraflambeo");
                continue;
            }

            var d = entre.Unitario();

            if (Math.Abs(g[k].Normal.Punto(d)) < 0.7 || Math.Abs(g[k + 1].Normal.Punto(d)) < 0.7)
            {
                avisos.Add($"«largueros {g[k].Id} y {g[k + 1].Id}»: el alma de uno no mira hacia el otro (esta acostada o girada); el redondo tiene que atravesar el alma");
                continue;
            }

            va[k] = true;
            dir[k] = d;
        }

        // ---- Los tramos de redondo: de que larguero a que larguero va cada uno ----
        var tramos = new List<(int I, int J)>();

        if (o.Arreglo == ArregloDeContraflambeo.Corrido)
        {
            // Corrido mientras siga derecho (2°) y el de en medio se pueda atravesar: en la cumbrera
            // cambia de pendiente y en un PTR se suelda, asi que ahi empieza otro.
            var cos2 = Math.Cos(2 * Math.PI / 180);
            var k = 0;

            while (k < n - 1)
            {
                if (!va[k])
                {
                    k++;
                    continue;
                }

                var j = k + 1;

                while (j < n - 1 && va[j] && !g[j].Cerrado && dir[j].Punto(dir[j - 1]) > cos2)
                {
                    j++;
                }

                tramos.Add((k, j));
                k = j;
            }
        }
        else
        {
            for (var k = 0; k < n - 1; k++)
            {
                if (va[k])
                {
                    tramos.Add((k, k + 1));
                }
            }
        }

        // ---- Dos barrenos en el larguero donde un redondo termina y otro empieza ----
        var termina = new bool[n];
        var empieza = new bool[n];

        foreach (var (i, j) in tramos)
        {
            empieza[i] = true;
            termina[j] = true;
        }

        var delta = new double[n];
        var separacion = SeparacionDeBarrenos(med);

        for (var k = 0; k < n; k++)
        {
            if (!empieza[k] || !termina[k] || g[k].Cerrado)
            {
                continue;
            }

            var bajo = g[k].LibreAbajo + radio + (separacion / 2);
            var alto = g[k].LibreArriba - radio - (separacion / 2);

            if (bajo > alto)
            {
                avisos.Add($"«larguero {g[k].Id}»: en su alma no caben dos barrenos de {med.Nombre} uno arriba del otro; los redondos de los dos lados quedaron en el mismo barreno");
                continue;
            }

            delta[k] = separacion;
            y[k] = Math.Clamp(y[k], bajo, alto);
        }

        // ---- Cada redondo: sale del barreno de arriba del primero y llega al de abajo del ultimo ----
        var res = new List<RedondoDeContraflambeo>();

        foreach (var (i, j) in tramos)
        {
            var desde = g[i].Punto(s[i], y[i] + (delta[i] / 2));
            var hasta = g[j].Punto(s[j], y[j] - (delta[j] / 2));

            if (Redondo(g, i, j, desde, hasta, med, radio, avisos) is { } r)
            {
                res.Add(r);
            }
        }

        return res;
    }

    /// <summary>
    /// La altura del redondo en el alma, desde el fondo, recorrida lo necesario para que su rondana
    /// quepa entre los patines. False si ni asi cabe.
    /// </summary>
    private static (double Altura, bool Cabe) Altura(LargueroMedido l, AlturaEnElAlma altura, double radio)
    {
        var y = altura switch
        {
            AlturaEnElAlma.CercaDeArriba => 0.75 * l.Peralte,
            AlturaEnElAlma.CercaDeAbajo => 0.25 * l.Peralte,
            _ => 0.5 * l.Peralte
        };

        var bajo = l.LibreAbajo + radio;
        var alto = l.LibreArriba - radio;

        return bajo <= alto ? (Math.Clamp(y, bajo, alto), true) : ((l.LibreAbajo + l.LibreArriba) / 2, false);
    }

    /// <summary>
    /// El redondo de <paramref name="desde"/> a <paramref name="hasta"/>, que cruza los largueros de
    /// <paramref name="i"/> a <paramref name="j"/>: en cada alma una rondana y una tuerca por cada
    /// cara, y en las puntas lo que sobresale la rosca. En un PTR, soldado a su cara.
    /// </summary>
    private static RedondoDeContraflambeo? Redondo(
        List<LargueroMedido> g, int i, int j, V3 desde, V3 hasta, MedidasTornillo med, double radio,
        List<string> avisos)
    {
        var d = (hasta - desde).Unitario();
        var tr = med.RondanaEspesorM;
        var tu = med.TuercaM;
        var piezas = new List<PiezaDePerno>();
        var inicio = 0.0;
        var fin = (hasta - desde).Largo;
        var tuercas = 0;
        var soldados = 0;
        var libreDesde = double.NegativeInfinity;

        for (var k = i; k <= j; k++)
        {
            var l = g[k];
            var c = l.Normal.Punto(d);

            if (Math.Abs(c) < 0.5)
            {
                avisos.Add($"«larguero {l.Id}»: el redondo lo cruza casi de lado; no se puso");
                return null;
            }

            // Donde cruza el plano medio de su alma, y a que altura.
            var lam = l.Normal.Punto(l.Origen - desde) / c;
            var h = (desde + (d * lam) - l.Origen).Punto(l.Arriba);

            if (h - radio < l.LibreAbajo - 0.002 || h + radio > l.LibreArriba + 0.002)
            {
                avisos.Add($"«larguero {l.Id}»: el redondo lo cruza a {Tornilleria.Mm(h)} mm del fondo y su rondana no cabe entre los patines");
            }

            var e1 = lam + (l.CaraMenos / c);
            var e2 = lam + (l.CaraMas / c);
            var cerca = Math.Min(e1, e2);
            var lejos = Math.Max(e1, e2);

            if (l.Cerrado)
            {
                // Soldado a la cara que mira al resto del redondo.
                if (k == i)
                {
                    inicio = lejos;
                }
                else if (k == j)
                {
                    fin = cerca;
                }

                soldados++;
                libreDesde = lejos;
                continue;
            }

            if (k > i && cerca - tr - tu < libreDesde)
            {
                avisos.Add($"«largueros {g[k - 1].Id} y {l.Id}»: estan tan juntos que no caben las tuercas de dentro");
            }

            piezas.Add(new PiezaDePerno(ParteDePerno.Rondana, cerca, tr, -1, med.RondanaM));
            piezas.Add(new PiezaDePerno(ParteDePerno.Tuerca, cerca - tr, tu, -1, med.EntreCarasM));
            piezas.Add(new PiezaDePerno(ParteDePerno.Rondana, lejos, tr, 1, med.RondanaM));
            piezas.Add(new PiezaDePerno(ParteDePerno.Tuerca, lejos + tr, tu, 1, med.EntreCarasM));
            tuercas += 2;
            libreDesde = lejos + tr + tu;

            if (k == i)
            {
                inicio = cerca - tr - tu - med.SobranteM;
            }

            if (k == j)
            {
                fin = lejos + tr + tu + med.SobranteM;
            }
        }

        if (fin - inicio < 0.01)
        {
            return null;
        }

        piezas.Insert(0, new PiezaDePerno(ParteDePerno.Vastago, inicio, fin - inicio, 1, med.DiametroM));

        var rotulo = $"contraflambeo: redondo liso Ø {med.Nombre} × {M(fin - inicio)} m";

        if (j - i > 1)
        {
            rotulo += $", corrido por {j - i + 1} largueros";
        }

        if (tuercas > 0)
        {
            rotulo += $", {tuercas} tuercas y {tuercas} rondanas";
        }

        if (soldados > 0)
        {
            rotulo += soldados == 2 ? ", soldado a los dos largueros" : ", soldado a un larguero";
        }

        return new RedondoDeContraflambeo(desde, d, fin - inicio, piezas,
            Enumerable.Range(i, j - i + 1).Select(k => g[k].Id).ToList(), rotulo);
    }

    private static double Mediana(IEnumerable<double> valores)
    {
        var v = valores.OrderBy(x => x).ToList();

        if (v.Count == 0)
        {
            return 0;
        }

        return v.Count % 2 == 1 ? v[v.Count / 2] : (v[(v.Count / 2) - 1] + v[v.Count / 2]) / 2;
    }

    /// <summary>Metros con dos decimales: «1.35».</summary>
    private static string M(double metros) => metros.ToString("0.00", Inv);
}
