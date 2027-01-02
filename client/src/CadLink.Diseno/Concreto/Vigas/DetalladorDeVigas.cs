namespace CadLink.Diseno.Concreto.Vigas;

// ============================================================================
//  DETALLADOR DE VIGAS CONTINUAS (NTC-Concreto 2023, 6.3.5, 6.3.7.3, 6.3.7.7, 7.3.4, 8.3.3, 8.5,
//  13.6 y 14.4)
//
//  Propone el armado de una viga continua a partir de sus envolventes factorizadas:
//
//    1. CORRIDAS de cada lecho, para toda la viga: el menor número de barras (dos o más) del
//       menor diámetro que cumple, con su resistencia y no con la demanda:
//         - As,mín (6.3.5.1.2; en alta, en cada lecho de toda sección, 8.3.3.1), del #4 o más
//           (6.3.5.1.1, 7.3.4.1.1, 8.3.3.1);
//         - arriba, el momento negativo del tercio central de cada tramo (así los bastones se
//           cortan antes; criterio del programa original);
//         - en media y alta, MR de la sección con solo las corridas ≥ 1/4 del mayor MR de los
//           paños (7.3.4.1.2, 8.3.3.2) y, en media, el área inferior ≥ 1/4 de la máxima
//           inferior del claro (7.3.4.1.1);
//         - el refuerzo positivo que entra a los apoyos (6.3.7.3.10.1 y .2) y el de integridad de
//           vigas perimetrales (6.3.7.7.1);
//         - la separación por agrietamiento de 13.6.2 (6.3.7.2.2) y, con torsión, 30 cm (6.3.7.5.1);
//         - que quepan en una capa (14.2.1).
//       Como el 1/4 depende de los MR de los paños, que dependen de las corridas, se itera.
//    2. BASTONES SUPERIORES en cada apoyo, un solo grupo (un diámetro, en la cama de bastones de
//       CadLink): el de menor área con MR⁻ ≥ Mu⁻ en los dos paños, sin pasar el acero máximo ni
//       dejar de ser controlada por tensión. Su longitud desde cada paño es la mayor de:
//         - el corte teórico (donde las corridas solas ya bastan) más el mayor de d y 12db
//           (6.3.7.3.4);
//         - Ld desde el paño, que es la sección de momento máximo (6.3.7.3.3), ×1.25 en media
//           (7.3.4.1.3);
//         - si las corridas son menos de un tercio del acero negativo del paño, el punto de
//           inflexión más el mayor de d, 12db y Ln/16 (6.3.7.3.10.4).
//       Del lado que no lo necesita, lo que le falte para desarrollarse más allá del paño que sí
//       (Ld y d o 12db medidos desde ese paño, menos el ancho del apoyo).
//    3. BASTONES INFERIORES en los apoyos, si el paño necesita más MR⁺ que el de las corridas: por
//       la demanda o, en media y alta, por MR⁺ ≥ 1/2 MR⁻ del mismo paño (7.3.4.1.2, 8.3.3.2).
//    4. BASTÓN INFERIOR AL CENTRO, donde el momento positivo pasa lo que dan las corridas (y los
//       bastones inferiores de los apoyos): cortes teóricos más el mayor de d y 12db, y al menos
//       Ld a cada lado de la sección de momento máximo (6.3.7.3.3).
//    5. ESTRIBOS con CortanteDeVigas (cortante por capacidad con los Mpr de los paños armados) y,
//       si hay torsión, TorsionDeVigas: su Al se aparta de los lechos y de la piel.
//    6. CORTES EN ZONA DE TENSIÓN (6.3.7.3.6): si un bastón termina donde su lecho sigue a
//       tensión y ahí Vu > 2VR/3, se alarga hasta el punto de momento nulo.
//    7. Las REVISIONES de cada tramo con el armado propuesto: las tres secciones críticas y los
//       requisitos entre secciones (TramosDeVigas), los estribos, el diagrama resistente contra el
//       de diseño a lo largo del claro, los anclajes con doblez en los apoyos extremos (14.4.3.1,
//       7.3.4.1.3, 8.5.6.1) y, en alta, el ancho de los nudos interiores (8.5.2.5).
//
//  Las longitudes se redondean a 5 cm hacia arriba. Un corte a menos de 30 cm del paño
//  opuesto se lleva hasta él (criterio del programa original).
//
//  Lo que se dejó fuera del programa original, y por qué:
//    - la regla de 4/3 en vigas sísmicas y la comparación de los mínimos sísmicos con la demanda:
//      eran errores (problemas 2 y 3 de la revisión técnica). Aquí los mínimos se piden a la
//      resistencia del acero colocado;
//    - los bastones en dos escalones y en dos diámetros: CadLink guarda un grupo por lecho y por
//      ubicación (BastonSeccion);
//    - el lápiz mágico (barras fijadas por el usuario), la unión de barras cercanas, el anidado de
//      ganchos, los muros de concreto armado interiores donde se ancla el acero y los cambios de
//      peralte entre tramos: son del editor y del dibujo del programa original, no de la norma;
//    - las vigas chatas y sus estribos de montaje: la NTC pide estribos en toda viga;
//    - las constantes de la E.060 (ρmáx = 0.75ρb para todo, k1 = 1/3 en muros, Ld con 8.2 y 6.6,
//      empalmes de 9 m de la varilla peruana).
//
//  Adaptado de motor/core/detallador_continuo.py, motor/core/cortes_teoricos.py,
//  motor/core/tramo_continuo.py, motor/core/viga_continua.py, motor/core/nudo_apoyo.py y
//  motor/core/armadura.py de STRUCTURAL DESIGN (© 2026 Luis Maldonado de la Torre, licencia MIT;
//  ver AGRADECIMIENTOS.md). Las ecuaciones son las de la NTC-Concreto 2023.
// ============================================================================

/// <summary>El detallado automático de vigas continuas.</summary>
public static class DetalladorDeVigas
{
    /// <summary>Las longitudes de los bastones se redondean a este múltiplo, cm.</summary>
    public const double Redondeo = 5.0;

    /// <summary>Un corte a menos de esto del paño opuesto se lleva hasta él, cm.</summary>
    public const double DistanciaParaLlegar = 30.0;

    /// <summary>La punta del doblez queda a esto de la cara opuesta del apoyo, cm (7.9.2.3: dentro de los 50 mm más alejados).</summary>
    public const double RecubrimientoDelDoblez = 5.0;

    /// <summary>Propone el armado de la viga continua y lo revisa.</summary>
    public static ArmadoDeVigaContinua Detallar(VigaContinuaDeConcreto v)
    {
        if (v.Tramos.Count == 0 || v.Apoyos.Count != v.Tramos.Count + 1)
        {
            throw new ArgumentException("La viga necesita al menos un tramo y un apoyo más que tramos.", nameof(v));
        }

        var permitidos = (v.DiametrosEstribos ?? CatalogoVarillas.DeEstribos).Where(e => e.Octavos >= 3 - 1e-9).OrderBy(e => e.Octavos).ToList();
        var estribo = permitidos.FirstOrDefault() ?? CatalogoVarillas.Numero(3);
        var resultado = Intentar(v, estribo);

        // El estribo fija d: si el diseño pidió uno más grueso, se vuelve a detallar con él.
        for (var i = 0; i < 2; i++)
        {
            var usado = resultado.Tramos.Max(t => t.Cortante.Estribo.Octavos);

            if (usado <= estribo.Octavos + 1e-9)
            {
                break;
            }

            estribo = CatalogoVarillas.Numero(usado);
            resultado = Intentar(v, estribo);
        }

        return resultado;
    }

    // ------------------------------------------------------------------------------------
    //  Los datos de cada tramo y de cada apoyo durante el diseño
    // ------------------------------------------------------------------------------------

    /// <summary>Un bastón de un apoyo: el grupo y cuánto entra a cada tramo desde el paño.</summary>
    private sealed class BastonDeApoyo
    {
        public GrupoDeBarras Grupo = new(0, CatalogoVarillas.Numero(4));
        public double LargoIzquierdo;
        public double LargoDerecho;
        public string GobiernaIzquierdo = string.Empty;
        public string GobiernaDerecho = string.Empty;
        public double CorteIzquierdo;
        public double CorteDerecho;
        public double ExtensionIzquierda;
        public double ExtensionDerecha;
        public double Ld;
    }

    /// <summary>El bastón inferior del centro de un tramo.</summary>
    private sealed class BastonCentral
    {
        public GrupoDeBarras Grupo = new(0, CatalogoVarillas.Numero(4));
        public double Inicio;
        public double Fin;
        public double CorteIzquierdo;
        public double Extension;
        public double Ld;
        public string Gobierna = string.Empty;
    }

