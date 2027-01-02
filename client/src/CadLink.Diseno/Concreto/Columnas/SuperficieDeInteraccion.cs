namespace CadLink.Diseno.Concreto.Columnas;

// ============================================================================
//  LA SUPERFICIE DE INTERACCIÓN P–Mx–My (NTC-Concreto 2023, 3.6, 3.8.2, 5.3 y 5.4)
//
//  Se arma con meridianos: para cada inclinación θ del eje neutro (cada 5° por omisión) se recorre
//  la profundidad c desde la compresión pura hasta la tensión pura con los estados de
//  SeccionArmada. Cada punto se guarda tres veces:
//    - NOMINAL: fy y FR = 1 (para ΣMnc de columna fuerte–viga débil, 6.4.2.2, 7.4.2.2, 8.4.3);
//    - DE DISEÑO: FR por punto según su εt (tabla 3.8.2.2) con el tope de 3.8.2.3 si la sección es
//      asimétrica, y el tope de compresión de la norma;
//    - PROBABLE: 1.25fy y FR = 1 (8.2.4; para el cortante por capacidad de 8.4.6.1.1).
//
//  EL TOPE DE COMPRESIÓN. La NTC 2023 no tiene el Pn,máx = 0.80P0 del ACI para columnas (el 0.8 solo
//  aparece en pilas y pilotes, ec. 9.7.3.1.b): lo que limita la compresión es la excentricidad
//  mínima de 5.3.2.1, el mayor de 0.05h y 2 cm en la dirección de la flexión. Aquí se convierte en
//  un tope plano de la superficie de diseño: PR,máx es la menor de las cuatro resistencias con la
//  excentricidad mínima en +x, −x, +y y −y (flexión uniaxial). Por encima, los puntos se bajan a
//  PR,máx conservando su momento, como el corte horizontal del ACI. Así una carga casi axial se
//  revisa como la norma pide (con e ≥ emín en cada dirección) y la relación D/C no depende de que
//  el usuario agregue el momento mínimo.
//
//  LA REVISIÓN (5.3.1 y 5.4.1.1). Con las hipótesis de 3.6: la relación demanda/capacidad radial,
//  el rayo del origen al punto (Pu, Mux, Muy) hasta la superficie de diseño. Para secciones
//  rectangulares también la fórmula de Bresler de 5.4.1.2 (ec. 5.4.1.2.a; 5.4.1.2.b si PR/PR0 < 0.1).
//
//  LOS DIAGRAMAS UNIAXIALES se obtienen cortando la superficie con el plano My = 0 (P–Mx) o
//  Mx = 0 (P–My), no con el meridiano θ = 90° o 0°: en una T o una L el eje neutro paralelo a un
//  lado da también momento en la otra dirección, y el diagrama «por eje neutro» no es uniaxial.
//
//  Del original no se conservaron el φ de la E.060 9.3.2.2 ni el 0.80P0 del ACI.
//
//  Adaptado de motor/columnas/interaccion.py (MotorInteraccion: curva, contorno,
//  momento_capacidad, dc_superficie, diagrama_eje_momento) y motor/columnas/flexocompresion.py
//  (_dc_bresler) de STRUCTURAL DESIGN (© 2026 Luis Maldonado de la Torre, licencia MIT; ver
//  AGRADECIMIENTOS.md). Las ecuaciones son las de la NTC-Concreto 2023.
// ============================================================================

/// <summary>Qué resistencia: nominal, de diseño (con FR) o probable (1.25fy).</summary>
public enum TipoDeResistencia
{
    /// <summary>fy y FR = 1.</summary>
    Nominal,

    /// <summary>FR de la tabla 3.8.2.2 (con 3.8.2.3) y el tope de compresión de 5.3.2.</summary>
    Diseno,

    /// <summary>1.25fy y FR = 1 (8.2.4).</summary>
    Probable
}

/// <summary>Un par de momentos (Mx, My), kg-cm.</summary>
/// <param name="Mx">Alrededor de x, kg-cm.</param>
/// <param name="My">Alrededor de y, kg-cm.</param>
public readonly record struct MomentosXY(double Mx, double My);

