using System.Globalization;

namespace CadLink.Revit.Nucleo;

// ============================================================================
//  TORNILLOS EN LOS ANGULOS
//
//  Se eligen angulos en Revit y se les ponen tornillos en sus dos alas. Aqui se decide todo lo que
//  no necesita Revit:
//
//    1. QUE ES UN ANGULO. Se mide de su geometria, no de los parametros de la familia: cada familia
//       los llama distinto (d, b, t; Ala, Espesor...) y en cada idioma otro, y un angulo modelado
//       como forma generica no tiene parametros. Un angulo es un solido cuyas caras planas van en
//       dos direcciones perpendiculares, con la cara de fuera de cada ala ocupando todo un lado de
//       su caja y el lado de enfrente casi vacio (solo la punta de la otra ala). Una placa, una
//       canal o una te no cumplen eso y se dejan en paz.
//
//    2. DONDE VA CADA TORNILLO. En el gramil usual del ala, a lo largo del angulo con la distancia
//       minima al borde en cada punta y a la separacion pedida (por omision 3"), centrados.
//
//    3. QUE TOCA EL ALA. La capa de Revit prueba una linea por el eje de cada tornillo y dice que
//       atraviesa y a que distancia; aqui se decide: lo que toca la cara de fuera del ala (o, si no
//       hay nada, la de dentro), y lo que sigue pegado a eso, es lo que el tornillo aprieta. Si en
//       esa cadena aparece concreto o mamposteria, lo que va es un ANCLA: rondana y tuerca del lado
//       del angulo y la barra metida en el concreto lo que pide su diametro.
//
//    4. COMO QUEDA. El tornillo completo a lo largo de su eje: cabeza, vastago, rondana y tuerca,
//       con el largo comercial que sale del agarre.
//
//  Todo en METROS. Los ejes y las caras llegan ya en metros, en coordenadas del modelo.
// ============================================================================

/// <summary>Una cara plana de un solido: su normal unitaria hacia fuera, un punto de su plano y su area.</summary>
public readonly record struct CaraDeSolido(V3 Normal, V3 Punto, double Area);

/// <summary>Un ala del angulo medido.</summary>
/// <param name="Hacia">Unitario: del talon hacia la punta del ala.</param>
/// <param name="Fuera">Unitario: la normal de la cara de FUERA del ala (la de atras), alejandose del angulo.</param>
/// <param name="Ancho">Del talon a la punta, por fuera.</param>
public sealed record AlaDeAngulo(V3 Hacia, V3 Fuera, double Ancho, double Espesor);

/// <summary>Un angulo medido de su geometria.</summary>
/// <param name="Talon">La esquina de fuera del angulo, en su arranque.</param>
/// <param name="Eje">Unitario, a lo largo del angulo.</param>
public sealed record AnguloMedido(V3 Talon, V3 Eje, double Largo, AlaDeAngulo AlaA, AlaDeAngulo AlaB)
{
    /// <summary>Como se escribe: «L 76×76×6.4 mm».</summary>
    public string Rotulo
    {
        get
        {
            string Mm(double m) => (m * 1000).ToString(Math.Abs((m * 1000) - Math.Round(m * 1000)) < 0.05 ? "0" : "0.#", CultureInfo.InvariantCulture);
            var t = Math.Abs(AlaA.Espesor - AlaB.Espesor) < 0.0002 ? Mm(AlaA.Espesor) : $"{Mm(AlaA.Espesor)}/{Mm(AlaB.Espesor)}";
            var (mayor, menor) = AlaA.Ancho >= AlaB.Ancho ? (AlaA.Ancho, AlaB.Ancho) : (AlaB.Ancho, AlaA.Ancho);
            return $"L {Mm(mayor)}×{Mm(menor)}×{t} mm";
        }
    }
}

/// <summary>Medir angulos de su geometria.</summary>
public static class Angulos
{
    /// <summary>Lo que se acepta entre una cara y el lado de la caja donde deberia estar.</summary>
    private const double Tolerancia = 0.0008;

