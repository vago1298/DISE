namespace CadLink.Diseno.Concreto.Columnas;

// ============================================================================
//  LOS NUDOS: COLUMNA FUERTE–VIGA DÉBIL Y CORTANTE EN LA UNIÓN (NTC-Concreto 2023, 6.4.2.2,
//  7.4.2.2, 8.4.3, 6.9, 7.9 y 8.5)
//
//  COLUMNA FUERTE–VIGA DÉBIL. La suma de las resistencias nominales a flexión de las columnas
//  arriba y abajo del nudo (fy y FR = 1, con la carga axial factorizada que dé el MENOR momento)
//  contra la de las vigas que llegan, en el plano de análisis y para los dos sentidos del sismo:
//    - baja (6.4.2.2.2):  ΣMnc > ΣMnb, con las vigas nominales (fy, FR = 1);
//    - media (7.4.2.2.2): ΣMnc ≥ 1.2ΣMnb;
//    - alta (8.4.3.2):    ΣMnc ≥ 1.2ΣMprb, con las vigas probables (1.25fy, FR = 1) y la losa en el
//      ancho efectivo de 8.5.2.2 si queda a tensión. Si no cumple, las columnas de ese nudo no
//      cuentan para la resistencia ni la rigidez laterales y deben cumplir 7.4 (8.4.3.3).
//  No se revisa donde la columna no sigue arriba del nudo y su Pu con sismo es menor que Ag·f'c/10
//  (6.4.2.2.1, 7.4.2.2.1, 8.4.3.1). Los momentos de las columnas se oponen a los de las vigas: con el
//  marco desplazado en un sentido, la columna de abajo tiene en el nudo un momento de un signo y la
//  de arriba, del otro (las dos en curvatura doble). En secciones asimétricas eso importa: en un
//  sentido cuenta Mn⁺ abajo y Mn⁻ arriba, y al revés en el otro.
//  La resistencia de las vigas llega como dato (la calcula el módulo de vigas: Mn, o Mpr con
//  VigaDeConcreto.MomentoProbable).
//
//  CORTANTE EN EL NUDO. Vuj = T + C − Vcol en cada dirección y cada sentido, con las fuerzas de las
//  barras de las vigas a 1.25fy en media y alta (8.5.2.1, 8.5.5.1, 7.9.2.7.1) y a fy en baja (con la
//  resistencia nominal Mn, 6.9.4.2.3), y Vcol el cortante de la columna congruente con esos
//  momentos. VRj = coeficiente·FR·λ√f'c·Aj con la tabla 6.9.5.2.1 (baja y media, FR = 0.75) o la
//  8.5.5.3 (alta, FR = 0.85 por 3.8.2.8.4), según la columna y la viga sean continuas y el nudo
//  esté confinado por vigas transversales; Aj = h·b, con b el menor de (bv + bc)/2, bv + h y bc
//  (6.9.5.2.2). Además, en alta, el peralte del nudo contra el diámetro de las barras de las vigas
//  (8.5.2.5) y las excentricidades (8.5.5.5; 7.9.2.7.3 en media).
//
//  El programa original no tenía ni columna fuerte–viga débil ni cortante en el nudo (sección 4.2
//  de la revisión técnica): escrito desde cero con la NTC-Concreto 2023.
// ============================================================================

/// <summary>Una columna que llega a un nudo: su superficie y las cargas axiales de las combinaciones con sismo.</summary>
public sealed class ColumnaEnNudo
{
    /// <summary>La superficie de interacción de la columna.</summary>
    public required SuperficieDeInteraccion Superficie { get; init; }

    /// <summary>Pu de las combinaciones con sismo, kg (compresión positiva).</summary>
    public IReadOnlyList<double> CargasAxiales { get; init; } = Array.Empty<double>();
}

/// <summary>Un nudo de marco para revisar columna fuerte–viga débil.</summary>
public sealed class NudoDeMarco
{
    /// <summary>Cómo se llama en la memoria.</summary>
    public string Nombre { get; init; } = "Nudo";