/// <summary>Un punto de un meridiano de la superficie: el mismo eje neutro con sus tres resistencias.</summary>
/// <param name="C">Profundidad del eje neutro, cm (infinito en compresión pura).</param>
/// <param name="Et">εt, positiva en tensión.</param>
/// <param name="FR">El FR del punto (tabla 3.8.2.2 y, si aplica, 3.8.2.3).</param>
/// <param name="Pn">Carga axial nominal, kg.</param>
/// <param name="Mnx">Momento nominal Mx, kg-cm.</param>
/// <param name="Mny">Momento nominal My, kg-cm.</param>
/// <param name="PR">Carga axial de diseño FR·Pn, con el tope de compresión, kg.</param>
/// <param name="MRx">FR·Mnx, kg-cm.</param>
/// <param name="MRy">FR·Mny, kg-cm.</param>
/// <param name="Ppr">Carga axial probable (1.25fy), kg.</param>
/// <param name="Mprx">Momento probable Mx, kg-cm.</param>
/// <param name="Mpry">Momento probable My, kg-cm.</param>
public sealed record PuntoDeInteraccion(
    double C, double Et, double FR, double Pn, double Mnx, double Mny, double PR, double MRx, double MRy,
    double Ppr, double Mprx, double Mpry);

/// <summary>Un meridiano de la superficie: los puntos de una inclinación del eje neutro, de compresión a tensión.</summary>
public sealed class MeridianoDeInteraccion
{
    internal MeridianoDeInteraccion(double theta, double pnBalanceada, IReadOnlyList<PuntoDeInteraccion> puntos)
    {
        Theta = theta;
        PnBalanceada = pnBalanceada;
        Puntos = puntos;
    }

    /// <summary>Inclinación del eje neutro: ángulo de la dirección hacia la fibra más comprimida, rad.</summary>
    public double Theta { get; }

    /// <summary>θ en grados.</summary>
    public double ThetaGrados => Theta * 180 / Math.PI;

    /// <summary>Pn del punto balanceado (εt = εty) de esta inclinación, kg.</summary>
    public double PnBalanceada { get; }

    /// <summary>Los puntos, de la compresión pura a la tensión pura.</summary>
    public IReadOnlyList<PuntoDeInteraccion> Puntos { get; }
}

/// <summary>Un renglón de un diagrama uniaxial: la carga axial y los dos momentos que resiste con ella.</summary>
/// <param name="P">Carga axial, kg.</param>
/// <param name="MPositivo">El mayor momento (con signo) del corte en esa P, kg-cm.</param>
/// <param name="MNegativo">El menor momento (con signo; negativo en secciones normales), kg-cm.</param>
public sealed record PuntoDelDiagrama(double P, double MPositivo, double MNegativo);

/// <summary>La revisión biaxial aproximada de 5.4.1.2 (Bresler).</summary>
/// <param name="PRx">Resistencia de diseño con la excentricidad ex = |Muy|/Pu, kg.</param>
/// <param name="PRy">Resistencia de diseño con ey = |Mux|/Pu, kg.</param>
/// <param name="PR0">Resistencia de diseño sin excentricidad, FR·P0, kg.</param>
/// <param name="PR">La de la ec. 5.4.1.2.a, kg.</param>
/// <param name="MRx">Momento resistente de diseño en x con Pu, kg-cm (para la ec. 5.4.1.2.b).</param>
/// <param name="MRy">Momento resistente de diseño en y con Pu, kg-cm.</param>
/// <param name="Relacion">Demanda/capacidad: Pu/PR, o Mux/MRx + Muy/MRy si PR/PR0 &lt; 0.1.</param>
/// <param name="Ecuacion">Cuál se usó.</param>
public sealed record ResultadoBresler(
    double PRx, double PRy, double PR0, double PR, double MRx, double MRy, double Relacion, string Ecuacion);

/// <summary>
/// La superficie de interacción de una sección armada, con sus revisiones: la relación
/// demanda/capacidad, los diagramas uniaxiales y los momentos para columna fuerte–viga débil y
/// cortante por capacidad.
/// </summary>
public sealed class SuperficieDeInteraccion
{
    private readonly Terna[][] _nominal;
    private readonly Terna[][] _diseno;
    private readonly Terna[][] _probable;

