namespace CadLink.Diseno.Concreto.Columnas;

// ============================================================================
//  EL ANÁLISIS DE UNA SECCIÓN ARMADA POR COMPATIBILIDAD DE DEFORMACIONES (NTC-Concreto 2023, 3.6)
//
//  Una sección de concreto de cualquier forma (polígonos, círculos y huecos) con barras puntuales,
//  sometida a carga axial y flexión en cualquier dirección. Es la pieza que usan las columnas y la
//  que van a usar los muros (T, L, C o compuestos) para sus diagramas de interacción y para la
//  profundidad del eje neutro.
//
//  LAS HIPÓTESIS (3.6.1 y 3.6.2), sin más:
//    a) deformaciones planas;  b) adherencia perfecta;  c) el concreto no resiste tensión;
//    d) εcu = 0.003 en la fibra más comprimida cuando se alcanza la resistencia;
//    e) bloque uniforme f''c = 0.85f'c hasta β1·c (ec. 3.6.1);
//    acero elastoplástico con pendiente Es hasta fy (3.6.2.1). Con fy·1.25 para la resistencia
//    probable (8.2.4.b).
//    Las barras que caen dentro del bloque desplazan concreto: su área se descuenta del bloque
//    (a cada barra se le resta f''c), para no contar dos veces ese pedazo de sección.
//
//  LA CONVENCIÓN (la misma en todo el módulo):
//    - Unidades kg y cm. P > 0 es compresión.
//    - Mx = Σ F·(y − y0): positivo cuando comprime la fibra +y (Mx = P·ey).
//      My = Σ F·(x − x0): positivo cuando comprime la fibra +x (My = P·ex).
//      (x0, y0) es el punto de referencia: el centroide de la sección bruta, salvo que se dé otro.
//    - El eje neutro se describe con el ángulo θ del vector unitario u = (cos θ, sin θ) que apunta
//      a la fibra más comprimida, y la profundidad c medida desde esa fibra en la dirección u.
//      Flexión Mx con la fibra +y comprimida es θ = 90°; My con la +x comprimida, θ = 0°.
//    - εt es la deformación del acero más alejado de la fibra comprimida, positiva en tensión
//      (tabla 3.8.2.2).
//
//  Adaptado de motor/columnas/interaccion.py (MotorInteraccion.estado, _c_para_P_lote y
//  eje_neutro_en) de STRUCTURAL DESIGN (© 2026 Luis Maldonado de la Torre, licencia MIT; ver
//  AGRADECIMIENTOS.md). Las ecuaciones son las de la NTC-Concreto 2023.
// ============================================================================

/// <summary>La dirección de la flexión en los diagramas uniaxiales.</summary>
public enum EjeDeFlexion
{
    /// <summary>Flexión Mx, alrededor del eje x: la sección se comprime del lado +y o −y.</summary>
    X,

    /// <summary>Flexión My, alrededor del eje y: la sección se comprime del lado +x o −x.</summary>
    Y
}

/// <summary>Una barra de refuerzo longitudinal, puntual.</summary>
/// <param name="X">Abscisa del centro de la barra, cm.</param>
/// <param name="Y">Ordenada del centro de la barra, cm.</param>
/// <param name="Area">Área, cm².</param>
/// <param name="Diametro">Diámetro, cm (para las separaciones libres; no entra en las fuerzas).</param>
public sealed record BarraDeSeccion(double X, double Y, double Area, double Diametro)
{
    /// <summary>Una varilla del catálogo en (x, y).</summary>
    public static BarraDeSeccion De(VarillaCorrugada varilla, double x, double y) => new(x, y, varilla.AreaCm2, varilla.DiametroCm);

    /// <summary>La misma barra girada alrededor del origen.</summary>
    public BarraDeSeccion Girada(double grados)
    {
        var p = PoligonoDeConcreto.Giro(new PuntoXY(X, Y), grados);
        return this with { X = p.X, Y = p.Y };
    }
}