    /// <summary>
    /// El angulo que forma ese solido, o null si no es un angulo.
    /// </summary>
    /// <param name="caras">Sus caras PLANAS (las curvas -el filete de la raiz, las puntas redondeadas- no hacen falta).</param>
    /// <param name="puntos">Sus vertices, en metros.</param>
    /// <param name="volumenM3">Su volumen; cero si no se sabe (entonces no se comprueba).</param>
    public static AnguloMedido? Medir(IReadOnlyList<CaraDeSolido> caras, IReadOnlyList<V3> puntos, double volumenM3)
    {
        var planas = caras
            .Where(c => c.Area > 1e-9 && c.Normal.Largo > 0.5)
            .Select(c => c with { Normal = c.Normal.Unitario() })
            .ToList();

        if (planas.Count < 6 || puntos.Count < 6)
        {
            return null;
        }

        // ---- Las direcciones de las caras, sin signo, con el area que suman ----
        var direcciones = new List<(V3 D, double Area)>();

        foreach (var c in planas)
        {
            var k = direcciones.FindIndex(x => Math.Abs(x.D.Punto(c.Normal)) > 0.9995);

            if (k < 0)
            {
                direcciones.Add((c.Normal, c.Area));
            }
            else
            {
                direcciones[k] = (direcciones[k].D, direcciones[k].Area + c.Area);
            }
        }

        // ---- Las dos perpendiculares con mas area: las caras de las alas ----
        var mejor = (-1, -1);
        var maximo = 0.0;

        for (var i = 0; i < direcciones.Count; i++)
        {
            for (var j = i + 1; j < direcciones.Count; j++)
            {
                var suma = direcciones[i].Area + direcciones[j].Area;

                if (Math.Abs(direcciones[i].D.Punto(direcciones[j].D)) < 0.02 && suma > maximo)
                {
                    maximo = suma;
                    mejor = (i, j);
                }
            }
        }

        if (mejor.Item1 < 0)
        {
            return null;
        }

        var u = direcciones[mejor.Item1].D;
        var v = (direcciones[mejor.Item2].D - (u * u.Punto(direcciones[mejor.Item2].D))).Unitario();
        var a = u.Cruz(v).Unitario();

        // ---- La caja del solido en esos ejes ----
        double x0 = double.MaxValue, x1 = double.MinValue, y0 = double.MaxValue, y1 = double.MinValue;
        double z0 = double.MaxValue, z1 = double.MinValue;

        foreach (var p in puntos)
        {
            x0 = Math.Min(x0, p.Punto(u));
            x1 = Math.Max(x1, p.Punto(u));
            y0 = Math.Min(y0, p.Punto(v));
            y1 = Math.Max(y1, p.Punto(v));
            z0 = Math.Min(z0, p.Punto(a));
            z1 = Math.Max(z1, p.Punto(a));
        }

        var bx = x1 - x0;
        var by = y1 - y0;
        var largo = z1 - z0;

        if (bx < 0.01 || by < 0.01 || largo < 0.005)
        {
            return null;
        }

        // ---- Cada lado de la caja: lo que ocupan ahi las caras que miran hacia fuera ----
        double AreaEn(V3 n, double pos, V3 eje) =>
            planas.Where(c => c.Normal.Punto(n) > 0.999 && Math.Abs(c.Punto.Punto(eje) - pos) < Tolerancia).Sum(c => c.Area);

        var ax0 = AreaEn(-u, x0, u);
        var ax1 = AreaEn(u, x1, u);
        var ay0 = AreaEn(-v, y0, v);
        var ay1 = AreaEn(v, y1, v);

        // En X, un lado es la cara de fuera de un ala (todo el ancho de la otra direccion por el
        // largo) y el de enfrente solo la punta de la otra ala. Una placa o una canal tienen los
        // dos lados llenos en alguna direccion; una te, ninguno.
        var (grandeX, chicaX) = ax0 >= ax1 ? (ax0, ax1) : (ax1, ax0);
        var (grandeY, chicaY) = ay0 >= ay1 ? (ay0, ay1) : (ay1, ay0);

        if (grandeX < 0.6 * by * largo || chicaX > 0.5 * grandeX || grandeY < 0.6 * bx * largo || chicaY > 0.5 * grandeY)
        {
            return null;
        }

        var xh = ax0 >= ax1 ? x0 : x1;
        var yh = ay0 >= ay1 ? y0 : y1;
        var sx = ax0 >= ax1 ? 1.0 : -1.0;
        var sy = ay0 >= ay1 ? 1.0 : -1.0;

        // ---- Los espesores: la cara de DENTRO de cada ala, la mayor de las que miran al hueco ----
        // El ala A corre a lo largo de U; su cara de fuera esta en y = yh y la de dentro mira hacia
        // +sy·V. La punta del ala B tambien mira hacia alla, pero queda en el otro extremo de la caja.
        double? Espesor(V3 n, V3 eje, double talon, double otroExtremo)
        {
            var grupos = new List<(double Pos, double Area)>();

            foreach (var c in planas.Where(c => c.Normal.Punto(n) > 0.999))
            {
                var pos = c.Punto.Punto(eje);

                if (Math.Abs(pos - otroExtremo) < Tolerancia || Math.Abs(pos - talon) < Tolerancia)
                {
                    continue;
                }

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

            return grupos.Count == 0 ? null : Math.Abs(grupos.OrderByDescending(g => g.Area).First().Pos - talon);
        }

        var tA = Espesor(v * sy, v, yh, yh + (sy * by));
        var tB = Espesor(u * sx, u, xh, xh + (sx * bx));

        if (tA is not double ta || tB is not double tb || ta < 0.0005 || tb < 0.0005 || ta > 0.5 * by || tb > 0.5 * bx)
        {
            return null;
        }

        // ---- Que el volumen sea el de una L (los filetes y chaflanes cambian poco) ----
        if (volumenM3 > 0)
        {
            var esperado = largo * ((bx * ta) + (by * tb) - (ta * tb));
            var razon = volumenM3 / esperado;

            if (razon < 0.8 || razon > 1.25)
            {
                return null;
            }
        }

        var talonEnArranque = (u * xh) + (v * yh) + (a * z0);

        return new AnguloMedido(
            talonEnArranque, a, largo,
            new AlaDeAngulo(u * sx, v * -sy, bx, ta),
            new AlaDeAngulo(v * sy, u * -sx, by, tb));
    }

    /// <summary>Como se le dice al ala en los avisos: «ala horizontal de 76 mm», «ala vertical...».</summary>
    public static string NombreDelAla(AlaDeAngulo ala)
    {
        var ancho = $"{Tornilleria.Mm(ala.Ancho)} mm";

        // Un ala horizontal tiene su cara de fuera mirando arriba o abajo.
        if (Math.Abs(ala.Fuera.Z) > 0.9)
        {
            return "ala horizontal de " + ancho;
        }

        return Math.Abs(ala.Fuera.Z) < 0.1 ? "ala vertical de " + ancho : "ala de " + ancho;
    }
}

/// <summary>En que alas van tornillos.</summary>
public enum AlasConTornillos
{
    /// <summary>En las dos alas de cada angulo.</summary>
    Ambas,

