using System.Globalization;
using CadLink.Diseno.Concreto.Columnas;

namespace CadLink.Diseno.Integracion;

// ============================================================================
//  EL ENSAMBLE DE LAS COLUMNAS: POR EJE VERTICAL, PISO POR PISO
//
//  Cada columna del modelo es una barra vertical de entrepiso. Aquí se apilan por eje (las que
//  arrancan donde termina la de abajo, a menos de 10 cm en planta) y de cada una se arma lo que pide
//  el diseño (DisenoDeColumnas):
//
//    - LA SECCIÓN en los ejes del motor: x sobre el eje local 2 de ETABS y y sobre el 3, así que la
//      «Base» b de CadLink es t3 y la «Altura» h es t2 (la misma regla de EtabsReader: en una
//      columna, el ancho se mide sobre el eje 3 de la sección).
//    - LA ALTURA LIBRE H: la del entrepiso menos el peralte de la viga más peraltada que llega al
//      nudo de arriba (definición de H en la notación de la NTC-Concreto 2023).
//    - PLANTA BAJA (6.4.4.4.2.4.d, 7.4.4.2.2.d, 8.4.5.1.1): la de abajo de su pila, arrancando en un
//      apoyo o en la cota más baja de las columnas. TERCIO INFERIOR (6.4.4.4.2.3, ductilidad baja): la
//      que arranca en el tercio de abajo de la altura de la estructura.
//    - LAS COMBINACIONES (CombinacionDeColumna), extremo de abajo y de arriba, con la convención del
//      motor (SeccionArmada): P positiva en compresión, Mx positivo comprime la cara +y, My la +x.
//      Desde las resultantes de ETABS (M3 comprime la fibra +2, M2 tensa la +3):
//          Pu = −P,   Mx = −M2,   My = M3,   Vux = V2 (va con My),   Vuy = V3 (va con Mx).
//      La conversión es local y no depende de si la columna se dibujó de abajo arriba: el extremo
//      de abajo es el de menor cota.
//
//  LAS COMBINACIONES DE VARIOS VALORES. En una combinación espectral ETABS da en cada estación un
//  renglón «Max» y otro «Min» por componente, cada uno con el máximo de esa componente: P, Mx y My de
//  un mismo renglón no son simultáneos y no se sabe con qué signo van juntos. Tomar solo «todo
//  máximo» y «todo mínimo» pierde los cuadrantes de signo mixto (revisión técnica, «sospechas»), y
//  la NTC-Sismo 2023, 2.5, pide los signos más desfavorables para cada elemento. Se arman las ocho
//  esquinas de la caja: con G = (Max + Min)/2 y S = (Max − Min)/2 de cada componente,
//      P = GP ± SP,  Mx = GMx ± SMx,  My = GMy ± SMy
//  en los dos extremos con el mismo juego de signos. Eso es del lado seguro: cada extremo recibe
//  las ocho combinaciones de signos, y para la esbeltez los dos extremos quedan en curvatura sencilla
//  (M1/M2 > 0, Cm mayor). Vuy va con el signo de Mx y Vux con el de My.
//
//  LA ESBELTEZ. Si se pide la columna como no restringida (marcos con desplazamiento lateral), se
//  toma como lateral (Ms de 3.3.5.2.5) TODO el momento de la combinación: Fas·(Mns + Ms) ≥ Mns +
//  Fas·Ms, del lado seguro, porque desde las combinaciones ya sumadas no se puede separar la parte de
//  las cargas laterales.
//
//  Escrito desde cero para CadLink (el original apilaba columnas por familias en
//  motor/columnas_engine.py, con las combinaciones de la E.060).
// ============================================================================

/// <summary>Una columna del modelo lista para diseñarse.</summary>
public sealed class ColumnaEnsamblada
{
    /// <summary>La barra del modelo.</summary>
    public required BarraDelModelo Barra { get; init; }