/// <summary>
/// El estado de la sección para una posición del eje neutro, cuando la fibra más comprimida llega
/// a εcu = 0.003: las fuerzas que resiste y las deformaciones.
/// </summary>
/// <param name="Theta">Ángulo de u, la dirección hacia la fibra más comprimida, rad.</param>
/// <param name="C">Profundidad del eje neutro desde la fibra más comprimida, cm (infinito en compresión pura, cero en tensión pura).</param>
/// <param name="A">Profundidad del bloque, β1·c (no más que el peralte), cm.</param>
/// <param name="P">Carga axial, kg (compresión positiva).</param>
/// <param name="Mx">Momento alrededor de x respecto del punto de referencia, kg-cm (positivo comprime +y).</param>
/// <param name="My">Momento alrededor de y, kg-cm (positivo comprime +x).</param>
/// <param name="Et">εt del acero más alejado de la fibra comprimida, positiva en tensión.</param>
/// <param name="Dt">Profundidad de ese acero, cm.</param>
/// <param name="Peralte">Peralte de la sección en la dirección u, cm.</param>
/// <param name="ProyeccionMaxima">u·p de la fibra más comprimida, cm (para medir profundidades).</param>
/// <param name="FuerzaDelConcreto">La resultante del bloque, f''c por el área comprimida, kg.</param>
/// <param name="FactorFy">1 para la resistencia nominal; 1.25 para la probable (8.2.4).</param>
public sealed record EstadoDeLaSeccion(
    double Theta, double C, double A, double P, double Mx, double My, double Et, double Dt, double Peralte,
    double ProyeccionMaxima, double FuerzaDelConcreto, double FactorFy)
{
    /// <summary>θ en grados.</summary>
    public double ThetaGrados => Theta * 180 / Math.PI;

    /// <summary>El momento resultante, √(Mx² + My²), kg-cm.</summary>
    public double MomentoResultante => Math.Sqrt((Mx * Mx) + (My * My));

    /// <summary>La profundidad de un punto medida desde la fibra más comprimida, cm.</summary>
    public double Profundidad(double x, double y) => ProyeccionMaxima - ((x * Math.Cos(Theta)) + (y * Math.Sin(Theta)));

    /// <summary>La deformación unitaria en un punto, positiva en compresión.</summary>
    public double Deformacion(double x, double y) =>
        double.IsPositiveInfinity(C) ? MaterialConcreto.DeformacionUltima
        : C <= 0 ? double.NegativeInfinity
        : MaterialConcreto.DeformacionUltima * (C - Profundidad(x, y)) / C;
}

/// <summary>
/// Una sección de concreto con sus barras y sus materiales: el análisis por compatibilidad de
/// deformaciones de 3.6, para cualquier forma y cualquier dirección del eje neutro.
/// </summary>
/// <remarks>
/// <para>
/// Lo que da: el estado (P, Mx, My, εt) para un eje neutro (θ, c); la c que da una carga axial
/// para una θ; el eje neutro que da una carga axial y una dirección de momento (lo que usan los
/// muros para la profundidad del eje neutro); el FR de cada estado según la tabla 3.8.2.2 con el
/// tope de 3.8.2.3 en secciones asimétricas; y la superficie de interacción.
/// </para>
/// <para>
/// No revisa que las barras queden dentro del concreto ni que no se encimen: eso es del que arma
/// la sección (las fábricas de <see cref="ArmadosDeColumna"/> ya lo cumplen).
/// </para>
/// </remarks>
public sealed class SeccionArmada
{
    /// <summary>El factor del esfuerzo de fluencia para la resistencia probable: 1.25fy (8.2.4.b).</summary>
    public const double FactorProbable = 1.25;

    /// <summary>Crea la sección armada.</summary>
    /// <param name="forma">El concreto.</param>
    /// <param name="barras">Las barras longitudinales.</param>
    /// <param name="concreto">f'c y β1.</param>
    /// <param name="acero">fy y Es.</param>
    /// <param name="zunchos">El refuerzo transversal es helicoidal según 14.7.4 (FR de compresión 0.75 en vez de 0.65).</param>
    /// <param name="referencia">El punto respecto del que se toman los momentos; si no, el centroide de la sección bruta.</param>
    /// <param name="asimetrica">
    /// Forzar si se aplica 3.8.2.3 (sección o refuerzo asimétricos). Si no se da, se considera
    /// asimétrica la que no es simétrica respecto de los dos ejes x y y por su centroide.
    /// </param>
    public SeccionArmada(
        SeccionDeConcreto forma, IEnumerable<BarraDeSeccion> barras, MaterialConcreto concreto, MaterialAcero acero,
        bool zunchos = false, PuntoXY? referencia = null, bool? asimetrica = null)
    {
        Forma = forma;
        Barras = barras.ToList();
        Concreto = concreto;
        Acero = acero;
        Zunchos = zunchos;
        Referencia = referencia ?? forma.Centroide;
        Ast = Barras.Sum(b => b.Area);
        Asimetrica = asimetrica ?? !DoblementeSimetrica();
    }