    /// <summary>El grado de ductilidad del marco.</summary>
    public Ductilidad Ductilidad { get; init; } = Ductilidad.Alta;

    /// <summary>La flexión de las columnas en el plano de análisis (vigas paralelas a y: Mx).</summary>
    public EjeDeFlexion Eje { get; init; } = EjeDeFlexion.X;

    /// <summary>La columna de abajo del nudo.</summary>
    public ColumnaEnNudo? ColumnaInferior { get; init; }

    /// <summary>La columna de arriba (null si no sigue: azotea).</summary>
    public ColumnaEnNudo? ColumnaSuperior { get; init; }

    /// <summary>
    /// Sentido positivo: la columna de abajo queda con momento positivo en el nudo (el de arriba,
    /// negativo). Suma de las resistencias de las vigas en ese sentido, kg-cm: ΣMnb en baja y media,
    /// ΣMprb en alta.
    /// </summary>
    public double VigasSentidoPositivo { get; init; }

    /// <summary>Lo mismo para el sentido negativo, kg-cm.</summary>
    public double VigasSentidoNegativo { get; init; }
}

/// <summary>Un nudo para revisar su fuerza cortante en una dirección.</summary>
public sealed class NudoACortante
{
    /// <summary>Cómo se llama en la memoria.</summary>
    public string Nombre { get; init; } = "Nudo";

    /// <summary>El grado de ductilidad.</summary>
    public Ductilidad Ductilidad { get; init; } = Ductilidad.Alta;

    /// <summary>El concreto del nudo.</summary>
    public required MaterialConcreto Concreto { get; init; }

    /// <summary>El acero de las vigas.</summary>
    public MaterialAcero Acero { get; init; } = new();

    /// <summary>h: la dimensión de la columna paralela al cortante (el peralte del nudo), cm.</summary>
    public double PeralteDelNudo { get; init; }

    /// <summary>bc: la dimensión de la columna perpendicular al cortante, cm.</summary>
    public double AnchoDeColumna { get; init; }

    /// <summary>bv: el ancho de las vigas que generan el cortante, cm.</summary>
    public double AnchoDeViga { get; init; }

    /// <summary>Acero superior de la viga izquierda (con las barras de losa del ancho efectivo en alta, 8.5.2.2), cm².</summary>
    public double AsSuperiorIzquierda { get; init; }

    /// <summary>Acero inferior de la viga izquierda, cm².</summary>
    public double AsInferiorIzquierda { get; init; }

    /// <summary>Acero superior de la viga derecha, cm².</summary>
    public double AsSuperiorDerecha { get; init; }

    /// <summary>Acero inferior de la viga derecha, cm².</summary>
    public double AsInferiorDerecha { get; init; }

    /// <summary>
    /// El cortante de la columna congruente con las resistencias de las vigas, kg. Si no se da, se
    /// toma ΣM de las vigas entre la altura de entrepiso (puntos de inflexión a media altura).
    /// </summary>
    public double? CortanteDeColumna { get; init; }

    /// <summary>La suma de los momentos de las vigas en el nudo (Mpr en media y alta, Mn en baja), kg-cm, para Vcol.</summary>
    public double MomentosDeVigas { get; init; }

    /// <summary>La altura de entrepiso entre ejes, cm, para Vcol.</summary>
    public double AlturaDeEntrepiso { get; init; }

    /// <summary>La columna es continua arriba del nudo, o se extiende según 6.9.5.2.3.</summary>
    public bool ColumnaContinua { get; init; } = true;

    /// <summary>Hay vigas a los dos lados en la dirección del cortante, o la viga se extiende según 6.9.5.2.4 (8.5.5.3.a y b en alta).</summary>
    public bool VigaContinua { get; init; } = true;

    /// <summary>El nudo está confinado por vigas transversales (6.9.5.2.5 en baja y media; 8.5.5.3.a y b en alta).</summary>
    public bool ConfinadoPorVigasTransversales { get; init; }