    /// <summary>«C3 (N1)».</summary>
    public string Nombre => Barra.Identificacion;

    /// <summary>El eje de la cuadrícula donde está («2-B»), o su posición.</summary>
    public string Eje { get; init; } = string.Empty;

    /// <summary>Su lugar en la pila, desde 0 (la de abajo).</summary>
    public int Piso { get; init; }

    /// <summary>Altura del entrepiso, de nudo a nudo, cm.</summary>
    public double AlturaDeEntrepiso { get; init; }

    /// <summary>Peralte de la viga más peraltada que llega al nudo de arriba, cm.</summary>
    public double PeralteDeVigas { get; init; }

    /// <summary>La altura libre H, cm.</summary>
    public double AlturaLibre => Math.Max(0.0, AlturaDeEntrepiso - PeralteDeVigas);

    /// <summary>Es de planta baja (arranca en la base).</summary>
    public bool PlantaBaja { get; init; }

    /// <summary>Arranca en el tercio inferior de la altura de la estructura.</summary>
    public bool TercioInferior { get; init; }

    /// <summary>Las combinaciones de diseño en la convención del motor.</summary>
    public IReadOnlyList<CombinacionDeColumna> Combinaciones { get; init; } = Array.Empty<CombinacionDeColumna>();

    /// <summary>La columna trae todas las combinaciones de diseño.</summary>
    public bool CombinacionesCompletas { get; init; } = true;

    /// <summary>Lo que hay que avisar.</summary>
    public List<string> Avisos { get; } = new();

    /// <summary>b de CadLink (en x del motor, sobre el eje local 2), cm; el diámetro en la circular.</summary>
    public double Base => Barra.Seccion.T3;

    /// <summary>h de CadLink (en y del motor, sobre el eje local 3), cm.</summary>
    public double Altura => Barra.Seccion.Forma == FormaDeSeccion.Circular ? Barra.Seccion.T3 : Barra.Seccion.T2;

    /// <summary>
    /// La columna como la pide el diseño automático. De su armado solo cuentan la forma, las medidas
    /// y el recubrimiento (DisenoDeColumnas.Disenar lo reemplaza).
    /// </summary>
    public ColumnaDeConcreto ParaElMotor(
        MaterialConcreto concreto, MaterialAcero acero, Ductilidad ductilidad, GrupoDeEstructura grupo = GrupoDeEstructura.B1,
        double recubrimiento = ArmadosDeColumna.RecubrimientoUsual, double tamanoAgregado = 2.0, DatosDeEsbeltez? esbeltez = null,
        bool sistemaDual = false, int meridianos = 72)
    {
        var n6 = CatalogoVarillas.Numero(6);
        var armado = Barra.Seccion.Forma == FormaDeSeccion.Circular
            ? ArmadosDeColumna.Circular(Base, 6, n6, concreto, acero, false, recubrimiento)
            : ArmadosDeColumna.Rectangular(Base, Altura, n6, 0, null, 0, null, concreto, acero, recubrimiento);

        return new ColumnaDeConcreto
        {
            Armado = armado,
            Ductilidad = ductilidad,
            AlturaLibre = AlturaLibre,
            PlantaBaja = PlantaBaja,
            Grupo = grupo,
            TercioInferior = TercioInferior,
            SistemaDual = sistemaDual,
            TamanoAgregado = tamanoAgregado,
            EsbeltezEnX = esbeltez,
            EsbeltezEnY = esbeltez,
            Combinaciones = Combinaciones,
            Meridianos = meridianos
        };
    }
}

/// <summary>Las columnas de un eje vertical, de abajo hacia arriba.</summary>
public sealed class PilaDeColumnas
{
    /// <summary>El eje («2-B») o la posición.</summary>
    public required string Eje { get; init; }

    /// <summary>Posición en planta del arranque, x, cm.</summary>
    public double X { get; init; }

    /// <summary>Posición en planta del arranque, y, cm.</summary>
    public double Y { get; init; }