    /// <summary>El concreto.</summary>
    public SeccionDeConcreto Forma { get; }

    /// <summary>Las barras.</summary>
    public IReadOnlyList<BarraDeSeccion> Barras { get; }

    /// <summary>El concreto: f'c, f''c, β1.</summary>
    public MaterialConcreto Concreto { get; }

    /// <summary>El acero: fy, Es, εty.</summary>
    public MaterialAcero Acero { get; }

    /// <summary>Refuerzo helicoidal (zunchos) según 14.7.4.</summary>
    public bool Zunchos { get; }

    /// <summary>El punto respecto del que se toman Mx y My.</summary>
    public PuntoXY Referencia { get; }

    /// <summary>¿Se aplica el tope de FR de 3.8.2.3 (sección o refuerzo asimétricos)?</summary>
    public bool Asimetrica { get; }

    /// <summary>Área bruta, Ag, cm².</summary>
    public double Ag => Forma.Area;

    /// <summary>Área total del refuerzo longitudinal, cm².</summary>
    public double Ast { get; }

    /// <summary>Cuantía, Ast/Ag.</summary>
    public double Cuantia => Ast / Ag;

    /// <summary>FR de una sección controlada por compresión: 0.75 con zunchos, 0.65 con estribos (tabla 3.8.2.2).</summary>
    public double FRCompresion => Zunchos ? FactoresDeResistencia.CompresionConZunchos : FactoresDeResistencia.CompresionConEstribos;

    /// <summary>
    /// P0, la resistencia nominal a compresión pura, kg: f''c(Ag − Ast) + fs·Ast con fs = el menor
    /// de fy y 0.003Es. Con fy ≤ 6 000 kg/cm² es la P0 = 0.85f'c(Ag − As) + fy·As de la norma
    /// (ec. 9.7.3.1.c); con fy mayor, el acero no alcanza a fluir con εcu = 0.003 (3.6.1.d).
    /// </summary>
    public double P0 => CompresionPura().P;

    /// <summary>La resistencia nominal a tensión pura, −fy·Ast, kg (negativa).</summary>
    public double PTension => TensionPura().P;

    /// <summary>
    /// La excentricidad mínima de 5.3.2.1: el mayor de 0.05h y 2 cm, con h el peralte de la sección
    /// en la dirección en que se considera la flexión (el alto en y para Mx, el ancho en x para My).
    /// </summary>
    public double ExcentricidadMinima(EjeDeFlexion eje) =>
        Math.Max(0.05 * (eje == EjeDeFlexion.X ? Forma.AltoY : Forma.AnchoX), 2.0);

    /// <summary>
    /// El estado de la sección con el eje neutro en (θ, c), cuando la fibra más comprimida llega a
    /// 0.003 (3.6.1). c = ∞ es compresión pura; c ≤ 0, tensión pura.
    /// </summary>
    /// <param name="theta">Ángulo de la dirección hacia la fibra más comprimida, rad.</param>
    /// <param name="c">Profundidad del eje neutro, cm.</param>
    /// <param name="factorFy">1 para la resistencia nominal; <see cref="FactorProbable"/> para la probable.</param>
    public EstadoDeLaSeccion Estado(double theta, double c, double factorFy = 1.0)
    {
        if (double.IsPositiveInfinity(c))
        {
            return CompresionPura(factorFy, theta);
        }

        if (c <= 0)
        {
            return TensionPura(factorFy, theta);
        }

        var ux = Math.Cos(theta);
        var uy = Math.Sin(theta);
        var (minimo, maximo) = Forma.Proyecciones(ux, uy);
        var peralte = maximo - minimo;
        var a = Math.Min(Concreto.Beta1 * c, peralte);
        var fcpp = Concreto.Fcpp;

        // El bloque: la parte de la sección con u·p ≥ máx − a (3.6.1.e).
        var bloque = Forma.Recorte(ux, uy, maximo - a);
        var cc = fcpp * bloque.Area;
        var p = cc;
        var mx = cc * (bloque.Y - Referencia.Y);
        var my = cc * (bloque.X - Referencia.X);

        var fy = Acero.Fy * factorFy;
        var eu = MaterialConcreto.DeformacionUltima;
        var dt = Barras.Count == 0 ? peralte : 0.0;

        foreach (var b in Barras)
        {
            var d = maximo - ((b.X * ux) + (b.Y * uy));
            var fs = Math.Clamp(Acero.Es * eu * (c - d) / c, -fy, fy);

            if (d < a)
            {
                fs -= fcpp;
            }

            var f = b.Area * fs;
            p += f;
            mx += f * (b.Y - Referencia.Y);
            my += f * (b.X - Referencia.X);
            dt = Math.Max(dt, d);
        }

        var et = eu * (dt - c) / c;
        return new EstadoDeLaSeccion(theta, c, a, p, mx, my, et, dt, peralte, maximo, cc, factorFy);
    }