    /// <summary>El peralte de la viga más alta que genera cortante, cm (8.5.2.5.d, 6.9.3.1).</summary>
    public double PeralteDeViga { get; init; }

    /// <summary>El diámetro de la barra más gruesa de las vigas que pasa por el nudo, cm (8.5.2.5).</summary>
    public double DiametroDeBarraDeViga { get; init; }

    /// <summary>
    /// Pu/(Ag·f'c) ≥ 0.3 en la columna de arriba, o los muros resisten más de la mitad de la fuerza
    /// sísmica: el peralte del nudo puede ser 15db en vez de 20db (8.5.2.5.1).
    /// </summary>
    public bool CompresionAltaOMuros { get; init; }

    /// <summary>Excentricidad entre el eje de la viga y el centroide de la columna, cm.</summary>
    public double Excentricidad { get; init; }
}

/// <summary>Lo que resulta de revisar un nudo.</summary>
public sealed class ResultadoDeNudo : ResultadoDeRevision
{
    /// <summary>ΣMnc en el sentido positivo, kg-cm.</summary>
    public double SumaColumnasPositivo { get; init; }

    /// <summary>ΣMnc en el sentido negativo, kg-cm.</summary>
    public double SumaColumnasNegativo { get; init; }

    /// <summary>El factor sobre las vigas: 1.0 en baja, 1.2 en media y alta.</summary>
    public double Factor { get; init; }

    /// <summary>El cortante de diseño del nudo (el mayor de los dos sentidos), kg.</summary>
    public double Vuj { get; init; }

    /// <summary>La resistencia de diseño del nudo, kg.</summary>
    public double VRj { get; init; }

    /// <summary>Aj, cm².</summary>
    public double AreaEfectiva { get; init; }

    /// <summary>El coeficiente de la tabla (en kg y cm).</summary>
    public double Coeficiente { get; init; }
}

/// <summary>Las revisiones de los nudos.</summary>
public static class NudosDeColumnas
{
    /// <summary>El factor de columna fuerte–viga débil: 1.0 en baja (6.4.2.2.2), 1.2 en media y alta (7.4.2.2.2, 8.4.3.2).</summary>
    public static double FactorDeColumnaFuerte(Ductilidad d) => d == Ductilidad.Baja ? 1.0 : 1.2;

    /// <summary>El inciso de columna fuerte–viga débil.</summary>
    public static string IncisoDeColumnaFuerte(Ductilidad d) => d switch
    {
        Ductilidad.Alta => "8.4.3.2",
        Ductilidad.Media => "7.4.2.2.2",
        _ => "6.4.2.2.2"
    };

