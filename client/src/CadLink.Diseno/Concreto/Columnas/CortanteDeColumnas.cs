namespace CadLink.Diseno.Concreto.Columnas;

// ============================================================================
//  FUERZA CORTANTE EN COLUMNAS (NTC-Concreto 2023, 5.5, 6.4.3.2, 6.4.4.4.5, 7.4.2.1, 7.4.3,
//  8.4.6 y 3.8.2.8.1)
//
//  LA FUERZA DE DISEÑO
//    - Ductilidad baja: la del análisis, Vu, en cada combinación.
//    - Media (7.4.2.1.1) y alta (8.4.6.1.1): la de capacidad, Ve: los momentos probables Mpr
//      (1.25fy, FR = 1; 8.2.4) de los dos extremos, del mismo sentido, entre la altura libre. Cada
//      Mpr es el mayor que da la sección dentro del intervalo de cargas axiales de las combinaciones
//      con sismo («la carga axial de diseño que conduzca al mayor momento flexionante resistente»).
//      Ve = (Mpr⁺ + Mpr⁻)/H: en una sección simétrica es 2Mpr/H; en una asimétrica, un extremo
//      trabaja con el momento positivo y el otro con el negativo, porque la columna se deforma en
//      curvatura doble. Ve no necesita pasar del que dan las vigas que llegan a los nudos con su Mpr
//      (dato opcional) y nunca es menor que el Vu del análisis.
//    - El programa original tomaba el menor de 2Mn/hn y el sismo × 2.5 en muros y dual I (E.060
//      21.4.3): eso no existe en la NTC y se quitó.
//
//  LA RESISTENCIA: VR = FR(Vc + Vs) (ec. 5.5.1.1) con
//    - Vc de la capa común con la carga axial de cada combinación (ecs. 5.5.3.1.1, Pu/6Ag ≤ 0.05f'c),
//      d = 0.8h y bw el ancho perpendicular (5.5.2.3.a; en circulares d = 0.8D y bw = D);
//    - Vc = 0 en la zona lo cuando Pu < Ag·f'c/20 y el cortante del sismo es al menos la mitad del
//      de diseño (7.4.3.1 en media, 8.4.6.2.1 en alta). 8.4.6.2.1 lo dice «a lo largo de lo»; 7.4.3.1
//      no dice dónde y se aplica igual, como el ACI 318-19 18.7.6.2.1. El límite de la sección
//      (5.5.2.2) se revisa con el Vc de la ecuación: anular Vc no permite achicarla;
//    - Vs = Av·fyt·d/s (ec. 5.5.3.6.1.b) con las ramas paralelas al cortante y fyt ≤ 4 200 (5 600 en
//      marcos de ductilidad alta, tabla 2.4.2.2.4.a);
//    - FR = 0.75 (tabla 3.8.2.1.b), o 0.60 en alta si Vn es menor que el cortante asociado a la
//      resistencia nominal a flexión con las cargas axiales del sismo (3.8.2.8.1).
//
//  LOS LÍMITES: Av,mín de 6.4.3.2.1 en toda columna, y la separación de la tabla 6.4.4.4.5.1 (d/2 y
//  60 cm, o d/4 y 30 cm si Vs pasa de 1.1√f'c·bw·d) cuando hace falta acero por cortante.
//
//  Adaptado de motor/columnas/cortante.py (cortante_diseno, gobernante, resistencia) de STRUCTURAL
//  DESIGN (© 2026 Luis Maldonado de la Torre, licencia MIT; ver AGRADECIMIENTOS.md). Las ecuaciones
//  son las de la NTC-Concreto 2023.
// ============================================================================

/// <summary>La dirección de la fuerza cortante.</summary>
public enum DireccionDeCortante
{
    /// <summary>Vx, paralela a x: la resisten las ramas paralelas a x y va con la flexión My.</summary>
    X,

    /// <summary>Vy, paralela a y: va con la flexión Mx.</summary>
    Y
}