    /// <summary>Las columnas, de abajo hacia arriba.</summary>
    public IReadOnlyList<ColumnaEnsamblada> Columnas { get; init; } = Array.Empty<ColumnaEnsamblada>();
}

/// <summary>Lo que sale del ensamble de columnas.</summary>
public sealed class ColumnasDelModelo
{
    /// <summary>Las pilas, una por eje vertical.</summary>
    public List<PilaDeColumnas> Pilas { get; } = new();

    /// <summary>Todas las columnas, pila por pila.</summary>
    public IEnumerable<ColumnaEnsamblada> Todas => Pilas.SelectMany(p => p.Columnas);

    /// <summary>Lo que hay que avisar.</summary>
    public List<string> Avisos { get; } = new();
}

/// <summary>El ensamble de las columnas desde el modelo de fuerzas.</summary>
public static class EnsambleDeColumnas
{
    /// <summary>Apila las columnas por eje y arma sus combinaciones de diseño.</summary>
    /// <param name="m">El modelo.</param>
    /// <param name="s">Las combinaciones elegidas.</param>
    /// <param name="opciones">Las tolerancias.</param>
    /// <param name="restringidas">
    /// Los extremos están restringidos lateralmente (3.3.5.1.2); si no, todo el momento se toma
    /// como lateral para la amplificación (ver el encabezado del archivo).
    /// </param>
    public static ColumnasDelModelo Ensamblar(ModeloDeFuerzas m, SeleccionDeCombinaciones s, OpcionesDeEnsamble? opciones = null, bool restringidas = true)
    {
        var o = opciones ?? new OpcionesDeEnsamble();
        var r = new ColumnasDelModelo();
        var diseno = s.Diseno.Where(d => m.Leidas.Contains(d.Nombre)).ToList();
        var columnas = m.Barras.Where(b => b.Tipo == TipoDeBarra.Columna).OrderBy(b => b.Inferior.Z).ToList();

        if (columnas.Count == 0)
        {
            return r;
        }

        var zMin = columnas.Min(c => c.Inferior.Z);
        var zMax = columnas.Max(c => c.Superior.Z);
        var apoyos = m.Apoyos.Select(a => a.Nudo).ToHashSet(StringComparer.Ordinal);
        var pilas = new List<List<BarraDelModelo>>();

        foreach (var c in columnas)
        {
            var pila = pilas.FirstOrDefault(p =>
            {
                var tope = p[^1];
                return Distancia(tope.Superior, c.Inferior) <= o.ToleranciaDePila && Math.Abs(tope.Superior.Z - c.Inferior.Z) <= o.ToleranciaDeCota;
            });

            if (pila is null)
            {
                pilas.Add(new List<BarraDelModelo> { c });
            }
            else
            {
                pila.Add(c);
            }
        }

        foreach (var p in pilas)
        {
            var eje = EjeDeLaColumna(m, p[0].Inferior.X + p[0].CorrimientoX, p[0].Inferior.Y + p[0].CorrimientoY, o);
            var lista = new List<ColumnaEnsamblada>();

            for (var i = 0; i < p.Count; i++)
            {
                var b = p[i];
                var avisos = new List<string>();

                if (b.Seccion.Forma == FormaDeSeccion.Otra || !b.Seccion.TieneMedidas)
                {
                    r.Avisos.Add($"{b.Identificacion}: la sección «{b.Seccion.Nombre}» no es rectangular ni circular o no trae medidas; no se diseña.");
                    continue;
                }

                var combinaciones = Combinaciones(b, diseno, !restringidas, avisos);
                var c = new ColumnaEnsamblada
                {
                    Barra = b,
                    Eje = eje,
                    Piso = i,
                    AlturaDeEntrepiso = b.Superior.Z - b.Inferior.Z,
                    PeralteDeVigas = PeralteDeLasVigas(m, b, o),
                    PlantaBaja = i == 0 && (apoyos.Contains(b.NudoInferior) || b.Inferior.Z <= zMin + o.ToleranciaDeCota),
                    TercioInferior = b.Inferior.Z < zMin + ((zMax - zMin) / 3) - 1e-6,
                    Combinaciones = combinaciones,
                    CombinacionesCompletas = diseno.All(d => b.Fuerzas.ContainsKey(d.Nombre))
                };
                c.Avisos.AddRange(avisos.Distinct());
                lista.Add(c);
            }

            if (lista.Count > 0)
            {
                r.Pilas.Add(new PilaDeColumnas { Eje = eje, X = p[0].Inferior.X, Y = p[0].Inferior.Y, Columnas = lista });
            }
        }

        if (!restringidas)
        {
            r.Avisos.Add("Columnas no restringidas lateralmente: todo el momento de cada combinación se toma como de las cargas laterales "
                         + "para la amplificación de 3.3.5.2.5 (del lado seguro; no se puede separar desde las combinaciones ya sumadas).");
        }

        return r;
    }