    /// <summary>Arma la superficie.</summary>
    /// <param name="seccion">La sección armada.</param>
    /// <param name="meridianos">Cuántas inclinaciones del eje neutro, repartidas en la vuelta (72: cada 5°; mínimo 8).</param>
    public SuperficieDeInteraccion(SeccionArmada seccion, int meridianos = 72)
    {
        Seccion = seccion;
        var n = Math.Max(8, meridianos);
        var eu = MaterialConcreto.DeformacionUltima;
        var ety = seccion.Acero.Ety;
        var muestras = MuestrasDeEt(ety);

        _nominal = new Terna[n][];
        _probable = new Terna[n][];
        var sinTope = new Terna[n][];
        var estadosPorMeridiano = new List<EstadoDeLaSeccion>[n];
        var frPorMeridiano = new double[n][];
        var pnb = new double[n];

        for (var k = 0; k < n; k++)
        {
            var theta = 2 * Math.PI * k / n;
            var dt = seccion.ProfundidadDelAceroExtremo(theta);
            var peralte = seccion.Forma.Peralte(Math.Cos(theta), Math.Sin(theta));
            var profundidades = muestras.Select(e => eu * dt / (eu + e)).Append(peralte / seccion.Concreto.Beta1)
                .Where(c => c > 0 && double.IsFinite(c)).OrderByDescending(c => c).ToList();
            var unicas = new List<double>();

            foreach (var c in profundidades)
            {
                if (unicas.Count == 0 || unicas[^1] - c > 1e-9 * unicas[^1])
                {
                    unicas.Add(c);
                }
            }

            var estados = new List<EstadoDeLaSeccion>(unicas.Count + 2) { seccion.CompresionPura(1.0, theta) };
            estados.AddRange(unicas.Select(c => seccion.Estado(theta, c)));
            estados.Add(seccion.TensionPura(1.0, theta));

            var probables = new List<EstadoDeLaSeccion>(unicas.Count + 2) { seccion.CompresionPura(SeccionArmada.FactorProbable, theta) };
            probables.AddRange(unicas.Select(c => seccion.Estado(theta, c, SeccionArmada.FactorProbable)));
            probables.Add(seccion.TensionPura(SeccionArmada.FactorProbable, theta));

            pnb[k] = seccion.PnBalanceada(theta);
            var fr = estados.Select(e => FactorDelPunto(e, pnb[k])).ToArray();

            estadosPorMeridiano[k] = estados;
            frPorMeridiano[k] = fr;
            _nominal[k] = estados.Select(e => new Terna(e.P, e.Mx, e.My)).ToArray();
            _probable[k] = probables.Select(e => new Terna(e.P, e.Mx, e.My)).ToArray();
            sinTope[k] = estados.Select((e, i) => new Terna(fr[i] * e.P, fr[i] * e.Mx, fr[i] * e.My)).ToArray();
        }

        // El tope de compresión con la excentricidad mínima de 5.3.2.1 en las cuatro direcciones.
        var arribaSinTope = sinTope.Max(m => m.Max(t => t.P));
        var abajo = FactoresDeResistencia.ControladaPorTension * seccion.PTension;
        var ex = seccion.ExcentricidadMinima(EjeDeFlexion.Y);
        var ey = seccion.ExcentricidadMinima(EjeDeFlexion.X);
        ExcentricidadMinimaX = ex;
        ExcentricidadMinimaY = ey;

        double ConExcentricidad(double mx, double my)
        {
            var dc = Relacion(sinTope, arribaSinTope, abajo, 1.0, mx, my);
            return dc > 0 && double.IsFinite(dc) ? 1.0 / dc : 0.0;
        }

        PRMaxima = Math.Min(Math.Min(ConExcentricidad(ey, 0), ConExcentricidad(-ey, 0)),
            Math.Min(ConExcentricidad(0, ex), ConExcentricidad(0, -ex)));

        _diseno = sinTope.Select(m => m.Select(t => t with { P = Math.Min(t.P, PRMaxima) }).ToArray()).ToArray();

        var lista = new List<MeridianoDeInteraccion>(n);

        for (var k = 0; k < n; k++)
        {
            var puntos = new List<PuntoDeInteraccion>(_nominal[k].Length);

            for (var i = 0; i < _nominal[k].Length; i++)
            {
                var e = estadosPorMeridiano[k][i];
                puntos.Add(new PuntoDeInteraccion(e.C, e.Et, frPorMeridiano[k][i], e.P, e.Mx, e.My,
                    _diseno[k][i].P, _diseno[k][i].Mx, _diseno[k][i].My, _probable[k][i].P, _probable[k][i].Mx, _probable[k][i].My));
            }

            lista.Add(new MeridianoDeInteraccion(2 * Math.PI * k / n, pnb[k], puntos));
        }

        Meridianos = lista;
    }