    /// <summary>
    /// Compresión pura: toda la sección a 0.003; el concreto a f''c sin el área de las barras y el
    /// acero con el menor de fy y 0.003Es. El momento sale de la asimetría del acero respecto del
    /// punto de referencia.
    /// </summary>
    public EstadoDeLaSeccion CompresionPura(double factorFy = 1.0, double theta = Math.PI / 2)
    {
        var fcpp = Concreto.Fcpp;
        var fs = Math.Min(Acero.Fy * factorFy, MaterialConcreto.DeformacionUltima * Acero.Es) - fcpp;
        var cc = fcpp * Ag;
        var p = cc;
        var mx = cc * (Forma.Centroide.Y - Referencia.Y);
        var my = cc * (Forma.Centroide.X - Referencia.X);

        foreach (var b in Barras)
        {
            p += b.Area * fs;
            mx += b.Area * fs * (b.Y - Referencia.Y);
            my += b.Area * fs * (b.X - Referencia.X);
        }

        var ux = Math.Cos(theta);
        var uy = Math.Sin(theta);
        var (minimo, maximo) = Forma.Proyecciones(ux, uy);
        return new EstadoDeLaSeccion(theta, double.PositiveInfinity, maximo - minimo, p, mx, my,
            -MaterialConcreto.DeformacionUltima, ProfundidadDelAceroExtremo(theta), maximo - minimo, maximo, cc, factorFy);
    }

    /// <summary>Tensión pura: todo el acero a −fy y el concreto agrietado.</summary>
    public EstadoDeLaSeccion TensionPura(double factorFy = 1.0, double theta = Math.PI / 2)
    {
        var fy = Acero.Fy * factorFy;
        double p = 0, mx = 0, my = 0;

        foreach (var b in Barras)
        {
            p -= b.Area * fy;
            mx -= b.Area * fy * (b.Y - Referencia.Y);
            my -= b.Area * fy * (b.X - Referencia.X);
        }

        var ux = Math.Cos(theta);
        var uy = Math.Sin(theta);
        var (minimo, maximo) = Forma.Proyecciones(ux, uy);
        return new EstadoDeLaSeccion(theta, 0, 0, p, mx, my, double.PositiveInfinity, ProfundidadDelAceroExtremo(theta),
            maximo - minimo, maximo, 0, factorFy);
    }

    /// <summary>La profundidad del acero más alejado de la fibra más comprimida para esa θ, cm (el peralte si no hay barras).</summary>
    public double ProfundidadDelAceroExtremo(double theta)
    {
        var ux = Math.Cos(theta);
        var uy = Math.Sin(theta);
        var (minimo, maximo) = Forma.Proyecciones(ux, uy);

        if (Barras.Count == 0)
        {
            return maximo - minimo;
        }

        return Barras.Max(b => maximo - ((b.X * ux) + (b.Y * uy)));
    }

    /// <summary>
    /// Pn en el punto balanceado de esa θ, kg: el acero extremo en εty cuando el concreto llega a
    /// 0.003. Se usa εty y no fy/Es porque es la frontera de la tabla 3.8.2.2 a la que se refiere
    /// 3.8.2.3 (en Grado 42 la norma acepta εty = 0.002, 3.8.2.4).
    /// </summary>
    public double PnBalanceada(double theta)
    {
        if (Barras.Count == 0)
        {
            return double.PositiveInfinity;
        }

        var eu = MaterialConcreto.DeformacionUltima;
        var cb = eu * ProfundidadDelAceroExtremo(theta) / (eu + Acero.Ety);
        return Estado(theta, cb).P;
    }