    private sealed class Pieza
    {
        public int K;
        public string Nombre = string.Empty;
        public TramoDeVigaContinua Datos = null!;
        public VigaDeConcreto Viga = null!;
        public double Ln;
        public ApoyoDeViga ApoyoIzquierdo = null!;
        public ApoyoDeViga ApoyoDerecho = null!;
        public bool NudoIzquierdo;
        public bool NudoDerecho;
        public bool ContinuoIzquierdo;
        public bool ContinuoDerecho;
        public bool Voladizo;
        public List<EstacionDeEnvolvente> Estaciones = new();
        public double ReservaSuperior;
        public double ReservaInferior;
        public double AlLateral;
        public ResultadoDeTorsion? TorsionExtremos;
        public ResultadoDeTorsion? TorsionCentro;
        public BastonCentral? Centro;
        public double XMaximoPositivo;

        public double Interpolar(double x, Func<EstacionDeEnvolvente, double> f)
        {
            var e = Estaciones;

            if (x <= e[0].X)
            {
                return f(e[0]);
            }

            for (var i = 1; i < e.Count; i++)
            {
                if (x <= e[i].X)
                {
                    var t = e[i].X > e[i - 1].X ? (x - e[i - 1].X) / (e[i].X - e[i - 1].X) : 0;
                    return f(e[i - 1]) + ((f(e[i]) - f(e[i - 1])) * t);
                }
            }

            return f(e[^1]);
        }

        public double MNegativo(double x) => Math.Max(0, -Interpolar(x, s => s.MuMinimo));

        public double MPositivo(double x) => Math.Max(0, Interpolar(x, s => s.MuMaximo));

        public double V(double x) => Math.Max(Math.Abs(Interpolar(x, s => s.VuMaximo)), Math.Abs(Interpolar(x, s => s.VuMinimo)));

        public double T(double x) => Math.Abs(Interpolar(x, s => s.Tu));

        /// <summary>Los puntos donde se muestrea el claro: cada centímetro y las estaciones.</summary>
        public IEnumerable<double> Muestras()
        {
            var n = (int)Math.Ceiling(Ln);

            for (var i = 0; i <= n; i++)
            {
                yield return Math.Min(i, Ln);
            }

            foreach (var e in Estaciones)
            {
                yield return e.X;
            }
        }
    }

    private sealed class Estado
    {
        public VigaContinuaDeConcreto V = null!;
        public List<Pieza> Piezas = new();
        public LechoDeBarras CorridaSuperior = LechoDeBarras.Vacio;
        public LechoDeBarras CorridaInferior = LechoDeBarras.Vacio;
        public BastonDeApoyo?[] Superiores = Array.Empty<BastonDeApoyo?>();
        public BastonDeApoyo?[] Inferiores = Array.Empty<BastonDeApoyo?>();
        public List<string> Avisos = new();
    }

    // ------------------------------------------------------------------------------------
    //  El diseño
    // ------------------------------------------------------------------------------------

    private static ArmadoDeVigaContinua Intentar(VigaContinuaDeConcreto v, VarillaCorrugada estribo)
    {
        var e = Preparar(v, estribo);
        var n = v.Tramos.Count;
        e.Superiores = new BastonDeApoyo?[n + 1];
        e.Inferiores = new BastonDeApoyo?[n + 1];

        var objetivoSup = e.Piezas.Select(p => p.Voladizo ? 0 : MaximoEntre(p, p.Ln / 3, 2 * p.Ln / 3, p.MNegativo)).ToArray();
        var objetivoInf = new double[n];
        var areaSup = new double[n];
        var areaInf = new double[n];

        for (var iter = 0; iter < 8; iter++)
        {
            var sup = ElegirCorrida(e, Lecho.Superior, objetivoSup, areaSup);
            e.CorridaSuperior = sup;
            var inf = ElegirCorrida(e, Lecho.Inferior, objetivoInf, areaInf);
            e.CorridaInferior = inf;

            for (var j = 0; j <= n; j++)
            {
                e.Superiores[j] = DisenarBastonDeApoyo(e, j, Lecho.Superior);
            }

            for (var j = 0; j <= n; j++)
            {
                e.Inferiores[j] = DisenarBastonDeApoyo(e, j, Lecho.Inferior);
            }

            // Con los inferiores ya puestos cambia el acero de compresión de los paños: se
            // revisan los superiores una vez más.
            for (var j = 0; j <= n; j++)
            {
                e.Superiores[j] = DisenarBastonDeApoyo(e, j, Lecho.Superior);
            }

            foreach (var p in e.Piezas)
            {
                p.Centro = DisenarBastonCentral(e, p);
            }

            // Nuevos objetivos de las corridas con lo que dio este paso.
            var ductil = v.Ductilidad != Ductilidad.Baja;
            var nuevosSup = new double[n];
            var nuevosInf = new double[n];
            var nuevasAreaSup = new double[n];
            var nuevasAreaInf = new double[n];

            foreach (var p in e.Piezas)
            {
                var izq = ArmadoEn(e, p, 0);
                var der = ArmadoEn(e, p, p.Ln);
                var mrMax = 0.0;

                foreach (var (a, nudo) in new[] { (izq, p.NudoIzquierdo), (der, p.NudoDerecho) })
                {
                    if (nudo)
                    {
                        mrMax = Math.Max(mrMax, Math.Max(p.Viga.Resistencia(a, Lecho.Superior, p.ReservaSuperior).MR,
                            p.Viga.Resistencia(a, Lecho.Inferior, p.ReservaInferior).MR));
                    }
                }

                var cuarto = ductil ? 0.25 * mrMax : 0;
                nuevosSup[p.K] = Math.Max(p.Voladizo ? 0 : MaximoEntre(p, p.Ln / 3, 2 * p.Ln / 3, p.MNegativo), cuarto);
                nuevosInf[p.K] = cuarto;

                var maxInf = p.Muestras().Max(x => ArmadoEn(e, p, x).Inferior.Area);
                var maxSupApoyos = Math.Max(izq.Superior.Area, der.Superior.Area);
                // Los extremos son monolíticos con columnas, muros o vigas: 1/4 (6.3.7.3.10.2).
                nuevasAreaInf[p.K] = 0.25 * maxInf;
                nuevasAreaSup[p.K] = v.EsPerimetral ? maxSupApoyos / 6 : 0;
            }

            objetivoSup = nuevosSup;
            objetivoInf = nuevosInf;
            areaSup = nuevasAreaSup;
            areaInf = nuevasAreaInf;

            // Si con los nuevos objetivos las corridas no cambian, el armado ya es consistente.
            if (MismoLecho(ElegirCorrida(e, Lecho.Superior, objetivoSup, areaSup), sup)
                && MismoLecho(ElegirCorrida(e, Lecho.Inferior, objetivoInf, areaInf), inf))
            {
                break;
            }
        }

        return Terminar(e);
    }

    private static bool MismoLecho(LechoDeBarras a, LechoDeBarras b) => a.ToString() == b.ToString();

    private static Estado Preparar(VigaContinuaDeConcreto v, VarillaCorrugada estribo)
    {
        var e = new Estado { V = v };
        var n = v.Tramos.Count;

        for (var k = 0; k < n; k++)
        {
            var t = v.Tramos[k];

            if (t.Estaciones.Count < 2)
            {
                throw new ArgumentException($"El tramo {k + 1} necesita al menos dos estaciones de envolvente.", nameof(v));
            }

            var izq = v.Apoyos[k];
            var der = v.Apoyos[k + 1];
            var viga = new VigaDeConcreto(t.Seccion, v.Concreto, v.Acero, v.Ductilidad, v.Recubrimiento, estribo, v.TamanoAgregado,
                SeparacionEntreCapas: v.BastonesEnCama ? 2.5 : 0);
            var p = new Pieza
            {
                K = k,
                Nombre = string.IsNullOrWhiteSpace(t.Nombre) ? $"Tramo {k + 1}" : t.Nombre,
                Datos = t,
                Viga = viga,
                Ln = t.ClaroLibre,
                ApoyoIzquierdo = izq,
                ApoyoDerecho = der,
                NudoIzquierdo = izq.EsNudo,
                NudoDerecho = der.EsNudo,
                ContinuoIzquierdo = k > 0,
                ContinuoDerecho = k < n - 1,
                Voladizo = izq.Tipo == TipoDeApoyo.Libre || der.Tipo == TipoDeApoyo.Libre,
                Estaciones = t.Estaciones.OrderBy(x => x.X).ToList()
            };

            // Torsión: Tu a d del paño (6.3.2.5.3) en los extremos y el mayor fuera de las zonas extremas.
            var d = viga.H - viga.AlPanoDelEstribo - 1.0;
            var zona = v.Ductilidad != Ductilidad.Baja ? 2 * viga.H : p.Ln / 4;
            var tuExt = Math.Max(p.T(Math.Min(d, p.Ln)), p.T(Math.Max(0, p.Ln - d)));
            var tuCen = zona * 2 >= p.Ln ? tuExt : MaximoEntre(p, zona, p.Ln - zona, p.T);

            if (tuExt > 0 || tuCen > 0)
            {
                var vc = CortanteUnaDireccion.ConRefuerzoMinimo(v.Concreto, viga.Bw, d, 0).Vc;
                p.TorsionExtremos = TorsionDeVigas.Revisar(viga, tuExt, Math.Max(p.V(0), p.V(p.Ln)), d, vc, t.Torsion, t.CargaAxial, "Torsión en los extremos");
                p.TorsionCentro = TorsionDeVigas.Revisar(viga, tuCen, p.V(zona), d, vc, t.Torsion, t.CargaAxial, "Torsión en el centro");
                var tors = new[] { p.TorsionExtremos, p.TorsionCentro }.Where(x => !x.Despreciable).ToList();

                if (tors.Count > 0)
                {
                    p.ReservaSuperior = tors.Max(x => x.AlPorCaraHorizontal);
                    p.ReservaInferior = p.ReservaSuperior;
                    p.AlLateral = tors.Max(x => x.AlPorCaraVertical);
                }
            }

            p.XMaximoPositivo = p.Muestras().MaxBy(p.MPositivo);
            e.Piezas.Add(p);
        }

        return e;
    }