    /// <summary>La sección.</summary>
    public SeccionArmada Seccion { get; }

    /// <summary>Los meridianos, uno por inclinación del eje neutro.</summary>
    public IReadOnlyList<MeridianoDeInteraccion> Meridianos { get; }

    /// <summary>La excentricidad mínima para My (la flexión que comprime ±x), cm (5.3.2.1).</summary>
    public double ExcentricidadMinimaX { get; }

    /// <summary>La excentricidad mínima para Mx (la flexión que comprime ±y), cm (5.3.2.1).</summary>
    public double ExcentricidadMinimaY { get; }

    /// <summary>
    /// El tope de compresión de diseño, kg: la menor resistencia de diseño con la excentricidad
    /// mínima de 5.3.2.1 en ±x y ±y.
    /// </summary>
    public double PRMaxima { get; }

    /// <summary>PR0 = FR·P0, la resistencia de diseño a compresión sin excentricidad, kg (la de la ec. 5.4.1.2.a).</summary>
    public double PR0 => Seccion.FRCompresion * Seccion.P0;

    /// <summary>La resistencia de diseño a tensión pura, 0.9·(−fy·Ast), kg.</summary>
    public double PRTension => FactoresDeResistencia.ControladaPorTension * Seccion.PTension;

    /// <summary>La mayor carga axial de ese tipo de resistencia, kg.</summary>
    public double Arriba(TipoDeResistencia tipo) => tipo switch
    {
        TipoDeResistencia.Diseno => PRMaxima,
        TipoDeResistencia.Probable => Seccion.CompresionPura(SeccionArmada.FactorProbable).P,
        _ => Seccion.P0
    };

    /// <summary>La menor carga axial (la mayor tensión) de ese tipo de resistencia, kg.</summary>
    public double Abajo(TipoDeResistencia tipo) => tipo switch
    {
        TipoDeResistencia.Diseno => PRTension,
        TipoDeResistencia.Probable => Seccion.TensionPura(SeccionArmada.FactorProbable).P,
        _ => Seccion.PTension
    };

    /// <summary>
    /// El contorno Mx–My de la superficie a la carga axial p: un punto por meridiano, en el orden de
    /// los meridianos. Vacío si p está fuera del intervalo.
    /// </summary>
    public IReadOnlyList<MomentosXY> Contorno(double p, TipoDeResistencia tipo = TipoDeResistencia.Diseno) =>
        ContornoDe(Curvas(tipo), p);

    /// <summary>
    /// El momento que resiste la sección con la carga axial p en la dirección de (mx, my): el radio
    /// del contorno en esa dirección, kg-cm. Cero si el contorno no rodea al origen.
    /// </summary>
    public double CapacidadEnDireccion(double p, double mx, double my, TipoDeResistencia tipo = TipoDeResistencia.Diseno)
    {
        var norma = Math.Sqrt((mx * mx) + (my * my));
        return norma < 1e-12 ? 0.0 : Capacidad(Curvas(tipo), p, mx / norma, my / norma);
    }

    /// <summary>
    /// La relación demanda/capacidad radial (5.4.1.1, hipótesis de 3.6): la demanda (Pu, Mux, Muy)
    /// dividida entre el punto de la superficie que está sobre el mismo rayo desde el origen. Menor o
    /// igual que 1 cumple.
    /// </summary>
    /// <remarks>
    /// Es la revisión «con excentricidad constante»: la demanda crece en proporción hasta tocar la
    /// superficie. Con Pu > 0 y momentos pequeños el rayo sale por el tope de compresión, y la
    /// relación es Pu/PR,máx: la excentricidad mínima ya está en el tope.
    /// </remarks>
    public double RelacionRadial(double pu, double mux, double muy, TipoDeResistencia tipo = TipoDeResistencia.Diseno) =>
        Relacion(Curvas(tipo), Arriba(tipo), Abajo(tipo), pu, mux, muy);