    /// <summary>Solo donde el ala se apoya en acero (tornillos pasantes).</summary>
    SoloAcero,

    /// <summary>Solo donde el ala se apoya en concreto o mamposteria (anclas).</summary>
    SoloConcreto
}

/// <summary>Las opciones del cuadro de los tornillos, con los valores usuales por omision.</summary>
public sealed class OpcionesTornillos
{
    public double DiametroM { get; set; } = Tornilleria.DiametroPorOmisionM;

    /// <summary>A307 (ordinario) o A325 (alta resistencia): solo va en el rotulo.</summary>
    public string Norma { get; set; } = "A307";

    /// <summary>Tornillos por ala. Cero = los que quepan a <see cref="SeparacionM"/>.</summary>
    public int PorAla { get; set; }

    /// <summary>La separacion entre tornillos a lo largo del angulo: 3" (7.5 cm), como en las conexiones.</summary>
    public double SeparacionM { get; set; } = 0.075;

    /// <summary>Lo que se meten las anclas en el concreto. Cero = lo usual del diametro.</summary>
    public double EmpotreM { get; set; }

    public AlasConTornillos Alas { get; set; } = AlasConTornillos.Ambas;
}

/// <summary>
/// Lo que atraviesa la linea probada por el eje de un tornillo: de donde a donde, de que es y de
/// que pieza. Las distancias se miden desde la cara del ala de la que sale la linea, positivas
/// hacia fuera del angulo; negativas, dentro del ala.
/// </summary>
public sealed record TramoProbado(double Desde, double Hasta, ClaseApoyo Clase, long Pieza);

/// <summary>De que lado del ala esta lo que el tornillo aprieta.</summary>
public enum LadoDelApoyo
{
    /// <summary>No toca nada.</summary>
    Ninguno,