    /// <summary>
    /// ¿Cabe el doblez de esa varilla en el apoyo j, si es extremo? (14.4.3.1, 7.3.4.1.3, 8.5.6.1):
    /// el disponible va del paño (o del paño del núcleo en media y alta) a 5 cm de la cara opuesta.
    /// En un apoyo interior o en el extremo libre de un voladizo no hay doblez y siempre cabe.
    /// </summary>
    private static bool CabeElDoblez(Estado e, int j, VarillaCorrugada v)
    {
        var apoyo = e.V.Apoyos[j];

        if (apoyo.Tipo == TipoDeApoyo.Libre || (j > 0 && j < e.V.Tramos.Count))
        {
            return true;
        }

        var viga = e.Piezas[Math.Min(j, e.Piezas.Count - 1)].Viga;
        var disponible = apoyo.Ancho - RecubrimientoDelDoblez - (ReglasDeVigas.AnclajeDesdeElNucleo(e.V.Ductilidad) ? apoyo.Recubrimiento : 0);
        return ReglasDeVigas.LongitudConGancho(viga, v) <= disponible + 1e-9;
    }

    /// <summary>El máximo de una función del claro entre x0 y x1, en las muestras.</summary>
    private static double MaximoEntre(Pieza p, double x0, double x1, Func<double, double> f) =>
        p.Muestras().Where(x => x >= x0 - 1e-9 && x <= x1 + 1e-9).Select(f).DefaultIfEmpty(f((x0 + x1) / 2)).Max();

    /// <summary>
    /// Las corridas de un lecho: el menor número de barras (y luego la menor área) que cumple en
    /// todos los tramos los mínimos por área y por resistencia.
    /// </summary>
    private static LechoDeBarras ElegirCorrida(Estado e, Lecho lecho, IReadOnlyList<double> objetivoMR, IReadOnlyList<double> objetivoArea)
    {
        var v = e.V;
        var diametros = (v.DiametrosCorridos ?? CatalogoVarillas.Longitudinales.Where(x => x.Octavos <= 8).ToList())
            .Where(x => x.Octavos >= 4 - 1e-9).OrderBy(x => x.AreaCm2).ToList();

        if (diametros.Count == 0)
        {
            diametros.Add(CatalogoVarillas.Numero(4));
        }

        var otra = lecho == Lecho.Superior ? e.CorridaInferior : e.CorridaSuperior;

        if (!otra.TieneBarras)
        {
            otra = LechoDeBarras.De(2, diametros[0]);
        }

        (int n, double area, LechoDeBarras l)? mejor = null;
        (int n, double area, LechoDeBarras l)? mayor = null;

        // Primero las varillas cuyo doblez cabe en los apoyos extremos; si ninguna sirve, todas.
        var anclan = diametros.Where(x => CabeElDoblez(e, 0, x) && CabeElDoblez(e, e.V.Tramos.Count, x)).ToList();
        var paso = anclan.Count > 0 ? anclan : diametros;

        if (anclan.Count == 0)
        {
            e.Avisos.Add("El doblez de ninguna varilla permitida para corridas cabe en los apoyos extremos: conviene ampliarlos "
                         + "o anclar con cabeza (14.4.4).");
        }

        foreach (var diam in paso)
        {
            var caben = e.Piezas.Min(p => ReglasDeVigas.BarrasQueCaben(p.Viga, diam));

            for (var n = 2; n <= Math.Max(2, caben); n++)
            {
                var l = LechoDeBarras.De(n, diam);

                if (mayor is null || l.Area > mayor.Value.area)
                {
                    mayor = (n, l.Area, l);
                }

                if (n > caben || !CorridaCumple(e, lecho, l, otra, objetivoMR, objetivoArea))
                {
                    continue;
                }

                if (mejor is null || n < mejor.Value.n || (n == mejor.Value.n && l.Area < mejor.Value.area - 1e-9))
                {
                    mejor = (n, l.Area, l);
                }

                break;
            }
        }

        if (mejor is null)
        {
            e.Avisos.Add($"Ninguna corrida {(lecho == Lecho.Superior ? "superior" : "inferior")} de una capa con los diámetros permitidos "
                         + "cumple todos los mínimos: se propone la de mayor área y las revisiones dicen qué falta.");
            return mayor!.Value.l;
        }

        return mejor.Value.l;
    }