    /// <summary>
    /// La revisión biaxial aproximada de 5.4.1.2 (Bresler), solo para secciones rectangulares y
    /// compresión; null en los demás casos.
    /// </summary>
    /// <remarks>
    /// 1/PR = 1/PRx + 1/PRy − 1/PR0 (ec. 5.4.1.2.a), con PRx y PRy de la superficie de diseño con
    /// las excentricidades ex = Muy/Pu y ey = Mux/Pu (ya con el tope de 5.3.2) y PR0 = FR·P0. Si
    /// PR/PR0 &lt; 0.1 se usa Mux/MRx + Muy/MRy ≤ 1 (ec. 5.4.1.2.b), con MRx y MRy de los diagramas
    /// uniaxiales de diseño a la carga Pu.
    /// </remarks>
    public ResultadoBresler? Bresler(double pu, double mux, double muy)
    {
        if (!Seccion.Forma.EsRectangular || pu <= 0)
        {
            return null;
        }

        var ex = Math.Abs(muy) / pu;
        var ey = Math.Abs(mux) / pu;
        var dcx = Relacion(_diseno, PRMaxima, PRTension, 1.0, 0, (muy < 0 ? -1 : 1) * ex);
        var dcy = Relacion(_diseno, PRMaxima, PRTension, 1.0, (mux < 0 ? -1 : 1) * ey, 0);
        var prx = dcx > 0 ? 1.0 / dcx : 0.0;
        var pry = dcy > 0 ? 1.0 / dcy : 0.0;
        var pr0 = PR0;
        var inverso = (prx > 0 ? 1.0 / prx : double.PositiveInfinity) + (pry > 0 ? 1.0 / pry : double.PositiveInfinity) - (1.0 / pr0);
        var pr = inverso > 0 && double.IsFinite(inverso) ? 1.0 / inverso : 0.0;
        var mrx = MomentoUniaxial(pu, EjeDeFlexion.X, mux < 0 ? -1 : 1, TipoDeResistencia.Diseno);
        var mry = MomentoUniaxial(pu, EjeDeFlexion.Y, muy < 0 ? -1 : 1, TipoDeResistencia.Diseno);

        if (pr / pr0 < 0.1)
        {
            var r = (Math.Abs(mux) > 0 ? Math.Abs(mux) / Math.Max(mrx, 1e-12) : 0) + (Math.Abs(muy) > 0 ? Math.Abs(muy) / Math.Max(mry, 1e-12) : 0);
            return new ResultadoBresler(prx, pry, pr0, pr, mrx, mry, r, "5.4.1.2.b (PR/PR0 < 0.1)");
        }

        return new ResultadoBresler(prx, pry, pr0, pr, mrx, mry, pu / pr, "5.4.1.2.a");
    }

    /// <summary>
    /// El corte de la superficie con el plano My = 0 (eje X) o Mx = 0 (eje Y) a la carga p: el menor
    /// y el mayor momento, con signo, kg-cm. Null si a esa carga el contorno no cruza el eje.
    /// </summary>
    public (double Minimo, double Maximo)? Corte(double p, EjeDeFlexion eje, TipoDeResistencia tipo = TipoDeResistencia.Diseno)
    {
        var puntos = ContornoDe(Curvas(tipo), p);
        var n = puntos.Count;

        if (n < 2)
        {
            return null;
        }

        var valores = new List<double>();

        for (var i = 0; i < n; i++)
        {
            var a = puntos[i];
            var b = puntos[(i + 1) % n];
            var (ca, cb) = eje == EjeDeFlexion.X ? (a.My, b.My) : (a.Mx, b.Mx);
            var (va, vb) = eje == EjeDeFlexion.X ? (a.Mx, b.Mx) : (a.My, b.My);

            if (ca == 0)
            {
                valores.Add(va);
            }
            else if (ca * cb < 0)
            {
                valores.Add(va + ((vb - va) * ca / (ca - cb)));
            }
        }

        return valores.Count == 0 ? null : (valores.Min(), valores.Max());
    }

    /// <summary>
    /// El momento uniaxial que resiste la sección con la carga p, en el sentido <paramref name="signo"/>
    /// (+1: Mx o My positivo; −1: negativo), en magnitud, kg-cm. Cero si no resiste esa p.
    /// </summary>
    /// <remarks>
    /// Las resistencias nominal y probable se calculan exactas con el eje neutro (ver
    /// <see cref="SeccionArmada.EjeNeutroPara"/>); la de diseño sale del corte de la superficie,
    /// porque su FR depende del punto.
    /// </remarks>
    public double MomentoUniaxial(double p, EjeDeFlexion eje, int signo, TipoDeResistencia tipo)
    {
        var s = signo < 0 ? -1.0 : 1.0;

        if (tipo == TipoDeResistencia.Diseno)
        {
            var corte = Corte(p, eje, tipo);
            return corte is null ? 0.0 : Math.Max(0.0, s > 0 ? corte.Value.Maximo : -corte.Value.Minimo);
        }

        var factor = tipo == TipoDeResistencia.Probable ? SeccionArmada.FactorProbable : 1.0;
        var (mx, my) = eje == EjeDeFlexion.X ? (s, 0.0) : (0.0, s);
        var e = Seccion.EjeNeutroPara(p, mx, my, factor, ThetaCercana(Curvas(tipo), p, mx, my));
        return e is null ? 0.0 : Math.Max(0.0, s * (eje == EjeDeFlexion.X ? e.Mx : e.My));
    }