    /// <summary>
    /// Las combinaciones de diseño de una columna en la convención del motor: una por combinación de
    /// un solo valor; las ocho esquinas de la caja en una de varios valores (ver el encabezado).
    /// </summary>
    /// <param name="columna">La barra.</param>
    /// <param name="diseno">Las combinaciones de diseño.</param>
    /// <param name="todoLateral">Tomar todo el momento como lateral (columnas no restringidas).</param>
    /// <param name="avisos">Donde se anota lo que falta.</param>
    public static IReadOnlyList<CombinacionDeColumna> Combinaciones(
        BarraDelModelo columna, IEnumerable<CombinacionElegida> diseno, bool todoLateral, List<string> avisos)
    {
        var salida = new List<CombinacionDeColumna>();

        foreach (var d in diseno)
        {
            if (!columna.Fuerzas.TryGetValue(d.Nombre, out var renglones) || renglones.Count == 0)
            {
                avisos.Add($"La columna {columna.Identificacion} no tiene resultados de «{d.Nombre}»: se diseña sin esa combinación.");
                continue;
            }

            var env = CombinacionesDelModelo.Envolver(renglones);

            if (env.Count < 2)
            {
                avisos.Add($"La columna {columna.Identificacion} trae «{d.Nombre}» en una sola estación: hacen falta los dos extremos.");
                continue;
            }

            var iAbajo = columna.I.Z <= columna.J.Z;
            var abajo = iAbajo ? env[0] : env[^1];
            var arriba = iAbajo ? env[^1] : env[0];
            var b = Extremo.De(abajo);
            var t = Extremo.De(arriba);

            if (!abajo.VariosPasos && !arriba.VariosPasos)
            {
                salida.Add(Combinacion(d, d.Nombre, Mayor(b.PMax, b.PMin), Mayor(b.MxMax, b.MxMin), Mayor(t.MxMax, t.MxMin),
                    Mayor(b.MyMax, b.MyMin), Mayor(t.MyMax, t.MyMin), Mayor(Mayor(b.VxMax, b.VxMin), Mayor(t.VxMax, t.VxMin)),
                    Mayor(Mayor(b.VyMax, b.VyMin), Mayor(t.VyMax, t.VyMin)), todoLateral));
                continue;
            }

            foreach (var sp in new[] { 1, -1 })
            {
                foreach (var sx in new[] { 1, -1 })
                {
                    foreach (var sy in new[] { 1, -1 })
                    {
                        var nombre = $"{d.Nombre} (P{Signo(sp)} Mx{Signo(sx)} My{Signo(sy)})";
                        salida.Add(Combinacion(d, nombre, Esquina(b.PMax, b.PMin, sp), Esquina(b.MxMax, b.MxMin, sx), Esquina(t.MxMax, t.MxMin, sx),
                            Esquina(b.MyMax, b.MyMin, sy), Esquina(t.MyMax, t.MyMin, sy), Esquina(b.VxMax, b.VxMin, sy), Esquina(b.VyMax, b.VyMin, sx), todoLateral));
                    }
                }
            }
        }

        return salida;
    }