    /// <summary>
    /// El estado con el eje neutro inclinado θ que resiste la carga axial <paramref name="p"/>, o null
    /// si p cae fuera de lo que la sección resiste (más que la compresión pura o que la tensión pura).
    /// </summary>
    /// <remarks>
    /// P crece con c: más concreto comprimido y más acero en compresión. Se busca c por bisección en
    /// logaritmo. Hay un salto pequeño (−f''c·As) cada vez que el bloque alcanza una barra, porque
    /// desde ahí se descuenta el concreto que desplaza; si p cae justo en uno de esos saltos, la P
    /// del estado que se devuelve difiere de p en menos que ese salto.
    /// </remarks>
    public EstadoDeLaSeccion? EstadoConCarga(double theta, double p, double factorFy = 1.0)
    {
        var arriba = CompresionPura(factorFy, theta);
        var abajo = TensionPura(factorFy, theta);
        var tolerancia = 1e-9 * Math.Max(1.0, Math.Abs(arriba.P));

        if (p > arriba.P + tolerancia || p < abajo.P - tolerancia)
        {
            return null;
        }

        var peralte = Forma.Peralte(Math.Cos(theta), Math.Sin(theta));
        double lo = Math.Log(1e-7 * peralte), hi = Math.Log(1e9 * peralte);

        if (Estado(theta, Math.Exp(hi), factorFy).P < p)
        {
            return arriba;
        }

        if (Estado(theta, Math.Exp(lo), factorFy).P > p)
        {
            return abajo;
        }

        for (var i = 0; i < 64; i++)
        {
            var m = (lo + hi) / 2;

            if (Estado(theta, Math.Exp(m), factorFy).P < p)
            {
                lo = m;
            }
            else
            {
                hi = m;
            }
        }

        return Estado(theta, Math.Exp((lo + hi) / 2), factorFy);
    }

    /// <summary>
    /// El eje neutro con el que la sección resiste la carga axial <paramref name="p"/> con el momento
    /// en la dirección de (<paramref name="mx"/>, <paramref name="my"/>): es el punto de la
    /// superficie de interacción nominal (o probable) en esa P y esa dirección. Da la profundidad
    /// del eje neutro c que piden los muros. Null si la sección no resiste esa P con momento en esa
    /// dirección.
    /// </summary>
    /// <param name="p">Carga axial, kg (compresión positiva).</param>
    /// <param name="mx">Componente x de la dirección del momento (solo cuenta la dirección).</param>
    /// <param name="my">Componente y de la dirección del momento.</param>
    /// <param name="factorFy">1 para la nominal; <see cref="FactorProbable"/> para la probable.</param>
    /// <remarks>
    /// Para cada θ hay una c que da la P (ver <see cref="EstadoConCarga"/>), y con ella un momento
    /// cuya excentricidad (ex, ey) = (My, Mx)/P apunta en un ángulo ψ(θ) que crece con θ. Se barre
    /// θ cada 5°, se encuentra dónde ψ pasa por el ángulo pedido y se afina por bisección. Si en esa
    /// P el contorno de la superficie no rodea al origen (cerca de la compresión pura de una sección
    /// asimétrica) puede haber dos estados con el momento en esa dirección: se devuelve el de mayor
    /// momento.
    /// </remarks>
    public EstadoDeLaSeccion? EjeNeutroPara(double p, double mx, double my, double factorFy = 1.0) =>
        EjeNeutroPara(p, mx, my, factorFy, null);

    /// <summary>
    /// Como <see cref="EjeNeutroPara(double, double, double, double)"/>, buscando primero cerca de
    /// una inclinación aproximada (±15°); si ahí no la encuentra, barre toda la vuelta.
    /// </summary>
    /// <param name="thetaCercana">Inclinación aproximada, rad (por ejemplo, la del meridiano más cercano de la superficie).</param>
    public EstadoDeLaSeccion? EjeNeutroPara(double p, double mx, double my, double factorFy, double? thetaCercana)
    {
        var norma = Math.Sqrt((mx * mx) + (my * my));

        if (norma < 1e-12)
        {
            return EstadoConCarga(Math.PI / 2, p, factorFy);
        }

        if (thetaCercana is double cerca)
        {
            var paso = 5.0 * Math.PI / 180;
            var local = BuscarEjeNeutro(p, mx / norma, my / norma, factorFy, cerca - (3 * paso), 6, paso);

            if (local is not null)
            {
                return local;
            }
        }

        return BuscarEjeNeutro(p, mx / norma, my / norma, factorFy, 0, 72, 2 * Math.PI / 72);
    }