    /// <summary>
    /// La inclinación del meridiano cuyo punto del contorno a la carga p apunta más cerca de la
    /// dirección (mx, my): el punto de partida para buscar el eje neutro exacto. Null si no hay contorno.
    /// </summary>
    private double? ThetaCercana(Terna[][] curvas, double p, double mx, double my)
    {
        var norma = Math.Sqrt((mx * mx) + (my * my));

        if (norma < 1e-12)
        {
            return null;
        }

        double? theta = null;
        var mejor = double.NegativeInfinity;

        for (var k = 0; k < curvas.Length; k++)
        {
            var punto = ContornoDe(new[] { curvas[k] }, p);

            if (punto.Count == 0)
            {
                continue;
            }

            var m = punto[0];
            var r = Math.Sqrt((m.Mx * m.Mx) + (m.My * m.My));

            if (r < 1e-9)
            {
                continue;
            }

            var coseno = ((m.Mx * mx) + (m.My * my)) / (r * norma);

            if (coseno > mejor)
            {
                mejor = coseno;
                theta = Meridianos[k].Theta;
            }
        }

        return theta;
    }

    /// <summary>
    /// El diagrama uniaxial P–Mx (eje X) o P–My (eje Y) cortando la superficie, de la mayor
    /// compresión a la mayor tensión.
    /// </summary>
    /// <param name="eje">La flexión del diagrama.</param>
    /// <param name="tipo">Nominal, de diseño o probable.</param>
    /// <param name="puntos">Cuántos intervalos de carga axial.</param>
    public IReadOnlyList<PuntoDelDiagrama> Diagrama(EjeDeFlexion eje, TipoDeResistencia tipo = TipoDeResistencia.Diseno, int puntos = 40)
    {
        var arriba = Arriba(tipo);
        var abajo = Abajo(tipo);
        var tramo = arriba - abajo;
        var salida = new List<PuntoDelDiagrama>(puntos + 1);
        var n = Math.Max(2, puntos);

        for (var k = 0; k <= n; k++)
        {
            var p = arriba - (tramo * k / n);
            p = Math.Clamp(p, abajo + (1e-7 * tramo), arriba - (1e-7 * tramo));
            var corte = Corte(p, eje, tipo);

            if (corte is not null)
            {
                salida.Add(new PuntoDelDiagrama(p, corte.Value.Maximo, corte.Value.Minimo));
            }
        }

        return salida;
    }

    /// <summary>
    /// El mayor momento uniaxial en el sentido <paramref name="signo"/> dentro de un intervalo de
    /// cargas axiales, kg-cm: el Mpr «obtenido con la carga axial de diseño que conduzca al mayor
    /// momento flexionante resistente» de 8.4.6.1.1.
    /// </summary>
    public double MomentoMaximoEnIntervalo(double pMin, double pMax, EjeDeFlexion eje, int signo, TipoDeResistencia tipo)
    {
        if (pMax < pMin)
        {
            (pMin, pMax) = (pMax, pMin);
        }

        var tramo = pMax - pMin;

        if (tramo <= 1e-9 * Math.Max(1.0, Math.Abs(pMax)))
        {
            return MomentoUniaxial(pMin, eje, signo, tipo);
        }

        // Búsqueda con el corte interpolado (rápido) y el valor final con el exacto.
        double Rapido(double p)
        {
            var corte = Corte(p, eje, tipo);
            return corte is null ? 0.0 : Math.Max(0.0, signo < 0 ? -corte.Value.Minimo : corte.Value.Maximo);
        }

        const int muestras = 40;
        var mejor = 0;
        var valorMejor = double.NegativeInfinity;

        for (var i = 0; i <= muestras; i++)
        {
            var v = Rapido(pMin + (tramo * i / muestras));

            if (v > valorMejor)
            {
                valorMejor = v;
                mejor = i;
            }
        }

        var a = pMin + (tramo * Math.Max(0, mejor - 1) / muestras);
        var b = pMin + (tramo * Math.Min(muestras, mejor + 1) / muestras);
        var aureo = (Math.Sqrt(5) - 1) / 2;

        for (var i = 0; i < 40; i++)
        {
            var x1 = b - (aureo * (b - a));
            var x2 = a + (aureo * (b - a));

            if (Rapido(x1) >= Rapido(x2))
            {
                b = x2;
            }
            else
            {
                a = x1;
            }
        }

        var candidatos = new[] { (a + b) / 2, pMin, pMax };
        return candidatos.Max(p => MomentoUniaxial(p, eje, signo, tipo));
    }