/// <summary>La revisión por cortante de una columna en una dirección.</summary>
/// <param name="Direccion">La dirección.</param>
/// <param name="Bw">Ancho del alma, perpendicular al cortante, cm.</param>
/// <param name="D">Peralte efectivo, 0.8 de la dimensión paralela al cortante, cm.</param>
/// <param name="Av">Área de las ramas paralelas al cortante en una separación, cm².</param>
/// <param name="MprPositivo">Mpr en el sentido positivo (0 en ductilidad baja), kg-cm.</param>
/// <param name="MprNegativo">Mpr en el sentido negativo, en magnitud, kg-cm.</param>
/// <param name="Ve">El cortante de capacidad (Mpr⁺ + Mpr⁻)/H, limitado por las vigas si se dio, kg (0 en baja).</param>
/// <param name="Combinacion">La combinación que gobierna.</param>
/// <param name="VDiseno">La fuerza cortante de diseño de esa combinación, kg.</param>
/// <param name="VcEnLo">Vc en la zona confinada (cero si se desprecia), kg.</param>
/// <param name="VcFuera">Vc fuera de lo, kg.</param>
/// <param name="VcNulo">Se despreció Vc en lo (7.4.3.1, 8.4.6.2.1).</param>
/// <param name="FR">El factor de resistencia.</param>
/// <param name="VREnLo">VR con la separación de lo, kg.</param>
/// <param name="VRFuera">VR con la separación central, kg.</param>
/// <param name="SeparacionRequeridaEnLo">La separación que pide la resistencia en lo, cm (infinita si basta el concreto).</param>
/// <param name="SeparacionRequeridaFuera">La que pide fuera de lo, cm.</param>
public sealed record CortanteDeColumna(
    DireccionDeCortante Direccion, double Bw, double D, double Av, double MprPositivo, double MprNegativo, double Ve,
    string Combinacion, double VDiseno, double VcEnLo, double VcFuera, bool VcNulo, double FR, double VREnLo, double VRFuera,
    double SeparacionRequeridaEnLo, double SeparacionRequeridaFuera);

/// <summary>El cortante de capacidad de una dirección (8.4.6.1.1): no depende del refuerzo transversal.</summary>
/// <param name="Aplica">Hay diseño por capacidad: ductilidad media o alta, combinaciones con sismo y altura libre.</param>
/// <param name="MprPositivo">Mpr máximo en el sentido positivo dentro del intervalo de Pu con sismo, kg-cm.</param>
/// <param name="MprNegativo">Mpr máximo en el sentido negativo, en magnitud, kg-cm.</param>
/// <param name="Ve">(Mpr⁺ + Mpr⁻)/H, limitado por las vigas si se dio, kg.</param>
/// <param name="CortantePorMn">(Mn⁺ + Mn⁻)/H con los Mn máximos, kg: el de 3.8.2.8.1 en alta (0 en las demás).</param>
public sealed record CapacidadACortante(bool Aplica, double MprPositivo, double MprNegativo, double Ve, double CortantePorMn);