    /// <summary>Barre θ desde <paramref name="desde"/> en <paramref name="pasos"/> intervalos y afina cada cruce.</summary>
    /// <remarks>
    /// Una muestra puede caer justo en la dirección pedida (por simetría, θ = 0 da My puro): su
    /// desviación es ruido de redondeo de signo cualquiera, y en la vuelta completa θ = 0 y θ = 2π
    /// son el mismo estado con ruidos que pueden ser de signo contrario, cada uno igual al de su
    /// vecino. Entonces ningún intervalo cambia de signo y el cruce se perdía: esas muestras se
    /// toman como solución directa.
    /// </remarks>
    private EstadoDeLaSeccion? BuscarEjeNeutro(double p, double dx, double dy, double factorFy, double desde, int pasos, double paso)
    {
        const double enLaDireccion = 1e-9;
        var objetivo = Math.Atan2(dx, dy);
        var estados = new EstadoDeLaSeccion?[pasos + 1];
        var delta = new double[pasos + 1];

        for (var k = 0; k <= pasos; k++)
        {
            estados[k] = EstadoConCarga(desde + (paso * k), p, factorFy);
            delta[k] = Desviacion(estados[k], objetivo);
        }

        var candidatos = new List<EstadoDeLaSeccion>();

        for (var k = 0; k <= pasos; k++)
        {
            if (estados[k] is { } exacto && Math.Abs(delta[k]) <= enLaDireccion)
            {
                candidatos.Add(exacto);
            }
        }

        for (var k = 0; k < pasos; k++)
        {
            double d1 = delta[k], d2 = delta[k + 1];

            if (double.IsNaN(d1) || double.IsNaN(d2) || Math.Abs(d1) <= enLaDireccion || Math.Abs(d2) <= enLaDireccion
                || Math.Abs(d1 - d2) >= Math.PI || (d1 > 0) == (d2 > 0))
            {
                continue;
            }

            double t1 = desde + (paso * k), t2 = desde + (paso * (k + 1));

            if (Afinar(t1, t2, d1, p, objetivo, factorFy) is { } afinado)
            {
                candidatos.Add(afinado);
            }
        }

        EstadoDeLaSeccion? mejor = null;
        var mejorMomento = double.NegativeInfinity;

        foreach (var e in candidatos)
        {
            var momento = (e.Mx * dx) + (e.My * dy);

            if (momento > mejorMomento)
            {
                mejorMomento = momento;
                mejor = e;
            }
        }

        return mejor;
    }

    /// <summary>
    /// El FR de un estado: el de la tabla 3.8.2.2 según εt y, si la sección es asimétrica, el tope
    /// de 3.8.2.3 (ver <see cref="FactorParaSeccionAsimetrica"/>).
    /// </summary>
    public double FactorDeResistencia(EstadoDeLaSeccion e)
    {
        var tabla = FactoresDeResistencia.Flexocompresion(e.Et, Acero.Ety, Zunchos);
        return Asimetrica ? FactorParaSeccionAsimetrica(tabla, e.P, PnBalanceada(e.Theta)) : tabla;
    }

    /// <summary>
    /// El tope de FR de 3.8.2.3 para secciones o refuerzos asimétricos: FR no pasa de la
    /// interpolación lineal entre el de compresión (0.65 o 0.75) en PR = PbR y 0.9 en
    /// PR = 0.1f'c·Ag, donde PbR = FR·Pn del punto balanceado y PR = FR·Pn del propio estado.
    /// </summary>
    /// <param name="frTabla">FR de la tabla 3.8.2.2.</param>
    /// <param name="pn">Pn del estado, kg.</param>
    /// <param name="pnBalanceada">Pn del punto balanceado de la misma dirección, kg.</param>
    /// <remarks>
    /// <para>
    /// Como PR = FR·Pn depende del FR que se busca, se despeja: con la recta
    /// FR(PR) = FRc + (0.9 − FRc)(PbR − PR)/(PbR − 0.1f'cAg), el FR que cumple FR = FR(FR·Pn) es
    /// FR* = (FRc + k·PbR)/(1 + k·Pn), con k = (0.9 − FRc)/(PbR − 0.1f'cAg). Se usa el menor de
    /// FR* y el de la tabla.
    /// </para>
    /// <para>
    /// Con PR menor que 0.1f'cAg no aplica (lo dice el comentario, que cita por error 3.8.2.7): sale
    /// solo, porque ahí la recta da más de 0.9. Si PbR no pasa de 0.1f'cAg la interpolación no
    /// tiene sentido (la recta subiría hacia las compresiones grandes) y se usa la tabla sola.
    /// </para>
    /// </remarks>
    public double FactorParaSeccionAsimetrica(double frTabla, double pn, double pnBalanceada)
    {
        var frc = FRCompresion;
        var pbr = frc * pnBalanceada;
        var p10 = 0.1 * Concreto.Fc * Ag;

        if (pn <= 0 || double.IsInfinity(pbr) || pbr <= p10)
        {
            return frTabla;
        }

        var k = (FactoresDeResistencia.ControladaPorTension - frc) / (pbr - p10);
        var tope = Math.Clamp((frc + (k * pbr)) / (1 + (k * pn)), frc, FactoresDeResistencia.ControladaPorTension);
        return Math.Min(frTabla, tope);
    }