    /// <summary>Detras de la cara de fuera del ala: lo normal (el ala se apoya con su espalda).</summary>
    Atras,

    /// <summary>Del lado de dentro del ala.</summary>
    Dentro
}

/// <summary>Lo que el tornillo aprieta.</summary>
/// <param name="AceroM">Lo que mide lo que aprieta ademas del ala (acero o madera), pegado a ella.</param>
/// <param name="ConcretoDesdeM">Si es ancla: donde empieza el concreto, desde la cara del ala.</param>
/// <param name="ConcretoM">Si es ancla: lo que mide el concreto en esa direccion.</param>
/// <param name="YaHayTornillo">Ya hay un tornillo de CadLink en ese eje.</param>
public sealed record ApoyoDelTornillo(
    LadoDelApoyo Lado, bool EsAncla, double AceroM, double ConcretoDesdeM, double ConcretoM,
    bool YaHayTornillo, IReadOnlyList<long> Piezas);

/// <summary>Un tornillo o un ancla completo a lo largo de su eje.</summary>
/// <remarks>
/// Las piezas se miden a lo largo del eje desde la cara LIBRE del ala -la que no toca lo que se
/// aprieta- hacia lo que se aprieta. En un tornillo pasante el cero es donde se apoya la cabeza; en
/// un ancla, donde se apoya la rondana.
/// </remarks>
public sealed record PernoArmado(
    bool EsAncla, double DiametroM, double LargoM, double AgarreM, double EmpotreM,
    IReadOnlyList<PiezaDePerno> Piezas, string Rotulo)
{
    /// <summary>De donde a donde llega, a lo largo de su eje.</summary>
    public (double Desde, double Hasta) Extension =>
        Piezas.Count == 0 ? (0, 0) : (Piezas.Min(p => p.Desde), Piezas.Max(p => p.Hasta));
}

/// <summary>Las cuentas de los tornillos de un angulo.</summary>
public static class TornillosEnAngulo
{
    /// <summary>Hasta donde se acepta un hueco entre el ala y lo que toca, por lo mal que se modele.</summary>
    public const double ContactoM = 0.006;

    /// <summary>Hasta donde se acepta un hueco entre dos piezas que el tornillo aprieta.</summary>
    public const double EntreCapasM = 0.003;

    /// <summary>La llave de los tornillos de una pieza, sin su id: «CadLink|TornillosAngulo|».</summary>
    public static string Prefijo => $"{LlaveDetalle.Aplicacion}|{ClaseDetalle.TornillosAngulo}|";

