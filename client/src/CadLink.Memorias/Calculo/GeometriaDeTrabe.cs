using System.Globalization;

namespace CadLink.Memorias.Calculo;

// ============================================================================
//  LA GEOMETRIA DEL ARMADO DE LA TRABE (LO QUE SE DIBUJA, APARTE PARA PROBARLO)
//
//  De los datos de la hoja TRABE (TrabeDeConcreto) sale donde va cada pieza del dibujo, en cm:
//    - x a lo largo del claro, desde el paño del apoyo izquierdo (0) al del derecho (Ln);
//    - y en la seccion, desde el lecho inferior (0) al superior (h), y a lo ancho desde la cara izquierda (0) a la
//      derecha (b).
//
//  LOS ESTRIBOS. La hoja da una sola separacion para todo el claro (la final: la de cortante con la de torsion,
//  «sep. final»), y cuantos van, ROUNDUP((Ln − 10)/s) + 1: el primero a 5 cm de cada paño y la separacion s de
//  ahi en adelante (el ultimo tramo, el que sobra, junto al paño derecho). Asi se dibujan: una zona, de 5 cm a
//  Ln − 5 cm. Si la hoja no dice cuantos, se cuentan igual.
//
//  LOS CORTES. A-A en el apoyo izquierdo, B-B al centro y C-C en el apoyo derecho. A-A y C-C van a un peralte del
//  paño (o a la mitad del baston superior, si es mas corto; nunca a menos de 10 cm ni a mas de Ln/4), donde ya
//  estan los bastones superiores y el estribo; B-B a la mitad del claro. En cada corte van las corridas y los
//  bastones que pasan por ahi.
//
//  LOS LECHOS. Las barras de un lecho van parejas entre las caras, tangentes por dentro al estribo, con las
//  corridas en las esquinas (las mas gruesas primero) y los bastones repartidos entre ellas. Si no cabe la
//  separacion libre minima de 14.2 (el mayor del diametro de la barra, 2.5 cm y 1.5 veces el agregado; aqui, el
//  mayor de db y 2.5 cm), los bastones que no caben pasan a un segundo lecho, a 2.5 cm libres del primero, como
//  pide la hoja («=>2 lechos o paquetes»).
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>Una zona de estribos de la trabe: de donde a donde (desde el paño izquierdo), a que separacion y cuantos.</summary>
public sealed record ZonaDeEstribos(double Desde, double Hasta, double Separacion, int Cuantos);

/// <summary>Un corte de la trabe: su letra, donde va (desde el paño izquierdo) y que dice de el.</summary>
public sealed record CorteDeTrabe(string Letra, double X, string Donde);

/// <summary>Una barra en la seccion: su centro (cm), su diametro, si es corrida (si no, baston o piel) y su lecho (1, 2 o 0 la piel).</summary>
public sealed record BarraEnSeccion(double X, double Y, double Db, bool Corrida, int Lecho, bool Superior, string Numero)
{
    public bool Piel => Lecho == 0;
}