    /// <summary>La superficie de interacción (nominal, de diseño y probable).</summary>
    /// <param name="meridianos">Cuántas inclinaciones del eje neutro (72: cada 5°).</param>
    public SuperficieDeInteraccion Superficie(int meridianos = 72) => new(this, meridianos);

    /// <summary>La desviación (−π, π] entre el ángulo de la excentricidad del estado y el pedido; NaN si no hay estado o momento.</summary>
    private static double Desviacion(EstadoDeLaSeccion? e, double objetivo)
    {
        if (e is null || e.MomentoResultante < 1e-9)
        {
            return double.NaN;
        }

        var d = Math.Atan2(e.Mx, e.My) - objetivo;

        while (d > Math.PI)
        {
            d -= 2 * Math.PI;
        }

        while (d <= -Math.PI)
        {
            d += 2 * Math.PI;
        }

        return d;
    }

    /// <summary>Bisección en θ entre dos ángulos donde la desviación cambia de signo.</summary>
    private EstadoDeLaSeccion? Afinar(double t1, double t2, double d1, double p, double objetivo, double factorFy)
    {
        var signo1 = Math.Sign(d1);

        for (var i = 0; i < 40; i++)
        {
            var tm = (t1 + t2) / 2;
            var dm = Desviacion(EstadoConCarga(tm, p, factorFy), objetivo);

            if (double.IsNaN(dm))
            {
                return null;
            }

            if (Math.Sign(dm) == signo1 && dm != 0)
            {
                t1 = tm;
            }
            else
            {
                t2 = tm;
            }
        }

        return EstadoConCarga((t1 + t2) / 2, p, factorFy);
    }

    /// <summary>¿El concreto y las barras son simétricos respecto de los ejes x y y que pasan por el centroide?</summary>
    private bool DoblementeSimetrica()
    {
        var c = Forma.Centroide;
        var tol = 1e-6 * Math.Max(1.0, Math.Max(Forma.AnchoX, Forma.AltoY));
        return Simetrica(p => new PuntoXY((2 * c.X) - p.X, p.Y), tol) && Simetrica(p => new PuntoXY(p.X, (2 * c.Y) - p.Y), tol);
    }

    private bool Simetrica(Func<PuntoXY, PuntoXY> reflejo, double tol)
    {
        bool Cerca(PuntoXY a, PuntoXY b) => Math.Abs(a.X - b.X) <= tol && Math.Abs(a.Y - b.Y) <= tol;

        bool Figuras(IReadOnlyList<IFiguraDeConcreto> lista)
        {
            var vertices = lista.OfType<PoligonoDeConcreto>().SelectMany(f => f.Vertices).ToList();
            var circulos = lista.OfType<CirculoDeConcreto>().ToList();
            return lista.All(f => f switch
            {
                PoligonoDeConcreto pol => pol.Vertices.All(v => vertices.Any(w => Cerca(reflejo(v), w))),
                CirculoDeConcreto cir => circulos.Any(o => Math.Abs(o.Radio - cir.Radio) <= tol && Cerca(reflejo(cir.Centro), o.Centro)),
                _ => false
            });
        }

        return Figuras(Forma.Llenos) && Figuras(Forma.Huecos)
            && Barras.All(b => Barras.Any(o => Math.Abs(o.Area - b.Area) <= 1e-9 && Cerca(reflejo(new PuntoXY(b.X, b.Y)), new PuntoXY(o.X, o.Y))));
    }
}