    /// <summary>Los valores de un extremo en la convención del motor: P en compresión, Mx = −M2, My = M3, Vx = V2, Vy = V3.</summary>
    private readonly record struct Extremo(
        double PMax, double PMin, double MxMax, double MxMin, double MyMax, double MyMin, double VxMax, double VxMin, double VyMax, double VyMin)
    {
        public static Extremo De(EnvolventeEnEstacion e) =>
            new(-e.PMin, -e.PMax, -e.M2Min, -e.M2Max, e.M3Max, e.M3Min, e.V2Max, e.V2Min, e.V3Max, e.V3Min);
    }

    private static CombinacionDeColumna Combinacion(
        CombinacionElegida d, string nombre, double pu, double mxI, double mxS, double myI, double myS, double vx, double vy, bool todoLateral) => new()
        {
            Nombre = nombre,
            Pu = pu,
            MuxInferior = mxI,
            MuxSuperior = mxS,
            MuyInferior = myI,
            MuySuperior = myS,
            MuxInferiorLateral = todoLateral ? mxI : 0,
            MuxSuperiorLateral = todoLateral ? mxS : 0,
            MuyInferiorLateral = todoLateral ? myI : 0,
            MuySuperiorLateral = todoLateral ? myS : 0,
            Vux = vx,
            Vuy = vy,
            ConSismo = d.ConSismo
        };

    /// <summary>Una esquina de la caja: G ± S con G = (máx + mín)/2 y S = (máx − mín)/2.</summary>
    internal static double Esquina(double max, double min, int signo) => ((max + min) / 2) + (signo * (max - min) / 2);

    /// <summary>El de mayor magnitud con su signo (en una combinación de un solo valor solo difieren si la estación se repite).</summary>
    private static double Mayor(double a, double b) => Math.Abs(a) >= Math.Abs(b) ? a : b;

    private static string Signo(int s) => s > 0 ? "+" : "−";

    private static double Distancia(PuntoDelModelo a, PuntoDelModelo b) => Math.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Y - b.Y) * (a.Y - b.Y)));

    /// <summary>El peralte de la viga más peraltada que llega al nudo de arriba de la columna, cm.</summary>
    private static double PeralteDeLasVigas(ModeloDeFuerzas m, BarraDelModelo c, OpcionesDeEnsamble o)
    {
        var tope = c.Superior;
        var radio = (Math.Max(c.Seccion.T3, c.Seccion.T2) / 2) + 10.0;
        var h = 0.0;

        foreach (var v in m.Barras.Where(b => b.Tipo == TipoDeBarra.Viga))
        {
            if (Math.Abs(((v.I.Z + v.J.Z) / 2) - tope.Z) > o.ToleranciaDeCota)
            {
                continue;
            }

            if (Distancia(v.I, tope) <= radio || Distancia(v.J, tope) <= radio)
            {
                h = Math.Max(h, v.Seccion.T3);
            }
        }

        return h;
    }

    /// <summary>Los ejes de la cuadrícula que pasan por el punto («2-B»: primero los que corren en y), o su posición en metros.</summary>
    private static string EjeDeLaColumna(ModeloDeFuerzas m, double x, double y, OpcionesDeEnsamble o)
    {
        var ejes = m.Ejes.Where(e => e.Distancia(x, y) <= o.ToleranciaDeEje).OrderBy(e => Math.Abs(e.Ux)).ThenBy(e => e.Distancia(x, y))
            .Select(e => e.Nombre).Distinct(StringComparer.Ordinal).ToList();

        if (ejes.Count > 0)
        {
            return string.Join("-", ejes);
        }

        var inv = CultureInfo.InvariantCulture;
        return $"({(x / 100).ToString("0.00", inv)}, {(y / 100).ToString("0.00", inv)})";
    }
}