    private static bool CorridaCumple(
        Estado e, Lecho lecho, LechoDeBarras corrida, LechoDeBarras otra, IReadOnlyList<double> objetivoMR, IReadOnlyList<double> objetivoArea)
    {
        foreach (var p in e.Piezas)
        {
            var viga = p.Viga;
            var armado = lecho == Lecho.Superior ? new ArmadoDeSeccion(corrida, otra) : new ArmadoDeSeccion(otra, corrida);
            var reserva = lecho == Lecho.Superior ? p.ReservaSuperior : p.ReservaInferior;
            var d = viga.PeralteEfectivo(corrida);

            if (corrida.Area - reserva < ReglasDeVigas.AceroMinimo(viga, d, lecho) - 1e-9)
            {
                return false;
            }

            if (corrida.Area < objetivoArea[p.K] - 1e-9)
            {
                return false;
            }

            if (objetivoMR[p.K] > 0 && viga.Resistencia(armado, lecho, reserva).MR < objetivoMR[p.K] - 1e-6)
            {
                return false;
            }

            // Separación entre centros: agrietamiento (13.6.2) y, con torsión, 30 cm (6.3.7.5.1).
            var s = ReglasDeVigas.SeparacionEntreCentros(viga, corrida.Barras, corrida.DiametroMayor);
            var sMax = ReglasDeVigas.SeparacionPorAgrietamiento(2.0 / 3.0 * viga.Acero.Fy, viga.AlPanoDelEstribo);

            if (reserva > 0)
            {
                sMax = Math.Min(sMax, 30.0);
            }

            if (s > sMax + 1e-9)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>El armado que cruza la sección a x cm del paño izquierdo de la pieza.</summary>
    private static ArmadoDeSeccion ArmadoEn(Estado e, Pieza p, double x)
    {
        var sup = e.CorridaSuperior;
        var inf = e.CorridaInferior;

        void Sumar(ref LechoDeBarras lecho, GrupoDeBarras g, LechoDeBarras corrida, Pieza pz)
        {
            var enCapa1 = !e.V.BastonesEnCama
                          && corrida.BarrasEnCapa1 + lecho.BarrasEnCapa2 + g.Cantidad <=
                          ReglasDeVigas.BarrasQueCaben(pz.Viga, g.Diametro.DiametroCm >= corrida.DiametroMayor ? g.Diametro : corrida.Capa1[0].Diametro);
            lecho = enCapa1 ? lecho.MasEnCapa1(g.Cantidad, g.Diametro) : lecho.MasEnCapa2(g.Cantidad, g.Diametro);
        }

        var sIzq = e.Superiores[p.K];
        var sDer = e.Superiores[p.K + 1];
        var iIzq = e.Inferiores[p.K];
        var iDer = e.Inferiores[p.K + 1];

        if (sIzq is not null && x <= sIzq.LargoDerecho + 1e-9 && sIzq.LargoDerecho > 0)
        {
            Sumar(ref sup, sIzq.Grupo, e.CorridaSuperior, p);
        }

        if (sDer is not null && x >= p.Ln - sDer.LargoIzquierdo - 1e-9 && sDer.LargoIzquierdo > 0)
        {
            Sumar(ref sup, sDer.Grupo, e.CorridaSuperior, p);
        }

        if (iIzq is not null && x <= iIzq.LargoDerecho + 1e-9 && iIzq.LargoDerecho > 0)
        {
            Sumar(ref inf, iIzq.Grupo, e.CorridaInferior, p);
        }

        if (iDer is not null && x >= p.Ln - iDer.LargoIzquierdo - 1e-9 && iDer.LargoIzquierdo > 0)
        {
            Sumar(ref inf, iDer.Grupo, e.CorridaInferior, p);
        }

        if (p.Centro is { } c && x >= c.Inicio - 1e-9 && x <= c.Fin + 1e-9)
        {
            Sumar(ref inf, c.Grupo, e.CorridaInferior, p);
        }

        return new ArmadoDeSeccion(sup, inf);
    }

    /// <summary>Los paños de un apoyo: (pieza, x del paño en la pieza, ¿es el paño izquierdo de la pieza?).</summary>
    private static IEnumerable<(Pieza p, double x, bool izquierdo)> Panos(Estado e, int j)
    {
        if (j >= 1)
        {
            var p = e.Piezas[j - 1];
            yield return (p, p.Ln, false);
        }

        if (j < e.Piezas.Count)
        {
            yield return (e.Piezas[j], 0, true);
        }
    }

    /// <summary>Diseña el bastón de un lecho en un apoyo: su grupo y sus longitudes a cada lado.</summary>
    private static BastonDeApoyo? DisenarBastonDeApoyo(Estado e, int j, Lecho lecho)
    {
        var v = e.V;

        if (v.Apoyos[j].Tipo == TipoDeApoyo.Libre)
        {
            return null;
        }

        var ductil = v.Ductilidad != Ductilidad.Baja;
        var panos = Panos(e, j).ToList();
        var corrida = lecho == Lecho.Superior ? e.CorridaSuperior : e.CorridaInferior;

        // El armado del paño sin bastón de este lecho en este apoyo.
        ArmadoDeSeccion Base((Pieza p, double x, bool izquierdo) l)
        {
            var a = ArmadoEn(e, l.p, l.x);
            var sinEste = lecho == Lecho.Superior ? QuitarBastonDeApoyo(e, l.p, l.x, Lecho.Superior, j) : QuitarBastonDeApoyo(e, l.p, l.x, Lecho.Inferior, j);
            return sinEste ?? a;
        }

        double Demanda((Pieza p, double x, bool izquierdo) l, ArmadoDeSeccion conBaston)
        {
            if (lecho == Lecho.Superior)
            {
                return l.p.MNegativo(l.x);
            }

            var mu = l.p.MPositivo(l.x);

            // En media y alta, MR⁺ ≥ 1/2 MR⁻ del mismo paño (7.3.4.1.2, 8.3.3.2).
            var nudo = l.izquierdo ? l.p.NudoIzquierdo : l.p.NudoDerecho;
            return ductil && nudo ? Math.Max(mu, 0.5 * l.p.Viga.Resistencia(conBaston, Lecho.Superior, l.p.ReservaSuperior).MR) : mu;
        }

        double Resiste((Pieza p, double x, bool izquierdo) l, ArmadoDeSeccion a) =>
            l.p.Viga.Resistencia(a, lecho, lecho == Lecho.Superior ? l.p.ReservaSuperior : l.p.ReservaInferior).MR;

        if (panos.All(l => Resiste(l, Base(l)) >= Demanda(l, Base(l)) - 1e-6))
        {
            return null;
        }

        // Candidatos: un grupo de un diámetro en la cama de bastones.
        var todos = DiametrosDeBastones(v);
        var anclan = todos.Where(x => CabeElDoblez(e, j, x)).ToList();
        var diametros = anclan.Count > 0 ? anclan : todos;
        (GrupoDeBarras g, double area)? mejor = null;
        (GrupoDeBarras g, double indice)? mayor = null;

        foreach (var diam in diametros)
        {
            var caben = panos.Min(l => ReglasDeVigas.BarrasQueCaben(l.p.Viga, diam));

            for (var n = 1; n <= caben; n++)
            {
                var g = new GrupoDeBarras(n, diam);
                var ok = true;
                var indice = double.PositiveInfinity;

                foreach (var l in panos)
                {
                    var a = ConGrupo(e, Base(l), lecho, g, l.p);
                    var mr = Resiste(l, a);
                    var mu = Demanda(l, a);
                    var res = l.p.Viga.Resistencia(a, lecho);
                    var asMax = ReglasDeVigas.AceroMaximo(l.p.Viga, a, lecho);
                    var dentro = a.De(lecho).Area <= asMax + 1e-9 && res.Et >= l.p.Viga.Acero.Ety + 0.003 - 1e-9;
                    ok &= mr >= mu - 1e-6 && dentro;
                    indice = Math.Min(indice, dentro ? (mu > 0 ? mr / mu : double.PositiveInfinity) : 0);
                }

                if (mayor is null || indice > mayor.Value.indice)
                {
                    mayor = (g, indice);
                }

                if (ok)
                {
                    if (mejor is null || g.Area < mejor.Value.area - 1e-9)
                    {
                        mejor = (g, g.Area);
                    }

                    break;
                }
            }
        }

        var grupo = mejor?.g ?? mayor?.g;

        if (grupo is null)
        {
            return null;
        }

        if (mejor is null)
        {
            e.Avisos.Add($"Apoyo {j + 1}, lecho {(lecho == Lecho.Superior ? "superior" : "inferior")}: ningún bastón de un diámetro "
                         + "permitido da la resistencia sin pasar el acero máximo; se propone el que más se acerca. Conviene "
                         + "aumentar la sección o f'c.");
        }

        var b = new BastonDeApoyo { Grupo = grupo };
        CalcularLargos(e, j, lecho, b);
        return b;
    }

    /// <summary>
    /// Las varillas para bastones: las permitidas o, si no se dieron, del #4 al #8. El #3 no se
    /// propone por omisión: como varilla de flexión más delgada fijaría la separación de estribos
    /// de la zona confinada en 6db = 5.7 cm (8.3.4.3).
    /// </summary>
    private static List<VarillaCorrugada> DiametrosDeBastones(VigaContinuaDeConcreto v) =>
        (v.DiametrosBastones ?? CatalogoVarillas.Longitudinales.Where(x => x.Octavos >= 4 && x.Octavos <= 8).ToList())
        .Where(x => x.Octavos >= 3 - 1e-9).OrderBy(x => x.AreaCm2).ToList();

    /// <summary>El armado del paño sin el bastón de ese lecho en el apoyo j (si lo tiene).</summary>
    private static ArmadoDeSeccion? QuitarBastonDeApoyo(Estado e, Pieza p, double x, Lecho lecho, int j)
    {
        var arreglo = lecho == Lecho.Superior ? e.Superiores : e.Inferiores;
        var guardado = arreglo[j];

        if (guardado is null)
        {
            return null;
        }

        arreglo[j] = null;
        var a = ArmadoEn(e, p, x);
        arreglo[j] = guardado;
        return a;
    }

    /// <summary>El armado con un grupo más en ese lecho (en la cama de bastones, o en la capa 1 si cabe y se pidió así).</summary>
    private static ArmadoDeSeccion ConGrupo(Estado e, ArmadoDeSeccion a, Lecho lecho, GrupoDeBarras g, Pieza p)
    {
        var l = a.De(lecho);
        var corrida = lecho == Lecho.Superior ? e.CorridaSuperior : e.CorridaInferior;
        var enCapa1 = !e.V.BastonesEnCama && l.BarrasEnCapa1 + g.Cantidad <=
            ReglasDeVigas.BarrasQueCaben(p.Viga, g.Diametro.DiametroCm >= corrida.DiametroMayor ? g.Diametro : corrida.Capa1[0].Diametro);
        var nuevo = enCapa1 ? l.MasEnCapa1(g.Cantidad, g.Diametro) : l.MasEnCapa2(g.Cantidad, g.Diametro);
        return lecho == Lecho.Superior ? a with { Superior = nuevo } : a with { Inferior = nuevo };
    }

    /// <summary>
    /// Las longitudes de un bastón de apoyo a cada lado, desde el paño (6.3.7.3.3, 6.3.7.3.4,
    /// 6.3.7.3.10.4 y 7.3.4.1.3), redondeadas a 5 cm.
    /// </summary>
    private static void CalcularLargos(Estado e, int j, Lecho lecho, BastonDeApoyo b)
    {
        var ancho = e.V.Apoyos[j].Ancho;
        var db = b.Grupo.Diametro.DiametroCm;
        var lados = new List<(bool izquierdo, double largo, string regla, double corte, double ext, bool necesita)>();
        var ld = 0.0;
        var extMax = 0.0;

        foreach (var (p, x, izquierdo) in Panos(e, j))
        {
            var viga = p.Viga;
            var reserva = lecho == Lecho.Superior ? p.ReservaSuperior : p.ReservaInferior;
            var conBaston = ConGrupo(e, QuitarBastonDeApoyo(e, p, x, lecho, j) ?? ArmadoEn(e, p, x), lecho, b.Grupo, p);
            var d = viga.PeralteEfectivo(conBaston, lecho);
            var ext = Math.Max(d, 12 * db);
            var ldLado = ReglasDeVigas.LongitudDeDesarrollo(viga, b.Grupo.Diametro, lecho);
            ld = Math.Max(ld, ldLado);
            extMax = Math.Max(extMax, ext);

            // La capacidad de lo que queda sin el bastón: las corridas solas.
            var capacidad = viga.Resistencia(new ArmadoDeSeccion(e.CorridaSuperior, e.CorridaInferior), lecho, reserva).MR;
            Func<double, double> demanda = lecho == Lecho.Superior ? p.MNegativo : p.MPositivo;
            var desde = izquierdo;
            double Hacia(double s) => desde ? s : p.Ln - s;

            // Lo que pide el paño: la demanda y, abajo en media y alta, la mitad del MR⁻ del paño.
            var nudo = izquierdo ? p.NudoIzquierdo : p.NudoDerecho;
            var pedido = lecho == Lecho.Inferior && e.V.Ductilidad != Ductilidad.Baja && nudo
                ? Math.Max(demanda(x), 0.5 * viga.Resistencia(conBaston, Lecho.Superior, p.ReservaSuperior).MR)
                : demanda(x);

            if (pedido <= capacidad + 1e-6)
            {
                lados.Add((izquierdo, 0, string.Empty, 0, ext, false));
                continue;
            }

            // Si lo pide solo la regla de 1/2 (la demanda no pasa a las corridas), el corte teórico es el paño.
            var corte = DistanciaDeCorte(p, s => demanda(Hacia(s)), capacidad);
            var candidatos = new List<(double largo, string regla)>
            {
                (corte + ext, ext > d ? "corte teórico más 12db (6.3.7.3.4)" : "corte teórico más d (6.3.7.3.4)"),
                (ldLado, e.V.Ductilidad == Ductilidad.Media ? "1.25 Ld desde el paño (6.3.7.3.3 y 7.3.4.1.3)" : "Ld desde el paño (6.3.7.3.3)")
            };

            // Al menos un tercio del negativo del paño pasa el punto de inflexión (6.3.7.3.10.4).
            if (lecho == Lecho.Superior && e.CorridaSuperior.Area < conBaston.Superior.Area / 3 - 1e-9)
            {
                var inflexion = DistanciaDeCorte(p, s => demanda(Hacia(s)), 0);
                candidatos.Add((inflexion + Math.Max(ext, p.Ln / 16), "punto de inflexión más el mayor de d, 12db y Ln/16 (6.3.7.3.10.4)"));
            }

            var gobierna = candidatos.MaxBy(c => c.largo);
            var largo = Math.Ceiling((gobierna.largo / Redondeo) - 1e-9) * Redondeo;
            var regla = gobierna.regla;

            if (largo >= p.Ln - DistanciaParaLlegar)
            {
                largo = p.Ln;
                regla += "; a menos de 30 cm del paño opuesto, llega a él";
            }

            lados.Add((izquierdo, largo, regla, corte, ext, true));
        }

        b.Ld = ld;

        foreach (var l in lados)
        {
            var largo = l.largo;
            var regla = l.regla;

            if (!l.necesita)
            {
                // El lado que no lo necesita: lo que le falte para desarrollarse más allá del otro
                // paño, Ld y el mayor de d y 12db medidos desde él, menos el ancho del apoyo.
                largo = Math.Max(0, Math.Ceiling(((Math.Max(ld, extMax) - ancho) / Redondeo) - 1e-9) * Redondeo);
                regla = "desarrollo más allá del paño del otro lado: Ld y el mayor de d y 12db, menos el ancho del apoyo (6.3.7.3.3 y 6.3.7.3.4)";
            }

            var pieza = l.izquierdo ? e.Piezas[j] : e.Piezas[j - 1];
            largo = Math.Min(largo, pieza.Ln);

            if (l.izquierdo)
            {
                // El paño izquierdo de la pieza es el lado derecho del apoyo.
                b.LargoDerecho = largo;
                b.GobiernaDerecho = regla;
                b.CorteDerecho = l.corte;
                b.ExtensionDerecha = l.ext;
            }
            else
            {
                b.LargoIzquierdo = largo;
                b.GobiernaIzquierdo = regla;
                b.CorteIzquierdo = l.corte;
                b.ExtensionIzquierda = l.ext;
            }
        }
    }

    /// <summary>
    /// Desde el paño (s = 0) hacia el centro, la primera distancia donde la demanda baja a la
    /// capacidad, cm: 0 si ya basta en el paño; Ln si no baja en todo el claro.
    /// </summary>
    private static double DistanciaDeCorte(Pieza p, Func<double, double> demanda, double capacidad)
    {
        var paso = 1.0;
        var previo = demanda(0);

        if (previo <= capacidad + 1e-9)
        {
            return 0;
        }

        for (var s = paso; s <= p.Ln + 1e-9; s += paso)
        {
            var actual = demanda(Math.Min(s, p.Ln));

            if (actual <= capacidad + 1e-9)
            {
                var t = previo > actual ? (previo - capacidad) / (previo - actual) : 1;
                return s - paso + (t * paso);
            }

            previo = actual;
        }

        return p.Ln;
    }

    /// <summary>El bastón inferior del centro del claro, si el positivo pasa lo que hay.</summary>
    private static BastonCentral? DisenarBastonCentral(Estado e, Pieza p)
    {
        var viga = p.Viga;
        var guardado = p.Centro;
        p.Centro = null;

        double Capacidad(double x) => viga.Resistencia(ArmadoEn(e, p, x), Lecho.Inferior, p.ReservaInferior).MR;

        // Las secciones donde el positivo no está cubierto.
        var faltan = p.Muestras().Where(x => p.MPositivo(x) > Capacidad(x) + 1e-6).ToList();

        if (faltan.Count == 0)
        {
            return null;
        }

        var xMax = faltan.MaxBy(p.MPositivo);
        var mu = p.MPositivo(xMax);
        var baseMax = ArmadoEn(e, p, xMax);
        var diametros = DiametrosDeBastones(e.V);
        GrupoDeBarras? elegido = null;
        GrupoDeBarras? mayor = null;
        var mayorMR = 0.0;

        foreach (var diam in diametros)
        {
            for (var n = 1; n <= ReglasDeVigas.BarrasQueCaben(viga, diam); n++)
            {
                var g = new GrupoDeBarras(n, diam);
                var a = ConGrupo(e, baseMax, Lecho.Inferior, g, p);
                var res = viga.Resistencia(a, Lecho.Inferior, p.ReservaInferior);
                var dentro = a.Inferior.Area <= ReglasDeVigas.AceroMaximo(viga, a, Lecho.Inferior) + 1e-9
                             && viga.Resistencia(a, Lecho.Inferior).Et >= viga.Acero.Ety + 0.003 - 1e-9;

                if (dentro && res.MR > mayorMR)
                {
                    mayorMR = res.MR;
                    mayor = g;
                }

                if (dentro && res.MR >= mu - 1e-6)
                {
                    if (elegido is null || g.Area < elegido.Area - 1e-9)
                    {
                        elegido = g;
                    }

                    break;
                }
            }
        }

        var grupo = elegido ?? mayor;

        if (grupo is null)
        {
            p.Centro = guardado;
            return null;
        }

        if (elegido is null)
        {
            e.Avisos.Add($"{p.Nombre}: ningún bastón inferior de un diámetro permitido da el momento positivo sin pasar el acero máximo.");
        }

        // Cortes teóricos a cada lado del máximo: donde lo que había vuelve a bastar.
        var xa = 0.0;

        for (var x = xMax; x >= 0; x -= 1.0)
        {
            if (p.MPositivo(x) <= Capacidad(x) + 1e-6)
            {
                xa = x;
                break;
            }
        }

        var xb = p.Ln;

        for (var x = xMax; x <= p.Ln; x += 1.0)
        {
            if (p.MPositivo(x) <= Capacidad(x) + 1e-6)
            {
                xb = x;
                break;
            }
        }

        var conBaston = ConGrupo(e, baseMax, Lecho.Inferior, grupo, p);
        var d = viga.PeralteEfectivo(conBaston, Lecho.Inferior);
        var db = grupo.Diametro.DiametroCm;
        var ext = Math.Max(d, 12 * db);
        var ld = ReglasDeVigas.LongitudDeDesarrollo(viga, grupo.Diametro, Lecho.Inferior);
        var ini = Math.Min(xa - ext, xMax - ld);
        var fin = Math.Max(xb + ext, xMax + ld);
        var gobierna = (xa - ext <= xMax - ld ? "corte teórico más " + (ext > d ? "12db" : "d") + " (6.3.7.3.4)" : "Ld a cada lado del máximo (6.3.7.3.3)");
        ini = Math.Floor((ini / Redondeo) + 1e-9) * Redondeo;
        fin = Math.Ceiling((fin / Redondeo) - 1e-9) * Redondeo;

        if (ini < DistanciaParaLlegar)
        {
            ini = 0;
        }

        if (fin > p.Ln - DistanciaParaLlegar)
        {
            fin = p.Ln;
        }

        p.Centro = guardado;
        return new BastonCentral { Grupo = grupo, Inicio = ini, Fin = fin, CorteIzquierdo = xa, Extension = ext, Ld = ld, Gobierna = gobierna };
    }

    // ------------------------------------------------------------------------------------
    //  Estribos, cortes en zona de tensión, revisiones y salida
    // ------------------------------------------------------------------------------------

    private static ArmadoDeVigaContinua Terminar(Estado e)
    {
        var v = e.V;
        var tramos = new List<TramoDetallado>();
        var cortantes = new List<ResultadoDeCortante>();

        // Los estribos no dependen de la piel; la piel sí de la separación de los estribos (6.3.7.5.2).
        foreach (var p in e.Piezas)
        {
            cortantes.Add(Estribos(e, p));
        }

        var pieles = e.Piezas.Select(p => Piel(e, p, cortantes[p.K])).ToList();

        // 6.3.7.3.6: los cortes en zona de tensión con Vu > 2VR/3 se llevan al momento nulo.
        AlargarCortesEnTension(e, cortantes);

        var revisionesDeViga = new ResultadoDeRevision();

        foreach (var p in e.Piezas)
        {
            tramos.Add(Revisar(e, p, cortantes[p.K], pieles[p.K]));
        }

        RevisarApoyos(e, revisionesDeViga);

        var r = new ArmadoDeVigaContinua
        {
            Superior = AlCorrido(Lecho.Superior, e.CorridaSuperior),
            Inferior = AlCorrido(Lecho.Inferior, e.CorridaInferior),
            Tramos = tramos
        };

        foreach (var t in tramos)
        {
            foreach (var rev in t.Revisiones)
            {
                r.Agregar(rev with { Concepto = $"{t.Nombre} · {rev.Concepto}" });
            }

            r.Avisos.AddRange(t.Avisos.Select(a => $"{t.Nombre}: {a}"));
        }

        foreach (var rev in revisionesDeViga.Revisiones)
        {
            r.Agregar(rev);
        }

        r.Avisos.AddRange(e.Avisos.Distinct());
        return r;
    }

    private static CorridoPropuesto AlCorrido(Lecho lecho, LechoDeBarras l)
    {
        var g = l.Capa1.Count > 0 ? l.Capa1[0] : new GrupoDeBarras(2, CatalogoVarillas.Numero(4));
        return CorridoPropuesto.De(lecho, g.Cantidad, g.Diametro);
    }

    /// <summary>
    /// Las varillas laterales por cara: con h &gt; 90 cm, a la separación de 13.6.2 (6.3.7.2.3); con
    /// torsión, a no más de 30 cm, con su parte de Al y de diámetro al menos 0.042s y del #3 (6.3.7.5).
    /// </summary>
    private static (int n, VarillaCorrugada? v) Piel(Estado e, Pieza p, ResultadoDeCortante estribos)
    {
        var viga = p.Viga;
        var alto = viga.H - (2 * viga.AlPanoDelEstribo) - ((e.CorridaSuperior.DiametroMayor + e.CorridaInferior.DiametroMayor) / 2);
        var n = 0;

        if (viga.H > 90.0)
        {
            var s = ReglasDeVigas.SeparacionPorAgrietamiento(2.0 / 3.0 * viga.Acero.Fy, viga.AlPanoDelEstribo);
            n = Math.Max(n, (int)Math.Ceiling((alto / s) - 1e-9) - 1);
        }

        var dbMinimo = CatalogoVarillas.Numero(3).DiametroCm;

        if (p.AlLateral > 0)
        {
            n = Math.Max(n, (int)Math.Ceiling((alto / 30.0) - 1e-9) - 1);
            var sMax = Math.Max(estribos.SeparacionIzquierda, Math.Max(estribos.SeparacionCentro, estribos.SeparacionDerecha));
            dbMinimo = Math.Max(dbMinimo, 0.042 * sMax);
        }

        if (n <= 0 && p.AlLateral <= 0)
        {
            return (0, null);
        }

        // La varilla más delgada que cumple el diámetro mínimo y cubre la parte lateral de Al sin
        // más de dos varillas sobre las que pide la separación.
        var nBase = Math.Max(n, 1);

        foreach (var v in new[] { 3.0, 4.0, 5.0, 6.0 }.Select(CatalogoVarillas.Numero).Where(v => v.DiametroCm >= dbMinimo - 1e-9))
        {
            var m = Math.Max(nBase, (int)Math.Ceiling((p.AlLateral / v.AreaCm2) - 1e-9));

            if (m <= nBase + 2 || v.Octavos >= 6)
            {
                return (m, v);
            }
        }

        var seis = CatalogoVarillas.Numero(6);
        return (Math.Max(nBase, (int)Math.Ceiling((p.AlLateral / seis.AreaCm2) - 1e-9)), seis);
    }

    private static ResultadoDeCortante Estribos(Estado e, Pieza p)
    {
        var izq = ArmadoEn(e, p, 0);
        var der = ArmadoEn(e, p, p.Ln);
        var centro = ArmadoEn(e, p, p.XMaximoPositivo);
        var cortantes = p.Estaciones.Select(s => new CortanteEnEstacion(s.X, Math.Max(Math.Abs(s.VuMaximo), Math.Abs(s.VuMinimo)))).ToList();
        TorsionEnTramo? torsion = null;

        if (p.TorsionExtremos is { } te && p.TorsionCentro is { } tc && (!te.Despreciable || !tc.Despreciable))
        {
            torsion = new TorsionEnTramo(te.TuAnalisis, tc.TuAnalisis, p.Datos.Torsion);
        }

        return CortanteDeVigas.Disenar(new TramoACortante(
            p.Viga, p.Ln, izq, der, cortantes, p.Datos.CortanteGravitacionalIzquierdo, p.Datos.CortanteGravitacionalDerecho,
            centro, p.Datos.CargaAxial, e.V.DiametrosEstribos, e.V.PasoDeSeparacion, p.NudoIzquierdo, p.NudoDerecho, torsion));
    }

    private static ArmadoDeSeccion ConPiel(ArmadoDeSeccion a, (int n, VarillaCorrugada? v) piel) =>
        piel.n > 0 ? a with { PielPorCara = piel.n, Piel = piel.v } : a;

    /// <summary>
    /// 6.3.7.3.6: un bastón que termina donde su lecho sigue a tensión necesita Vu ≤ 2VR/3 en el
    /// corte; si no, se alarga hasta el punto de momento nulo (o hasta el paño opuesto).
    /// </summary>
    private static void AlargarCortesEnTension(Estado e, IReadOnlyList<ResultadoDeCortante> cortantes)
    {
        foreach (var lecho in new[] { Lecho.Superior, Lecho.Inferior })
        {
            var arreglo = lecho == Lecho.Superior ? e.Superiores : e.Inferiores;

            for (var j = 0; j < arreglo.Length; j++)
            {
                if (arreglo[j] is not { } b)
                {
                    continue;
                }

                foreach (var (p, x, izquierdo) in Panos(e, j))
                {
                    var largo = izquierdo ? b.LargoDerecho : b.LargoIzquierdo;

                    if (largo <= 0 || largo >= p.Ln - 1e-9)
                    {
                        continue;
                    }

                    var c = cortantes[p.K];
                    var punta = izquierdo ? largo : p.Ln - largo;
                    Func<double, double> m = lecho == Lecho.Superior ? p.MNegativo : p.MPositivo;

                    if (m(punta) <= 1e-6 || c.CortanteEn(punta) <= (2.0 / 3.0 * c.ResistenciaEn(punta)) + 1e-6)
                    {
                        continue;
                    }

                    // Hasta el punto de momento nulo desde la punta, hacia el otro paño.
                    double Desde(double s) => izquierdo ? s : p.Ln - s;
                    var nulo = DistanciaDeCorte(p, s => m(Desde(s)), 0);
                    var nuevo = Math.Ceiling((Math.Max(nulo, largo) / Redondeo) - 1e-9) * Redondeo;
                    nuevo = nuevo >= p.Ln - DistanciaParaLlegar ? p.Ln : nuevo;
                    var regla = "hasta el momento nulo: el corte quedaba en zona de tensión con Vu > 2VR/3 (6.3.7.3.6)";

                    if (izquierdo)
                    {
                        b.LargoDerecho = nuevo;
                        b.GobiernaDerecho = regla;
                    }
                    else
                    {
                        b.LargoIzquierdo = nuevo;
                        b.GobiernaIzquierdo = regla;
                    }
                }
            }
        }

        foreach (var p in e.Piezas)
        {
            if (p.Centro is not { } c)
            {
                continue;
            }

            var cort = cortantes[p.K];

            foreach (var izquierdo in new[] { true, false })
            {
                var punta = izquierdo ? c.Inicio : c.Fin;

                if (punta <= 1e-9 || punta >= p.Ln - 1e-9 || p.MPositivo(punta) <= 1e-6
                    || cort.CortanteEn(punta) <= (2.0 / 3.0 * cort.ResistenciaEn(punta)) + 1e-6)
                {
                    continue;
                }

                var regla = "; hasta el momento nulo por 6.3.7.3.6";

                if (izquierdo)
                {
                    var x = punta;

                    while (x > 0 && p.MPositivo(x) > 1e-6)
                    {
                        x -= 1.0;
                    }

                    c.Inicio = x < DistanciaParaLlegar ? 0 : Math.Floor((Math.Max(0, x) / Redondeo) + 1e-9) * Redondeo;
                }
                else
                {
                    var x = punta;

                    while (x < p.Ln && p.MPositivo(x) > 1e-6)
                    {
                        x += 1.0;
                    }

                    c.Fin = x > p.Ln - DistanciaParaLlegar ? p.Ln : Math.Ceiling((Math.Min(p.Ln, x) / Redondeo) - 1e-9) * Redondeo;
                }

                c.Gobierna += regla;
            }
        }
    }

    private static TramoDetallado Revisar(Estado e, Pieza p, ResultadoDeCortante cortante, (int n, VarillaCorrugada? v) piel)
    {
        var viga = p.Viga;
        var v = e.V;
        var izq = ConPiel(ArmadoEn(e, p, 0), piel);
        var der = ConPiel(ArmadoEn(e, p, p.Ln), piel);
        var cen = ConPiel(ArmadoEn(e, p, p.XMaximoPositivo), piel);
        var corridas = ConPiel(new ArmadoDeSeccion(e.CorridaSuperior, e.CorridaInferior), piel);
        var columnas = new[] { p.ApoyoIzquierdo, p.ApoyoDerecho }.Where(a => a.EsNudo && a.AnchoNormal > 0).Select(a => a.AnchoNormal).ToList();

        var flexion = TramosDeVigas.Revisar(new TramoParaRevisar(
            viga, p.Ln,
            new SeccionDeTramo("Paño izquierdo", izq, p.MPositivo(0), p.MNegativo(0)),
            new SeccionDeTramo("Sección de momento positivo máximo", cen, p.MPositivo(p.XMaximoPositivo), p.MNegativo(p.XMaximoPositivo)),
            new SeccionDeTramo("Paño derecho", der, p.MPositivo(p.Ln), p.MNegativo(p.Ln)),
            corridas, p.NudoIzquierdo, p.NudoDerecho, p.ContinuoIzquierdo, p.ContinuoDerecho,
            columnas.Count > 0 ? columnas.Min() : 0, 0, 0, v.EsPerimetral, p.ReservaSuperior, p.ReservaInferior));

        var r = new TramoDetallado
        {
            Indice = p.K,
            Nombre = p.Nombre,
            ClaroLibre = p.Ln,
            Superior = AlCorrido(Lecho.Superior, e.CorridaSuperior),
            Inferior = AlCorrido(Lecho.Inferior, e.CorridaInferior),
            PielPorCara = piel.n,
            Piel = piel.v,
            BastonesDeLaPieza = BastonesParaCadLink(e, p),
            Cortes = Cortes(e, p),
            Cortante = cortante,
            RevisionDeFlexion = flexion,
            PanoIzquierdo = izq,
            Centro = cen,
            PanoDerecho = der
        };

        foreach (var rev in flexion.Revisiones.Concat(cortante.Revisiones))
        {
            r.Agregar(rev);
        }

        r.Avisos.AddRange(flexion.Avisos);
        r.Avisos.AddRange(cortante.Avisos);

        // Alcance: estas reglas son de miembros a flexión con Pu < f'c·Ag/10 (6.3.1.1 y 8.3.1.1; media
        // aplica 6.3 por 7.3.1). Con más compresión el tramo se diseña como columna.
        if (p.Datos.CargaAxial > 0)
        {
            r.Agregar(Revision.Maximo("Carga axial de un miembro a flexión", ReglasDeVigas.Inciso(v.Ductilidad == Ductilidad.Alta ? "8.3.1.1" : "6.3.1.1"),
                p.Datos.CargaAxial, v.Concreto.Fc * viga.AreaBruta / 10, "kg", "Pu < f'c·Ag/10; con más carga axial se diseña como columna"));
        }

        // El diagrama resistente contra el de diseño a lo largo del claro (6.2.3.1.1.a).
        foreach (var lecho in new[] { Lecho.Superior, Lecho.Inferior })
        {
            Func<double, double> m = lecho == Lecho.Superior ? p.MNegativo : p.MPositivo;
            var reserva = lecho == Lecho.Superior ? p.ReservaSuperior : p.ReservaInferior;
            var peor = p.Muestras().Where(x => (int)x % 5 == 0 || p.Estaciones.Any(s => Math.Abs(s.X - x) < 1e-9))
                .Select(x => (x, mu: m(x), mr: viga.Resistencia(ArmadoEn(e, p, x), lecho, reserva).MR))
                .MaxBy(q => q.mr > 0 ? q.mu / q.mr : q.mu > 0 ? double.PositiveInfinity : 0);
            r.Agregar(Revision.Resistencia($"Momento {(lecho == Lecho.Superior ? "negativo" : "positivo")} a lo largo del claro",
                ReglasDeVigas.Inciso("5.2.1.1.1 y 6.2.3.1.1.a"), peor.mu, peor.mr, "kg-cm",
                $"la sección más exigida está a {peor.x:0} cm del paño izquierdo, con {ArmadoEn(e, p, peor.x).De(lecho)}"));
        }

        // Los cortes que quedan en zona de tensión: Vu ≤ 2VR/3 (6.3.7.3.6.a).
        foreach (var c in Cortes(e, p))
        {
            foreach (var punta in new[] { c.Inicio, c.Fin })
            {
                if (punta <= 1e-9 || punta >= p.Ln - 1e-9)
                {
                    continue;
                }

                var m = c.Lecho == Lecho.Superior ? p.MNegativo(punta) : p.MPositivo(punta);

                if (m <= 1e-6)
                {
                    continue;
                }

                r.Agregar(Revision.Maximo($"Corte del bastón {c.Lugar} {(c.Lecho == Lecho.Superior ? "superior" : "inferior")} en zona de tensión",
                    ReglasDeVigas.Inciso("6.3.7.3.6.a"), cortante.CortanteEn(punta), 2.0 / 3.0 * cortante.ResistenciaEn(punta), "kg",
                    $"a {punta:0} cm del paño izquierdo: Vu ≤ 2VR/3"));
            }
        }

        // Torsión: el acero longitudinal apartado y el diámetro de las barras.
        foreach (var tor in new[] { p.TorsionExtremos, p.TorsionCentro })
        {
            if (tor is not { Despreciable: false })
            {
                continue;
            }

            var al = (2 * p.ReservaSuperior) + (piel.v is { } pv ? 2 * piel.n * pv.AreaCm2 : 0);
            var dbMenor = new[] { e.CorridaSuperior.DiametroMenor, e.CorridaInferior.DiametroMenor, piel.v?.DiametroCm ?? 99 }.Min();
            var s = Math.Max(cortante.SeparacionIzquierda, Math.Max(cortante.SeparacionCentro, cortante.SeparacionDerecha));
            var zona = tor == p.TorsionExtremos ? "Torsión en los extremos" : "Torsión en el centro";
            var copia = new ResultadoDeTorsion
            {
                AtSobreS = tor.AtSobreS,
                AlCalculado = tor.AlCalculado,
                AlMinimo = tor.AlMinimo,
                Despreciable = false
            };
            TorsionDeVigas.RevisarLongitudinal(copia, al, dbMenor, s, zona);

            foreach (var rev in copia.Revisiones)
            {
                r.Agregar(rev);
            }
        }

        // Zonas protegidas (7.3.2.3, 8.3.1.2).
        if (v.Ductilidad != Ductilidad.Baja)
        {
            var q = v.Ductilidad == Ductilidad.Alta ? 4 : 3;
            r.Avisos.Add($"Zonas protegidas de 2h = {2 * viga.H:0} cm desde cada paño de columna: en los planos, «Zona protegida – no "
                         + $"perforar ni alterar. Q={q}» ({(q == 4 ? "8.3.1.2" : "7.3.2.3")}).");
        }

        return r;
    }

    /// <summary>Los anclajes con doblez en los apoyos extremos y el ancho de los nudos interiores en alta.</summary>
    private static void RevisarApoyos(Estado e, ResultadoDeRevision r)
    {
        var v = e.V;
        var n = v.Tramos.Count;

        for (var j = 0; j <= n; j++)
        {
            var apoyo = v.Apoyos[j];

            if (apoyo.Tipo == TipoDeApoyo.Libre)
            {
                continue;
            }

            var extremo = j == 0 || j == n;
            var pieza = e.Piezas[Math.Min(j, n - 1)];
            var viga = pieza.Viga;
            var barras = new List<VarillaCorrugada>();
            barras.AddRange(e.CorridaSuperior.Todas.Select(g => g.Diametro));
            barras.AddRange(e.CorridaInferior.Todas.Select(g => g.Diametro));

            if (e.Superiores[j] is { } bs)
            {
                barras.Add(bs.Grupo.Diametro);
            }

            if (e.Inferiores[j] is { } bi)
            {
                barras.Add(bi.Grupo.Diametro);
            }

            if (extremo)
            {
                // Anclaje con doblez a 90° dentro del apoyo extremo.
                var desdeNucleo = ReglasDeVigas.AnclajeDesdeElNucleo(v.Ductilidad);
                var disponible = apoyo.Ancho - RecubrimientoDelDoblez - (desdeNucleo ? apoyo.Recubrimiento : 0);
                var mayor = barras.MaxBy(b => ReglasDeVigas.LongitudConGancho(viga, b))!;
                var inciso = v.Ductilidad switch { Ductilidad.Alta => "8.5.6.1", Ductilidad.Media => "14.4.3.1 y 7.3.4.1.3", _ => "14.4.3.1" };
                r.Agregar(Revision.Maximo($"Apoyo {j + 1}: anclaje con doblez de las varillas que terminan en él", ReglasDeVigas.Inciso(inciso),
                    ReglasDeVigas.LongitudConGancho(viga, mayor), disponible, "cm",
                    $"varilla {mayor.Nombre}; se mide desde el {(desdeNucleo ? "paño del núcleo" : "paño")} del apoyo hasta 5 cm de su cara opuesta"));
            }
            else if (v.Ductilidad == Ductilidad.Alta && apoyo.EsNudo)
            {
                var k = v.Acero.Grado <= 42 ? 20 : v.Acero.Grado <= 56 ? 26 : 32;
                var db = barras.Max(b => b.DiametroCm);
                var h = Math.Max(e.Piezas[j - 1].Viga.H, e.Piezas[j].Viga.H);
                r.Agregar(Revision.Minimo($"Apoyo {j + 1}: peralte del nudo paralelo a las varillas que lo cruzan", ReglasDeVigas.Inciso("8.5.2.5"),
                    apoyo.Ancho, Math.Max(k * db, h / 2), "cm", $"el mayor de {k}db = {k * db:0.0} cm y h/2 de la viga = {h / 2:0.0} cm"));
            }
        }
    }

    /// <summary>Los bastones de una pieza en el formato de CadLink.</summary>
    private static IReadOnlyList<BastonPropuesto> BastonesParaCadLink(Estado e, Pieza p)
    {
        var lista = new List<BastonPropuesto>();

        foreach (var lecho in new[] { Lecho.Superior, Lecho.Inferior })
        {
            var arreglo = lecho == Lecho.Superior ? e.Superiores : e.Inferiores;
            var izq = arreglo[p.K] is { LargoDerecho: > 0 } bi ? (bi.Grupo, bi.LargoDerecho) : ((GrupoDeBarras, double)?)null;
            var der = arreglo[p.K + 1] is { LargoIzquierdo: > 0 } bd ? (bd.Grupo, bd.LargoIzquierdo) : ((GrupoDeBarras, double)?)null;

            if (izq is { } a && der is { } b && a.Item1 == b.Item1)
            {
                var largo = Math.Max(a.Item2, b.Item2);

                if (largo >= p.Ln - 1e-9 || a.Item2 + b.Item2 >= p.Ln - 1e-9)
                {
                    lista.Add(new BastonPropuesto(lecho, UbicacionDeBaston.Centro, a.Item1.Cantidad, a.Item1.Diametro, Metros(p.Ln)));
                }
                else
                {
                    lista.Add(new BastonPropuesto(lecho, UbicacionDeBaston.AmbosExtremos, a.Item1.Cantidad, a.Item1.Diametro, Metros(largo)));
                }

                continue;
            }

            foreach (var (q, ubic) in new[] { (izq, UbicacionDeBaston.ExtremoIzquierdo), (der, UbicacionDeBaston.ExtremoDerecho) })
            {
                if (q is { } x)
                {
                    lista.Add(x.Item2 >= p.Ln - 1e-9
                        ? new BastonPropuesto(lecho, UbicacionDeBaston.Centro, x.Item1.Cantidad, x.Item1.Diametro, Metros(p.Ln))
                        : new BastonPropuesto(lecho, ubic, x.Item1.Cantidad, x.Item1.Diametro, Metros(x.Item2)));
                }
            }
        }

        if (p.Centro is { } c)
        {
            // CadLink centra el bastón en la pieza: su largo cubre el lado más lejano del centro.
            var mitad = Math.Max((p.Ln / 2) - c.Inicio, c.Fin - (p.Ln / 2));
            lista.Add(new BastonPropuesto(Lecho.Inferior, UbicacionDeBaston.Centro, c.Grupo.Cantidad, c.Grupo.Diametro,
                Metros(Math.Min(p.Ln, Math.Ceiling((2 * mitad / Redondeo) - 1e-9) * Redondeo))));
        }

        return lista;
    }

    private static double Metros(double cm) => Math.Round(cm / 100, 2);

    /// <summary>
    /// El largo de la varilla de un bastón de apoyo, cm: en un apoyo interior, lo que entra a cada
    /// tramo más el ancho del apoyo; en uno extremo, lo que entra al tramo, lo que entra al apoyo
    /// hasta 5 cm de su cara opuesta y el tramo recto de 12db del doblez a 90° (tabla 14.3.1).
    /// </summary>
    private static double LongitudFisica(Estado e, int j, BastonDeApoyo b)
    {
        var apoyo = e.V.Apoyos[j];
        var interior = j > 0 && j < e.V.Tramos.Count;
        return interior
            ? b.LargoIzquierdo + apoyo.Ancho + b.LargoDerecho
            : b.LargoIzquierdo + b.LargoDerecho + (apoyo.Ancho - RecubrimientoDelDoblez)
              + DoblecesYSeparaciones.Longitudinal(b.Grupo.Diametro, 90).TramoRecto;
    }

    /// <summary>El detalle de los cortes de una pieza, para la memoria.</summary>
    private static IReadOnlyList<CorteDeBaston> Cortes(Estado e, Pieza p)
    {
        var lista = new List<CorteDeBaston>();

        foreach (var lecho in new[] { Lecho.Superior, Lecho.Inferior })
        {
            var arreglo = lecho == Lecho.Superior ? e.Superiores : e.Inferiores;

            if (arreglo[p.K] is { LargoDerecho: > 0 } bi)
            {
                var fisica = LongitudFisica(e, p.K, bi);
                lista.Add(new CorteDeBaston(lecho, "extremo izquierdo", bi.Grupo.Cantidad, bi.Grupo.Diametro, 0, bi.LargoDerecho, bi.CorteDerecho,
                    bi.ExtensionDerecha, bi.Ld, bi.GobiernaDerecho, fisica));
            }

            if (arreglo[p.K + 1] is { LargoIzquierdo: > 0 } bd)
            {
                var fisica = LongitudFisica(e, p.K + 1, bd);
                lista.Add(new CorteDeBaston(lecho, "extremo derecho", bd.Grupo.Cantidad, bd.Grupo.Diametro, p.Ln - bd.LargoIzquierdo, p.Ln,
                    bd.CorteIzquierdo, bd.ExtensionIzquierda, bd.Ld, bd.GobiernaIzquierdo, fisica));
            }
        }

        if (p.Centro is { } c)
        {
            lista.Add(new CorteDeBaston(Lecho.Inferior, "centro", c.Grupo.Cantidad, c.Grupo.Diametro, c.Inicio, c.Fin, c.CorteIzquierdo,
                c.Extension, c.Ld, c.Gobierna, c.Fin - c.Inicio));
        }

        return lista;
    }
}