/// <summary>La revisión por cortante de columnas.</summary>
public static class CortanteDeColumnas
{
    /// <summary>El cortante de capacidad de la columna en una dirección (7.4.2.1.1 y 8.4.6.1.1).</summary>
    public static CapacidadACortante Capacidad(ColumnaDeConcreto columna, SuperficieDeInteraccion superficie, DireccionDeCortante direccion)
    {
        var ductilidad = columna.Ductilidad;
        var sismicas = columna.Combinaciones.Where(k => k.ConSismo).ToList();

        if (ductilidad == Ductilidad.Baja || sismicas.Count == 0 || columna.AlturaLibre <= 0)
        {
            return new CapacidadACortante(false, 0, 0, 0, 0);
        }

        var eje = direccion == DireccionDeCortante.X ? EjeDeFlexion.Y : EjeDeFlexion.X;
        var pMin = sismicas.Min(k => k.Pu);
        var pMax = sismicas.Max(k => k.Pu);
        var mprMas = superficie.MomentoMaximoEnIntervalo(pMin, pMax, eje, 1, TipoDeResistencia.Probable);
        var mprMenos = superficie.MomentoMaximoEnIntervalo(pMin, pMax, eje, -1, TipoDeResistencia.Probable);
        var ve = (mprMas + mprMenos) / columna.AlturaLibre;
        var limite = direccion == DireccionDeCortante.X ? columna.CortanteMaximoPorVigasX : columna.CortanteMaximoPorVigasY;

        if (limite is double porVigas && porVigas > 0)
        {
            ve = Math.Min(ve, porVigas);
        }

        var vMn = 0.0;

        if (ductilidad == Ductilidad.Alta)
        {
            var mnMas = superficie.MomentoMaximoEnIntervalo(pMin, pMax, eje, 1, TipoDeResistencia.Nominal);
            var mnMenos = superficie.MomentoMaximoEnIntervalo(pMin, pMax, eje, -1, TipoDeResistencia.Nominal);
            vMn = (mnMas + mnMenos) / columna.AlturaLibre;
        }

        return new CapacidadACortante(true, mprMas, mprMenos, ve, vMn);
    }

    /// <summary>
    /// El ancho del alma y el peralte efectivo para el cortante en una dirección (5.5.2.3): en la
    /// rectangular, bw es la dimensión perpendicular y d = 0.8 de la paralela; en la circular,
    /// bw = D y d = 0.8D; en la T y la L, el brazo más largo en esa dirección (5.5.2.1: el ancho del
    /// alma), sin contar el otro brazo.
    /// </summary>
    public static (double Bw, double D) AnchoYPeralte(ArmadoDeColumna armado, DireccionDeCortante direccion)
    {
        if (armado.Forma == FormaDeColumna.Circular)
        {
            return (armado.B, 0.8 * armado.B);
        }

        var brazo = direccion == DireccionDeCortante.X ? armado.Brazos.MaxBy(b => b.Ancho)! : armado.Brazos.MaxBy(b => b.Alto)!;
        return direccion == DireccionDeCortante.X ? (brazo.Alto, 0.8 * brazo.Ancho) : (brazo.Ancho, 0.8 * brazo.Alto);
    }

    /// <summary>
    /// La cuantía del acero de tensión para la ec. 5.5.3.1.1.b: el acero de la mitad de la sección
    /// opuesta a la cara comprimida (el menor de los dos lados) entre bw·d.
    /// </summary>
    public static double CuantiaDeTension(ArmadoDeColumna armado, DireccionDeCortante direccion, double bw, double d)
    {
        var s = armado.Seccion;
        var centro = s.Forma.Centroide;
        double Coordenada(BarraDeSeccion b) => direccion == DireccionDeCortante.X ? b.X - centro.X : b.Y - centro.Y;
        var negativo = s.Barras.Where(b => Coordenada(b) < -1e-6).Sum(b => b.Area);
        var positivo = s.Barras.Where(b => Coordenada(b) > 1e-6).Sum(b => b.Area);
        return Math.Min(negativo, positivo) / (bw * d);
    }