    /// <summary>Revisa columna fuerte–viga débil en los dos sentidos del sismo.</summary>
    public static ResultadoDeNudo ColumnaFuerte(NudoDeMarco nudo)
    {
        var d = nudo.Ductilidad;
        var factor = FactorDeColumnaFuerte(d);
        var abajo = nudo.ColumnaInferior;
        var arriba = nudo.ColumnaSuperior;

        if (arriba is null && abajo is not null)
        {
            var s = abajo.Superficie.Seccion;
            var pu = abajo.CargasAxiales.DefaultIfEmpty(0).Max();

            if (pu < s.Ag * s.Concreto.Fc / 10.0)
            {
                var exento = new ResultadoDeNudo { Factor = factor };
                exento.Avisos.Add($"{nudo.Nombre}: la columna no sigue arriba y Pu = {pu:0} kg < Ag·f'c/10: no se revisa columna fuerte–viga débil "
                                  + "(6.4.2.2.1, 7.4.2.2.1, 8.4.3.1).");
                return exento;
            }
        }

        double Mn(ColumnaEnNudo? col, int signo) =>
            col is null ? 0.0 : col.Superficie.MomentoMinimoParaCargas(col.CargasAxiales.DefaultIfEmpty(0), nudo.Eje, signo, TipoDeResistencia.Nominal);

        var positivo = Mn(abajo, 1) + Mn(arriba, -1);
        var negativo = Mn(abajo, -1) + Mn(arriba, 1);
        var r = new ResultadoDeNudo { SumaColumnasPositivo = positivo, SumaColumnasNegativo = negativo, Factor = factor };
        var vigas = d == Ductilidad.Alta ? "ΣMprb (1.25fy, FR = 1)" : "ΣMnb (fy, FR = 1)";
        var nota = $"ΣMnc con fy, FR = 1 y la Pu que da el menor momento; contra {factor:0.0}·{vigas}"
                   + (d == Ductilidad.Alta ? ". Si no cumple, estas columnas no cuentan para la resistencia ni la rigidez laterales y deben cumplir 7.4 (8.4.3.3)" : string.Empty);

        r.Agregar(Revision.Minimo($"{nudo.Nombre}: columna fuerte–viga débil, sentido positivo", ReglasDeColumnas.Inciso(IncisoDeColumnaFuerte(d)),
            positivo, factor * nudo.VigasSentidoPositivo, "kg-cm", nota));
        r.Agregar(Revision.Minimo($"{nudo.Nombre}: columna fuerte–viga débil, sentido negativo", ReglasDeColumnas.Inciso(IncisoDeColumnaFuerte(d)),
            negativo, factor * nudo.VigasSentidoNegativo, "kg-cm", nota));

        if (d == Ductilidad.Baja)
        {
            r.Avisos.Add("En ductilidad baja la desigualdad es estricta (ΣMnc > ΣMnb): un empate exacto se da por cumplido dentro del redondeo.");
        }

        return r;
    }

    /// <summary>
    /// El coeficiente de VRj en kg y cm (sin FR ni λ): tabla 6.9.5.2.1 en baja y media, 8.5.5.3 en alta.
    /// </summary>
    /// <remarks>
    /// En la tabla 8.5.5.3 los valores en kg y cm (5.5, 4.5, 3.5 y 2.0) no son exactamente los del SI
    /// (1.7, 1.3, 1.0 y 0.67 por 3.19 dan 5.4, 4.2, 3.2 y 2.1): 4.5 y 3.5 quedan 8 y 10 % arriba. Se
    /// usan los de kg y cm, como pide la guía, y se avisa en el informe. La tabla 6.9.5.2.1 sí es
    /// congruente (2.0, 1.7, 1.3 y 1.0 → 6.4, 5.3, 4.0 y 3.2).
    /// </remarks>
    public static double CoeficienteDeNudo(Ductilidad d, bool columnaContinua, bool vigaContinua, bool confinado)
    {
        if (d == Ductilidad.Alta)
        {
            return (columnaContinua, vigaContinua) switch
            {
                (true, true) => confinado ? 5.5 : 4.5,
                (true, false) or (false, true) => confinado ? 4.5 : 3.5,
                _ => confinado ? 3.5 : 2.0
            };
        }

        return (columnaContinua, vigaContinua) switch
        {
            (true, true) => confinado ? 6.4 : 5.3,
            (true, false) or (false, true) => confinado ? 5.3 : 4.0,
            _ => confinado ? 4.0 : 3.2
        };
    }

    /// <summary>Aj = h·b con b el menor de (bv + bc)/2, bv + h y bc (6.9.5.2.2), cm².</summary>
    public static double AreaEfectivaDelNudo(double h, double bc, double bv) => h * Math.Min(Math.Min((bv + bc) / 2.0, bv + h), bc);