/// <summary>Las reglas de lo que se dibuja de la trabe (ver el encabezado del archivo).</summary>
public static class GeometriaDeTrabe
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Del paño al primer estribo, cm (el «−10» de la cuenta de la hoja: 5 cm de cada lado).</summary>
    public const double PrimerEstribo = 5;

    /// <summary>La separacion libre minima entre barras de un lecho y entre lechos, cm (14.2).</summary>
    public const double SeparacionLibreMinima = 2.5;

    /// <summary>La zona de estribos de la trabe (una: la hoja da una sola separacion), o ninguna si no hay separacion.</summary>
    public static IReadOnlyList<ZonaDeEstribos> ZonasDeEstribos(TrabeDeConcreto t)
    {
        ArgumentNullException.ThrowIfNull(t);
        var largo = t.Ln - (2 * PrimerEstribo);

        if (!(t.Separacion > 0) || !(largo > 0) || !double.IsFinite(largo / t.Separacion))
        {
            return Array.Empty<ZonaDeEstribos>();
        }

        var cuantos = t.Estribos > 0 ? t.Estribos : (int)Math.Ceiling((largo / t.Separacion) - 1e-9) + 1;
        return new[] { new ZonaDeEstribos(PrimerEstribo, t.Ln - PrimerEstribo, t.Separacion, Math.Min(cuantos, 2000)) };
    }

    /// <summary>Donde va cada estribo, desde el paño izquierdo: a la separacion de su zona desde el primero, y el ultimo a 5 cm del paño derecho.</summary>
    public static IReadOnlyList<double> PosicionesDeEstribos(TrabeDeConcreto t)
    {
        var res = new List<double>();

        foreach (var z in ZonasDeEstribos(t))
        {
            for (var i = 0; i < z.Cuantos - 1; i++)
            {
                var x = z.Desde + (i * z.Separacion);

                if (x >= z.Hasta - 1e-6)
                {
                    break;
                }

                res.Add(x);
            }

            res.Add(z.Hasta);
        }

        return res;
    }

    /// <summary>Los tres cortes: en el apoyo izquierdo, al centro y en el apoyo derecho.</summary>
    public static IReadOnlyList<CorteDeTrabe> CortesDeLaTrabe(TrabeDeConcreto t)
    {
        ArgumentNullException.ThrowIfNull(t);

        double Junto(double baston)
        {
            var x = t.H;

            if (baston > 0)
            {
                x = Math.Min(x, baston / 2);
            }

            return Math.Clamp(x, Math.Min(10, t.Ln / 4), Math.Max(t.Ln / 4, 1e-3));
        }

        var a = Junto(t.BastonSupIzq is null ? 0 : t.LBastonSupIzq);
        var c = t.Ln - Junto(t.BastonSupDer is null ? 0 : t.LBastonSupDer);
        return new[]
        {
            new CorteDeTrabe("A", a, "apoyo izquierdo"),
            new CorteDeTrabe("B", t.Ln / 2, "centro del claro"),
            new CorteDeTrabe("C", c, "apoyo derecho"),
        };
    }

    /// <summary>¿El baston superior izquierdo pasa por x? (va del paño hacia el claro su longitud.)</summary>
    public static bool HayBastonSupIzq(TrabeDeConcreto t, double x) => t.BastonSupIzq is not null && x <= t.LBastonSupIzq + 1e-6;

    public static bool HayBastonSupDer(TrabeDeConcreto t, double x) => t.BastonSupDer is not null && t.Ln - x <= t.LBastonSupDer + 1e-6;

    public static bool HayBastonInf(TrabeDeConcreto t, double x) =>
        t.BastonInf is not null && x >= t.InicioBastonInf - 1e-6 && x <= t.InicioBastonInf + t.LBastonInf + 1e-6;

    /// <summary>Las barras de la seccion en x (desde el paño izquierdo): los lechos superior e inferior y la piel.</summary>
    public static IReadOnlyList<BarraEnSeccion> BarrasDelCorte(TrabeDeConcreto t, double x)
    {
        ArgumentNullException.ThrowIfNull(t);
        var res = new List<BarraEnSeccion>();
        var bastonesSup = new List<BarrasDeTrabe>();

        if (HayBastonSupIzq(t, x))
        {
            bastonesSup.Add(t.BastonSupIzq!);
        }

        if (HayBastonSupDer(t, x))
        {
            bastonesSup.Add(t.BastonSupDer!);
        }

        res.AddRange(Lecho(t, t.CorridasSup, bastonesSup, superior: true));
        res.AddRange(Lecho(t, t.CorridasInf, HayBastonInf(t, x) ? new[] { t.BastonInf! } : Array.Empty<BarrasDeTrabe>(), superior: false));

        // La piel: barras en cada cara lateral, parejas entre el lecho superior y el inferior.
        if (t.PielPorCara > 0)
        {
            var arriba = res.Where(b => b.Superior && b.Lecho > 0).Select(b => b.Y - (b.Db / 2)).DefaultIfEmpty(t.H - t.Recubrimiento - t.DbEstribo).Min();
            var abajo = res.Where(b => !b.Superior && b.Lecho > 0).Select(b => b.Y + (b.Db / 2)).DefaultIfEmpty(t.Recubrimiento + t.DbEstribo).Max();
            var xc = t.Recubrimiento + t.DbEstribo + (t.DbPiel / 2);

            for (var i = 1; i <= t.PielPorCara; i++)
            {
                var y = abajo + ((arriba - abajo) * i / (t.PielPorCara + 1));
                res.Add(new BarraEnSeccion(xc, y, t.DbPiel, false, 0, false, t.Piel));
                res.Add(new BarraEnSeccion(t.B - xc, y, t.DbPiel, false, 0, false, t.Piel));
            }
        }

        return res;
    }

    /// <summary>Un lecho (y su segundo, si hace falta): las corridas en las esquinas y los bastones entre ellas.</summary>
    private static IEnumerable<BarraEnSeccion> Lecho(TrabeDeConcreto t, IReadOnlyList<BarrasDeTrabe> corridas, IReadOnlyList<BarrasDeTrabe> bastones, bool superior)
    {
        // Las barras, una por una: las corridas de la mas gruesa a la mas delgada (las gruesas a las esquinas).
        var c = corridas.OrderByDescending(g => g.Db).SelectMany(g => Enumerable.Repeat((g.Db, true, g.Numero), g.Cantidad)).ToList();
        var bs = bastones.SelectMany(g => Enumerable.Repeat((g.Db, false, g.Numero), g.Cantidad)).ToList();

        if (c.Count + bs.Count == 0)
        {
            yield break;
        }

        var x0 = t.Recubrimiento + t.DbEstribo;
        var x1 = t.B - t.Recubrimiento - t.DbEstribo;
        var ancho = x1 - x0;

        // ¿Cuantas caben en un lecho con la separacion libre minima? Las corridas van todas en el primero.
        bool Caben(int n, double dbs, double dbMax) => n <= 1 || ancho - dbs >= (n - 1) * Math.Max(SeparacionLibreMinima, dbMax) - 1e-9;
        var primero = new List<(double Db, bool Corrida, string Numero)>(c);
        var segundo = new List<(double Db, bool Corrida, string Numero)>();

        foreach (var b in bs)
        {
            var prueba = primero.Append(b).ToList();

            if (primero.Count < 2 || Caben(prueba.Count, prueba.Sum(p => p.Db), prueba.Max(p => p.Db)))
            {
                primero.Add(b);
            }
            else
            {
                segundo.Add(b);
            }
        }

        var orden = Repartir(primero);
        var y1 = superior ? t.H - AlEstribo(t) - (orden.Max(p => p.Db) / 2) : AlEstribo(t) + (orden.Max(p => p.Db) / 2);

        foreach (var (b, xc) in Acomodar(orden, x0, x1))
        {
            yield return new BarraEnSeccion(xc, y1, b.Db, b.Corrida, 1, superior, b.Numero);
        }

        if (segundo.Count > 0)
        {
            var paso = (orden.Max(p => p.Db) / 2) + SeparacionLibreMinima + (segundo.Max(p => p.Db) / 2);
            var y2 = superior ? y1 - paso : y1 + paso;

            // El segundo lecho, parejo entre las caras como el primero (una sola barra, al centro).
            foreach (var (b, xc) in Acomodar(segundo, x0, x1))
            {
                yield return new BarraEnSeccion(xc, y2, b.Db, false, 2, superior, b.Numero);
            }
        }
    }

    private static double AlEstribo(TrabeDeConcreto t) => t.Recubrimiento + t.DbEstribo;

    /// <summary>Las corridas en las dos esquinas y los bastones repartidos entre las demas, parejos (de afuera hacia adentro).</summary>
    private static List<(double Db, bool Corrida, string Numero)> Repartir(List<(double Db, bool Corrida, string Numero)> barras)
    {
        var corridas = barras.Where(b => b.Corrida).ToList();
        var bastones = barras.Where(b => !b.Corrida).ToList();
        var n = barras.Count;
        var res = new (double Db, bool Corrida, string Numero)[n];

        // Las esquinas: dos corridas (si hay); las demas corridas, parejas entre ellas, y los bastones en lo que queda.
        if (corridas.Count >= 2 || bastones.Count == 0)
        {
            res[0] = corridas.Count > 0 ? corridas[0] : bastones[0];
            if (n > 1)
            {
                res[n - 1] = corridas.Count > 1 ? corridas[1] : bastones[^1];
            }

            var restantes = corridas.Skip(2).ToList();
            var huecos = Math.Max(0, n - 2);

            // Las corridas que sobran, parejas en los lugares de adentro (uno distinto para cada una); los bastones, en los demas.
            var deCorridas = new HashSet<int>();

            for (var k = 0; k < restantes.Count; k++)
            {
                var lugar = 1 + (int)Math.Floor((k + 0.5) * huecos / restantes.Count);
                deCorridas.Add(lugar);
                res[lugar] = restantes[k];
            }

            var j = 0;

            for (var i = 1; i <= huecos; i++)
            {
                if (!deCorridas.Contains(i))
                {
                    res[i] = bastones[j++];
                }
            }
        }
        else
        {
            // Sin dos corridas (una hoja rara): en el orden en que vienen.
            return barras;
        }

        return res.ToList();
    }

    /// <summary>Los centros: la primera y la ultima tangentes por dentro al estribo, las demas parejas entre ellas.</summary>
    private static IEnumerable<((double Db, bool Corrida, string Numero) Barra, double X)> Acomodar(
        List<(double Db, bool Corrida, string Numero)> barras, double x0, double x1)
    {
        var n = barras.Count;

        if (n == 1)
        {
            yield return (barras[0], (x0 + x1) / 2);
            yield break;
        }

        var a = x0 + (barras[0].Db / 2);
        var b = x1 - (barras[^1].Db / 2);

        for (var i = 0; i < n; i++)
        {
            yield return (barras[i], a + ((b - a) * i / (n - 1)));
        }
    }

    /// <summary>«4#6 + 3#5» de un lecho de la seccion (o «—» si no hay).</summary>
    public static string RotuloDelLecho(IEnumerable<BarraEnSeccion> barras)
    {
        var grupos = barras.GroupBy(b => (b.Corrida, b.Numero, b.Db)).OrderByDescending(g => g.Key.Corrida).ThenByDescending(g => g.Key.Db)
            .Select(g => g.Count().ToString(Inv) + "#" + g.Key.Numero + (g.Key.Corrida ? " corr." : " bastón")).ToList();
        return grupos.Count == 0 ? "—" : string.Join(" + ", grupos);
    }
}