    /// <summary>
    /// El menor momento uniaxial en el sentido <paramref name="signo"/> entre varias cargas axiales,
    /// kg-cm: el Mnc «que corresponde a la fuerza axial factorizada que produzca el menor momento
    /// resistente» de 6.4.2.2.2, 7.4.2.2.2 y 8.4.3.2.
    /// </summary>
    public double MomentoMinimoParaCargas(IEnumerable<double> cargas, EjeDeFlexion eje, int signo, TipoDeResistencia tipo)
    {
        var lista = cargas.ToList();
        return lista.Count == 0 ? 0.0 : lista.Min(p => MomentoUniaxial(p, eje, signo, tipo));
    }

    /// <summary>
    /// El estado de la sección en la frontera de la superficie nominal sobre el rayo de la demanda:
    /// con él se sabe en qué tensión trabaja el acero con la excentricidad de esa carga (los
    /// traslapes de 6.4.4.3.2 y su comentario). Null si no se encuentra.
    /// </summary>
    public EstadoDeLaSeccion? EstadoEnLaFrontera(double pu, double mux, double muy)
    {
        var dc = Relacion(_nominal, Seccion.P0, Seccion.PTension, pu, mux, muy);

        if (!(dc > 0) || !double.IsFinite(dc))
        {
            return null;
        }

        if (Math.Abs(mux) + Math.Abs(muy) < 1e-9)
        {
            return pu >= 0 ? Seccion.CompresionPura() : Seccion.TensionPura();
        }

        return Seccion.EjeNeutroPara(pu / dc, mux, muy, 1.0, ThetaCercana(_nominal, pu / dc, mux, muy));
    }

    /// <summary>Las deformaciones εt que se muestrean en cada meridiano.</summary>
    private static List<double> MuestrasDeEt(double ety)
    {
        // Cada 0.0001 en la zona comprimida (de ahí sale el tope de compresión, y entre puntos se
        // interpola en línea recta), 30 tramos en la de transición y espaciado geométrico después.
        var lista = Enumerable.Range(1, 29).Select(i => -0.0001 * i).ToList();
        var limite = ety + 0.003;

        for (var i = 0; i <= 30; i++)
        {
            lista.Add(limite * i / 30);
        }

        lista.Add(ety);

        for (var i = 1; i <= 12; i++)
        {
            lista.Add(limite * Math.Pow(0.05 / limite, i / 12.0));
        }

        lista.Add(0.1);
        lista.Add(0.3);
        return lista;
    }

    private double FactorDelPunto(EstadoDeLaSeccion e, double pnBalanceada)
    {
        var tabla = FactoresDeResistencia.Flexocompresion(e.Et, Seccion.Acero.Ety, Seccion.Zunchos);
        return Seccion.Asimetrica ? Seccion.FactorParaSeccionAsimetrica(tabla, e.P, pnBalanceada) : tabla;
    }

    private Terna[][] Curvas(TipoDeResistencia tipo) => tipo switch
    {
        TipoDeResistencia.Nominal => _nominal,
        TipoDeResistencia.Probable => _probable,
        _ => _diseno
    };