    /// <summary>
    /// Donde va cada tornillo a lo largo del angulo, desde su arranque: con la distancia minima al
    /// borde en las dos puntas, a la separacion pedida (nunca menos de tres diametros) y centrados.
    /// </summary>
    /// <param name="porAla">Cero = los que quepan a esa separacion.</param>
    public static List<double> AlLargo(double largoM, MedidasTornillo m, int porAla, double separacionM, List<string> avisos)
    {
        var borde = m.BordeMinimoM;
        var minimo = m.SeparacionMinimaM;
        var paso = separacionM;

        if (paso < minimo - 1e-9)
        {
            avisos.Add($"la separacion de {Tornilleria.Cm(paso)} cm es menor que tres diametros; se uso {Tornilleria.Cm(minimo)} cm");
            paso = minimo;
        }

        var libre = largoM - (2 * borde);

        if (libre < -1e-9)
        {
            avisos.Add($"mide {Tornilleria.Cm(largoM)} cm de largo y un tornillo de {m.Nombre} pide {Tornilleria.Cm(borde)} cm a cada borde; se puso uno al centro");
            return new List<double> { largoM / 2 };
        }

        int n;
        double s;

        if (porAla > 0)
        {
            n = porAla;
            var caben = 1 + (int)Math.Floor((libre / minimo) + 1e-9);

            if (n > caben)
            {
                avisos.Add($"no caben {n} tornillos por ala en {Tornilleria.Cm(largoM)} cm con tres diametros entre ellos; se pusieron {caben}");
                n = caben;
            }

            s = n > 1 ? Math.Min(paso, libre / (n - 1)) : 0;
        }
        else
        {
            n = 1 + (int)Math.Floor((libre / paso) + 1e-9);
            s = paso;
        }

        var inicio = (largoM - ((n - 1) * s)) / 2;

        return Enumerable.Range(0, n).Select(i => inicio + (i * s)).ToList();
    }

    /// <summary>
    /// Lo que aprieta el tornillo, de lo que atraviesa la linea por su eje: primero detras del ala;
    /// si ahi no toca nada, del lado de dentro.
    /// </summary>
    /// <param name="atras">Lo que atraviesa desde la cara de fuera del ala hacia fuera.</param>
    /// <param name="dentro">Lo que atraviesa desde la cara de dentro del ala hacia el hueco del angulo.</param>
    public static ApoyoDelTornillo Apoyo(IReadOnlyList<TramoProbado> atras, IReadOnlyList<TramoProbado> dentro)
    {
        // Un tornillo de CadLink que ya atraviesa el ala en ese mismo eje (el de un angulo que se puso
        // espalda con espalda con este).
        var yaHay = atras.Concat(dentro).Any(t => t.Clase == ClaseApoyo.Tornillo && t.Desde < 0.0005 && t.Hasta > 0.0005);

        foreach (var (lado, tramos) in new[] { (LadoDelApoyo.Atras, atras), (LadoDelApoyo.Dentro, dentro) })
        {
            if (Cadena(tramos) is { } c)
            {
                return new ApoyoDelTornillo(lado, c.Ancla, c.Acero, c.Desde, c.Concreto, yaHay, c.Piezas);
            }
        }

        return new ApoyoDelTornillo(LadoDelApoyo.Ninguno, false, 0, 0, 0, yaHay, Array.Empty<long>());
    }

    /// <summary>
    /// Lo que va pegado al ala, una pieza tras otra: la primera a no mas de <see cref="ContactoM"/>
    /// de la cara, y cada siguiente a no mas de <see cref="EntreCapasM"/> de la anterior. Si en la
    /// cadena aparece concreto, ahi termina: lo que sigue es el empotre del ancla.
    /// </summary>
    private static (double Acero, bool Ancla, double Desde, double Concreto, List<long> Piezas)? Cadena(IReadOnlyList<TramoProbado> tramos)
    {
        var orden = tramos
            .Where(t => t.Clase != ClaseApoyo.Tornillo && t.Hasta > 0.0001)
            .OrderBy(t => t.Desde)
            .ToList();

        var cursor = 0.0;
        var piezas = new List<long>();

        foreach (var t in orden)
        {
            if (t.Hasta <= cursor + 1e-6)
            {
                continue;
            }

            var holgura = piezas.Count == 0 ? ContactoM : EntreCapasM;

            if (Math.Max(0, t.Desde) > cursor + holgura)
            {
                break;
            }

            if (t.Clase == ClaseApoyo.Concreto)
            {
                var desde = Math.Max(cursor, Math.Max(0, t.Desde));
                piezas.Add(t.Pieza);
                return (cursor, true, desde, t.Hasta - desde, piezas);
            }

            cursor = Math.Max(cursor, t.Hasta);

            if (!piezas.Contains(t.Pieza))
            {
                piezas.Add(t.Pieza);
            }
        }

        return piezas.Count == 0 ? null : (cursor, false, 0, 0, piezas);
    }