    /// <summary>
    /// Revisa el cortante de la columna en una dirección y agrega sus revisiones a
    /// <paramref name="destino"/>.
    /// </summary>
    /// <param name="columna">La columna con sus combinaciones.</param>
    /// <param name="superficie">Su superficie de interacción (para Mpr y Mn).</param>
    /// <param name="arreglo">Las ramas que da el refuerzo transversal.</param>
    /// <param name="transversal">Las separaciones.</param>
    /// <param name="direccion">La dirección del cortante.</param>
    /// <param name="destino">Donde se agregan las revisiones; null para solo calcular.</param>
    /// <param name="capacidadDada">El cortante de capacidad ya calculado (no depende de los estribos); si no, se calcula.</param>
    public static CortanteDeColumna Revisar(
        ColumnaDeConcreto columna, SuperficieDeInteraccion superficie, ArregloTransversal arreglo, RefuerzoTransversal transversal,
        DireccionDeCortante direccion, ResultadoDeRevision? destino, CapacidadACortante? capacidadDada = null)
    {
        var armado = columna.Armado;
        var c = armado.Seccion.Concreto;
        var ductilidad = columna.Ductilidad;
        var (bw, d) = AnchoYPeralte(armado, direccion);
        var av = direccion == DireccionDeCortante.X ? arreglo.AreaParaCortanteX : arreglo.AreaParaCortanteY;
        var fyt = ReglasDeColumnas.FytDeCortante(armado.Seccion.Acero, ductilidad);
        var rho = CuantiaDeTension(armado, direccion, bw, d);
        var ag = armado.Seccion.Ag;
        var nombre = direccion == DireccionDeCortante.X ? "x" : "y";
        var cap = capacidadDada ?? Capacidad(columna, superficie, direccion);
        var capacidad = cap.Aplica;
        var mprMas = cap.MprPositivo;
        var mprMenos = cap.MprNegativo;
        var ve = cap.Ve;
        var vMn = cap.CortantePorMn;

        var so = transversal.SeparacionConfinada;
        var s = transversal.SeparacionCentral;
        CortanteDeColumna? peor = null;
        var peorIndice = double.NegativeInfinity;
        var limiteDeSeccion = 0.0;
        var vcDeEcuacion = 0.0;
        var peorLimite = double.NegativeInfinity;

        foreach (var k in columna.Combinaciones.DefaultIfEmpty(new CombinacionDeColumna { Nombre = "sin combinaciones" }))
        {
            var vu = Math.Abs(direccion == DireccionDeCortante.X ? k.Vux : k.Vuy);
            var demanda = capacidad && k.ConSismo ? Math.Max(ve, vu) : vu;
            var vc = CortanteUnaDireccion.ConRefuerzoMinimo(c, bw, d, rho, k.Pu, ag).Vc;
            var nulo = capacidad && k.ConSismo && k.Pu < ag * c.Fc / 20.0 && ve >= 0.5 * demanda;
            var vcLo = nulo ? 0.0 : vc;
            var vsLo = CortanteUnaDireccion.Vs(av, fyt, d, so);
            var vsFuera = CortanteUnaDireccion.Vs(av, fyt, d, s);
            var fr = FactoresDeResistencia.Cortante;

            if (ductilidad == Ductilidad.Alta && k.ConSismo && Math.Min(vcLo + vsLo, vc + vsFuera) < vMn)
            {
                fr = 0.60;
            }

            var vrLo = fr * (vcLo + vsLo);
            var vrFuera = fr * (vc + vsFuera);
            var indice = Math.Max(Indice(demanda, vrLo), Indice(demanda, vrFuera));
            var sLo = SeparacionPorResistencia(demanda, vcLo, av, fyt, d, fr);
            var sFuera = SeparacionPorResistencia(demanda, vc, av, fyt, d, fr);
            var r = new CortanteDeColumna(direccion, bw, d, av, mprMas, mprMenos, ve, k.Nombre, demanda, vcLo, vc, nulo, fr,
                vrLo, vrFuera, sLo, sFuera);

            if (indice > peorIndice)
            {
                peorIndice = indice;
                peor = r;
            }

            // El límite de la sección (5.5.2.2), con el Vc de la ecuación.
            var tope = FactoresDeResistencia.Cortante * (vc + (2.2 * c.RaizFcCortante * bw * d));

            if (demanda / tope > peorLimite)
            {
                peorLimite = demanda / tope;
                limiteDeSeccion = demanda;
                vcDeEcuacion = vc;
            }
        }

        var resultado = peor!;

        if (destino is null)
        {
            return resultado;
        }

        var inciso = ductilidad switch
        {
            Ductilidad.Alta => "5.5.1.1, 8.4.6 y 3.8.2.8.1",
            Ductilidad.Media => "5.5.1.1, 7.4.2.1.1 y 7.4.3.1",
            _ => "5.5.1.1 y 5.5.3.1"
        };

        var origen = capacidad
            ? $"Ve = (Mpr⁺ + Mpr⁻)/H = ({resultado.MprPositivo:0} + {resultado.MprNegativo:0})/{columna.AlturaLibre:0.#} = {resultado.Ve:0} kg (8.4.6.1.1), nunca menor que Vu"
            : "Vu del análisis";

        destino.Agregar(Revision.Resistencia($"Cortante en {nombre}, zona confinada (lo)", ReglasDeColumnas.Inciso(inciso),
            resultado.VDiseno, resultado.VREnLo, "kg",
            $"{resultado.Combinacion}: {origen}; VR = {resultado.FR:0.00}(Vc + Av·fyt·d/s) con Vc = {resultado.VcEnLo:0}"
            + (resultado.VcNulo ? " (se desprecia: Pu < Ag·f'c/20 y el sismo da al menos la mitad del cortante)" : string.Empty)
            + $", Av = {av:0.00} cm², d = {d:0.0} cm, s = {so:0.#} cm"));

        destino.Agregar(Revision.Resistencia($"Cortante en {nombre}, fuera de lo", ReglasDeColumnas.Inciso(inciso),
            resultado.VDiseno, resultado.VRFuera, "kg",
            $"{resultado.Combinacion}: VR = {resultado.FR:0.00}(Vc + Av·fyt·d/s) con Vc = {resultado.VcFuera:0} y s = {s:0.#} cm"));

        // La capa común cita «NTC-Concreto 5.5.2.2», sin el año; aquí se pone en el formato de la guía.
        destino.Agregar(CortanteUnaDireccion.LimiteDeLaSeccion(limiteDeSeccion, vcDeEcuacion, c, bw, d) with
        {
            Concepto = $"Dimensiones de la sección por cortante en {nombre}",
            Clausula = ReglasDeColumnas.Inciso("5.5.2.2")
        });

        var avMin = ReglasDeColumnas.AvMinimoEntreS(c, bw, fyt) * Math.Max(so, s);
        destino.Agregar(Revision.Minimo($"Refuerzo mínimo por cortante en {nombre}", ReglasDeColumnas.Inciso("6.4.3.2.1"),
            av, avMin, "cm²", $"el mayor de 0.2√f'c y 3.5 por bw·s/fyt, con bw = {bw:0.#} cm y s = {Math.Max(so, s):0.#} cm"));

        // Tabla 6.4.4.4.5.1: solo si hace falta acero por cortante.
        if (resultado.VDiseno > resultado.FR * resultado.VcFuera)
        {
            var vsRequerido = (resultado.VDiseno / resultado.FR) - resultado.VcFuera;
            var alto = vsRequerido > 1.1 * c.RaizFcCortante * bw * d;
            destino.Agregar(Revision.Maximo($"Separación por cortante en {nombre}", ReglasDeColumnas.Inciso("6.4.4.4.5.1"),
                s, ReglasDeColumnas.SeparacionPorCortante(d, alto), "cm",
                alto ? "Vs > 1.1√f'c·bw·d: d/4 y 30 cm" : "d/2 y 60 cm"));
        }

        return resultado;
    }

    /// <summary>s = FR·Av·fyt·d/(V − FR·Vc), cm; infinita si el concreto basta.</summary>
    private static double SeparacionPorResistencia(double v, double vc, double av, double fyt, double d, double fr)
    {
        var falta = v - (fr * vc);
        return falta <= 0 ? double.PositiveInfinity : fr * av * fyt * d / falta;
    }

    private static double Indice(double demanda, double resistencia) =>
        resistencia > 1e-12 ? demanda / resistencia : (demanda > 1e-12 ? double.PositiveInfinity : 0.0);
}