    /// <summary>En cada meridiano, el cruce con la carga p de mayor radio.</summary>
    private static List<MomentosXY> ContornoDe(Terna[][] curvas, double p)
    {
        var salida = new List<MomentosXY>(curvas.Length);

        foreach (var curva in curvas)
        {
            MomentosXY? mejor = null;
            var radio = -1.0;

            for (var i = 0; i + 1 < curva.Length; i++)
            {
                var a = curva[i];
                var b = curva[i + 1];

                if ((a.P - p) * (b.P - p) > 0)
                {
                    continue;
                }

                MomentosXY m;
                var dp = b.P - a.P;

                if (Math.Abs(dp) < 1e-12 * Math.Max(1.0, Math.Abs(a.P)))
                {
                    m = ((a.Mx * a.Mx) + (a.My * a.My)) >= ((b.Mx * b.Mx) + (b.My * b.My)) ? new MomentosXY(a.Mx, a.My) : new MomentosXY(b.Mx, b.My);
                }
                else
                {
                    var t = (p - a.P) / dp;
                    m = new MomentosXY(a.Mx + (t * (b.Mx - a.Mx)), a.My + (t * (b.My - a.My)));
                }

                var r = (m.Mx * m.Mx) + (m.My * m.My);

                if (r > radio)
                {
                    radio = r;
                    mejor = m;
                }
            }

            if (mejor is not null)
            {
                salida.Add(mejor.Value);
            }
        }

        return salida;
    }

    /// <summary>El radio del contorno a la carga p en la dirección unitaria (dx, dy); cero si el contorno no rodea al origen.</summary>
    private static double Capacidad(Terna[][] curvas, double p, double dx, double dy)
    {
        var puntos = ContornoDe(curvas, p);
        var n = puntos.Count;

        if (n < 3 || !RodeaAlOrigen(puntos))
        {
            return 0.0;
        }

        var mayor = 0.0;

        for (var i = 0; i < n; i++)
        {
            var a = puntos[i];
            var b = puntos[(i + 1) % n];
            var ex = b.Mx - a.Mx;
            var ey = b.My - a.My;
            var den = (dx * ey) - (dy * ex);

            if (Math.Abs(den) < 1e-14 * Math.Max(1.0, Math.Abs(ex) + Math.Abs(ey)))
            {
                continue;
            }

            var t = ((a.Mx * ey) - (a.My * ex)) / den;
            var s = ((a.Mx * dy) - (a.My * dx)) / den;

            if (t > 0 && s >= -1e-9 && s <= 1 + 1e-9)
            {
                mayor = Math.Max(mayor, t);
            }
        }

        return mayor;
    }

    /// <summary>¿El polígono cerrado de los puntos rodea al origen? (número de vueltas distinto de cero).</summary>
    private static bool RodeaAlOrigen(IReadOnlyList<MomentosXY> puntos)
    {
        var vueltas = 0.0;
        var n = puntos.Count;

        for (var i = 0; i < n; i++)
        {
            var a = puntos[i];
            var b = puntos[(i + 1) % n];
            var d = Math.Atan2(b.My, b.Mx) - Math.Atan2(a.My, a.Mx);

            while (d > Math.PI)
            {
                d -= 2 * Math.PI;
            }

            while (d < -Math.PI)
            {
                d += 2 * Math.PI;
            }

            vueltas += d;
        }

        return Math.Abs(vueltas) > Math.PI;
    }

    /// <summary>La relación demanda/capacidad radial contra un juego de curvas, con su carga axial mayor y menor.</summary>
    private static double Relacion(Terna[][] curvas, double arriba, double abajo, double pu, double mux, double muy)
    {
        var m = Math.Sqrt((mux * mux) + (muy * muy));

        if (m < 1e-9)
        {
            return pu > 0 ? pu / arriba : pu < 0 ? pu / abajo : 0.0;
        }

        var dx = mux / m;
        var dy = muy / m;

        if (pu == 0)
        {
            var cero = Capacidad(curvas, 0, dx, dy);
            return cero > 0 ? m / cero : double.PositiveInfinity;
        }

        double G(double lambda) => Capacidad(curvas, lambda * pu, dx, dy) - (lambda * m);

        var g0 = G(0);

        if (g0 <= 0)
        {
            return double.PositiveInfinity;
        }

        var techo = pu > 0 ? arriba / pu : abajo / pu;
        var hi = techo * (1 - 1e-9);

        if (G(hi) >= 0)
        {
            return 1.0 / techo;
        }

        var lo = 0.0;

        for (var i = 0; i < 100 && hi - lo > 1e-12 * hi; i++)
        {
            var medio = (lo + hi) / 2;

            if (G(medio) > 0)
            {
                lo = medio;
            }
            else
            {
                hi = medio;
            }
        }

        return 1.0 / ((lo + hi) / 2);
    }

    /// <summary>Una terna (P, Mx, My) de una curva.</summary>
    private readonly record struct Terna(double P, double Mx, double My);
}