    /// <summary>Si ese tornillo va, segun lo que se pidio en el cuadro.</summary>
    public static bool Lleva(ApoyoDelTornillo a, AlasConTornillos alas) => alas switch
    {
        AlasConTornillos.SoloAcero => !a.EsAncla && a.Lado != LadoDelApoyo.Ninguno,
        AlasConTornillos.SoloConcreto => a.EsAncla,
        _ => true
    };

    /// <summary>
    /// El tornillo -o el ancla- completo: sus piezas a lo largo del eje y su largo comercial.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Tornillo pasante:</b> la cabeza contra la cara libre del ala, el vastago atravesando el ala y
    /// lo que aprieta, y del otro lado la rondana y la tuerca. Si el ala no toca nada se toma un agarre
    /// de dos veces su espesor (como si apretara otra placa igual) y se avisa.
    /// </para>
    /// <para>
    /// <b>Ancla:</b> la rondana y la tuerca contra la cara libre del ala, y la barra atravesando el ala
    /// -y lo que haya entre el ala y el concreto- hasta meterse en el concreto lo que pide su diametro.
    /// Si el concreto no da para tanto (un muro delgado), se mete lo que cabe dejando 2.5 cm.
    /// </para>
    /// </remarks>
    public static PernoArmado Armar(ApoyoDelTornillo a, double espesorM, MedidasTornillo m, OpcionesTornillos o, List<string> avisos)
    {
        var d = m.DiametroM;
        var tr = m.RondanaEspesorM;
        var tu = m.TuercaM;

        if (!a.EsAncla)
        {
            var agarre = espesorM + (a.Lado == LadoDelApoyo.Ninguno ? espesorM : a.AceroM);
            var largo = Tornilleria.LargoComercial(agarre + m.SumarAlAgarreM);

            if (a.Lado == LadoDelApoyo.Ninguno)
            {
                avisos.Add("no toca nada; el tornillo se puso con un agarre de dos veces el espesor del ala");
            }

            var piezas = new List<PiezaDePerno>
            {
                new(ParteDePerno.Cabeza, 0, m.CabezaM, -1, m.EntreCarasM),
                new(ParteDePerno.Vastago, 0, largo, 1, d),
                new(ParteDePerno.Rondana, agarre, tr, 1, m.RondanaM),
                new(ParteDePerno.Tuerca, agarre + tr, tu, 1, m.EntreCarasM)
            };

            return new PernoArmado(false, d, largo, agarre, 0, piezas,
                $"tornillo {o.Norma} Ø {m.Nombre} × {Tornilleria.Nombre(largo)}");
        }

        var antes = espesorM + a.ConcretoDesdeM;
        var empotre = o.EmpotreM > 0 ? o.EmpotreM : m.EmpotreM;

        if (a.ConcretoM < empotre + 0.025)
        {
            var cabe = a.ConcretoM - 0.025 >= 0.04 ? a.ConcretoM - 0.025 : Math.Max(0.02, a.ConcretoM - 0.005);
            avisos.Add($"el concreto mide {Tornilleria.Cm(a.ConcretoM)} cm en esa direccion; el ancla se metio {Tornilleria.Cm(cabe)} cm y no {Tornilleria.Cm(empotre)} cm");
            empotre = Math.Min(empotre, cabe);
        }

        var total = Tornilleria.LargoComercial(antes + empotre + tr + tu + m.SobranteM);

        var ancla = new List<PiezaDePerno>
        {
            new(ParteDePerno.Rondana, 0, tr, -1, m.RondanaM),
            new(ParteDePerno.Tuerca, -tr, tu, -1, m.EntreCarasM),
            new(ParteDePerno.Vastago, antes + empotre, total, -1, d)
        };

        return new PernoArmado(true, d, total, antes, empotre, ancla,
            $"ancla Ø {m.Nombre} × {Tornilleria.Nombre(total)}, empotre {Tornilleria.Cm(empotre)} cm");
    }
}