    /// <summary>Revisa la fuerza cortante del nudo en una dirección, en los dos sentidos.</summary>
    public static ResultadoDeNudo Cortante(NudoACortante n)
    {
        var d = n.Ductilidad;
        var c = n.Concreto;
        var alfa = d == Ductilidad.Baja ? 1.0 : 1.25;
        var fy = n.Acero.Fy;
        var vcol = n.CortanteDeColumna ?? (n.AlturaDeEntrepiso > 0 ? n.MomentosDeVigas / n.AlturaDeEntrepiso : 0.0);
        var sentido1 = (alfa * fy * (n.AsSuperiorIzquierda + n.AsInferiorDerecha)) - vcol;
        var sentido2 = (alfa * fy * (n.AsSuperiorDerecha + n.AsInferiorIzquierda)) - vcol;
        var vuj = Math.Max(sentido1, sentido2);
        var aj = AreaEfectivaDelNudo(n.PeralteDelNudo, n.AnchoDeColumna, n.AnchoDeViga);
        var coef = CoeficienteDeNudo(d, n.ColumnaContinua, n.VigaContinua, n.ConfinadoPorVigasTransversales);
        var fr = d == Ductilidad.Alta ? 0.85 : FactoresDeResistencia.Cortante;
        var lambda = d == Ductilidad.Alta ? 1.0 : c.Lambda;
        var vrj = coef * fr * lambda * Math.Sqrt(c.Fc) * aj;
        var tabla = d == Ductilidad.Alta ? "8.5.5.3" : "6.9.5.2.1";
        var r = new ResultadoDeNudo { Vuj = vuj, VRj = vrj, AreaEfectiva = aj, Coeficiente = coef, Factor = alfa };

        r.Agregar(Revision.Resistencia($"{n.Nombre}: fuerza cortante en el nudo", ReglasDeColumnas.Inciso(d switch
            {
                Ductilidad.Alta => "8.5.5, tabla 8.5.5.3 y 3.8.2.8.4",
                Ductilidad.Media => "7.9.2.7 y tabla 6.9.5.2.1",
                _ => "6.9.4.2 y tabla 6.9.5.2.1"
            }),
            vuj, vrj, "kg",
            $"Vuj = {alfa:0.00}fy·(As sup. + As inf.) − Vcol = {vuj:0} (Vcol = {vcol:0}); VRj = {coef:0.0}·{fr:0.00}·√f'c·Aj "
            + $"con Aj = {aj:0} cm² (tabla {tabla}: columna {(n.ColumnaContinua ? "continua" : "discontinua")}, viga "
            + $"{(n.VigaContinua ? "continua" : "en un lado")}, {(n.ConfinadoPorVigasTransversales ? "confinado" : "no confinado")})"));

        if (d == Ductilidad.Alta && n.DiametroDeBarraDeViga > 0)
        {
            var grado = n.Acero.Grado;
            var veces = n.CompresionAltaOMuros && grado < 56 ? 15.0 : grado >= 70 ? 32.0 : grado >= 56 ? 26.0 : 20.0;
            r.Agregar(Revision.Minimo($"{n.Nombre}: peralte del nudo contra las barras de las vigas", ReglasDeColumnas.Inciso("8.5.2.5 y 8.5.2.5.1"),
                n.PeralteDelNudo, Math.Max(veces * n.DiametroDeBarraDeViga, n.PeralteDeViga / 2), "cm",
                $"el mayor de {veces:0}db de la barra más gruesa y h/2 de la viga"));
        }

        if (d != Ductilidad.Baja)
        {
            var tope = d == Ductilidad.Alta ? n.AnchoDeColumna / 10 : n.AnchoDeColumna / 8;
            r.Agregar(Revision.Maximo($"{n.Nombre}: excentricidad de la viga", ReglasDeColumnas.Inciso(d == Ductilidad.Alta ? "8.5.5.5" : "7.9.2.7.3"),
                Math.Abs(n.Excentricidad), tope, "cm", d == Ductilidad.Alta ? "bc/10" : "bc/8"));
        }

        if (n.PeralteDeViga > 2 * n.PeralteDelNudo)
        {
            r.Avisos.Add($"{n.Nombre}: la viga mide más del doble del peralte de la columna; el nudo se diseña con puntales y tensores (6.9.3.1, 7.9.2.2).");
        }

        return r;
    }
}
