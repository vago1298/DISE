using System.Globalization;
using CadLink.Diseno.Concreto.Columnas;
using CadLink.Diseno.Concreto.Muros;

namespace CadLink.Diseno.Graficos;

// ============================================================================
//  LAS SECCIONES PARA EL DIAGRAMA: DE LAS TABLAS DE CADLINK A UNA SECCIÓN ARMADA
//
//  El diagrama se arma con una SeccionArmada del motor. Aquí se arma con lo que ya tiene la App:
//
//    - RECTANGULAR: la Base b (en x) y la Altura h (en y) de la tabla de secciones de concreto y las
//      varillas donde las pone la App (PosicionesDeLecho y PosicionesLaterales de MainWindow): x
//      desde la cara izquierda y y desde la cara de abajo, con su diámetro. Se pasan al centro de la
//      sección, que es donde el motor toma los momentos (el centroide).
//    - CIRCULAR: el diámetro y las varillas desde el centro; con zunchos (refuerzo helicoidal de
//      14.7.4) el FR de compresión es 0.75 en vez de 0.65 (tabla 3.8.2.2).
//    - POLIGONAL: las formas especiales L, T e irregular de la App, con el contorno y las varillas
//      en las mismas coordenadas (cm).
//    - MURO DE CONCRETO ARMADO: rectangular, T, L o C con SeccionesDeMuro (paños, malla vertical en
//      una o dos capas y elementos de borde), en los ejes locales del pier: x a lo largo del muro (el
//      eje 2), y el espesor (el eje 3).
//
//  El área de cada varilla sale de su diámetro (π·d²/4), que es lo mismo que el catálogo: el
//  catálogo también la calcula con el diámetro de n/8".
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>Una varilla como la da la tabla de CadLink: su centro y su diámetro, cm.</summary>
/// <param name="X">Abscisa del centro, cm.</param>
/// <param name="Y">Ordenada del centro, cm.</param>
/// <param name="Diametro">Diámetro, cm.</param>
public readonly record struct BarraDada(double X, double Y, double Diametro);

/// <summary>La forma en planta de un muro de concreto armado.</summary>
public enum FormaDeMuroDeConcreto
{
    /// <summary>Un solo paño, a lo largo de x.</summary>
    Rectangular,

    /// <summary>Alma a lo largo de x y patín a lo largo de y en su extremo (SeccionesDeMuro.T).</summary>
    T,

    /// <summary>Un brazo a lo largo de x y otro a lo largo de y, con la esquina en el origen (SeccionesDeMuro.L).</summary>
    L,

    /// <summary>Alma (respaldo) a lo largo de y y dos patines a lo largo de x (SeccionesDeMuro.C).</summary>
    C
}

/// <summary>
/// Lo que se captura de un muro de concreto armado para su diagrama, cm y kg/cm². Las varillas van
/// por su número en octavos de pulgada (4 = #4).
/// </summary>
/// <remarks>
/// La malla horizontal se toma igual a la vertical: en el diagrama solo cuenta porque las verticales
/// van por dentro de ella. Los elementos de borde llevan estribo (<see cref="EstriboDeBorde"/>, #3
/// si no se dice otro), que es lo que los separa de la cara; su separación no entra en el diagrama.
/// </remarks>
public sealed record DatosDeMuroDeConcreto
{
    /// <summary>Rectangular, T, L o C.</summary>
    public FormaDeMuroDeConcreto Forma { get; init; } = FormaDeMuroDeConcreto.Rectangular;

    /// <summary>
    /// Rectangular: el largo, en x. T: el largo total del alma, en x (con el patín). L: el largo
    /// total del brazo en x. C: el largo total del alma, en y (ver SeccionesDeMuro), cm.
    /// </summary>
    public double Largo { get; init; } = 300;

    /// <summary>El espesor del muro (del alma en la T y la C, del brazo en x en la L), cm.</summary>
    public double Espesor { get; init; } = 20;

    /// <summary>T y C: el largo total del patín (en la C, con el alma); L: el largo total del brazo en y, cm.</summary>
    public double LargoPatin { get; init; }

    /// <summary>El espesor del patín (del brazo en y en la L), cm; cero = el mismo del muro.</summary>
    public double EspesorPatin { get; init; }

    /// <summary>La varilla vertical de la malla, en octavos (4 = #4).</summary>
    public double VarillaVertical { get; init; } = 4;

    /// <summary>La separación de las verticales, cm.</summary>
    public double SeparacionVertical { get; init; } = 20;

    /// <summary>Capas de malla: 1 al centro del espesor o 2, una junto a cada cara.</summary>
    public int Capas { get; init; } = 2;

    /// <summary>Elementos de borde en los extremos libres (y en las esquinas y el encuentro en la T, la L y la C).</summary>
    public bool ConBordes { get; init; }

    /// <summary>Largo de cada elemento de borde a lo largo de su paño, desde la cara del muro, cm.</summary>
    public double LongitudDeBorde { get; init; } = 40;

    /// <summary>La varilla de los elementos de borde, en octavos.</summary>
    public double VarillaDeBorde { get; init; } = 6;

    /// <summary>Posiciones de varillas de cada elemento de borde a lo largo del paño (columnas).</summary>
    public int BarrasDeBordeAlLargo { get; init; } = 3;

    /// <summary>Posiciones de varillas de cada elemento de borde en el espesor (filas).</summary>
    public int BarrasDeBordeEnElEspesor { get; init; } = 2;

    /// <summary>El estribo de los elementos de borde, en octavos (3 = #3); cero = varillas sin estribo.</summary>
    public double EstriboDeBorde { get; init; } = 3;

    /// <summary>f'c, kg/cm².</summary>
    public double Fc { get; init; } = 250;

    /// <summary>fy, kg/cm².</summary>
    public double Fy { get; init; } = 4200;

    /// <summary>Recubrimiento libre a la varilla más exterior (la horizontal o el estribo del borde), cm.</summary>
    public double Recubrimiento { get; init; } = 3;

    /// <summary>El espesor del patín que se usa: el suyo o, si es cero, el del muro, cm.</summary>
    public double EspesorDelPatin => EspesorPatin > 0 ? EspesorPatin : Espesor;

    /// <summary>Cuántas varillas lleva cada elemento de borde: las del perímetro de su arreglo.</summary>
    public int BarrasPorBorde =>
        (2 * Math.Max(2, BarrasDeBordeAlLargo)) + (2 * Math.Max(0, Math.Max(2, BarrasDeBordeEnElEspesor) - 2));

    /// <summary>«Muro de concreto armado rectangular 300 × 20 cm · V #4@20, 2 capas · bordes 40 cm con 6 #6».</summary>
    public string Descripcion
    {
        get
        {
            var forma = Forma switch
            {
                FormaDeMuroDeConcreto.T => $"en T: alma {Cm(Largo)} × {Cm(Espesor)} cm, patín {Cm(LargoPatin)} × {Cm(EspesorDelPatin)} cm",
                FormaDeMuroDeConcreto.L => $"en L: brazo en x {Cm(Largo)} × {Cm(Espesor)} cm, brazo en y {Cm(LargoPatin)} × {Cm(EspesorDelPatin)} cm",
                FormaDeMuroDeConcreto.C => $"en C: alma {Cm(Largo)} × {Cm(Espesor)} cm, patines {Cm(LargoPatin)} × {Cm(EspesorDelPatin)} cm",
                _ => $"rectangular {Cm(Largo)} × {Cm(Espesor)} cm"
            };
            var malla = $"V {Nombre(VarillaVertical)}@{Cm(SeparacionVertical)}, {Capas.ToString(CultureInfo.InvariantCulture)} {(Capas == 1 ? "capa" : "capas")}";
            var bordes = ConBordes
                ? $" · bordes {Cm(LongitudDeBorde)} cm con {BarrasPorBorde.ToString(CultureInfo.InvariantCulture)} {Nombre(VarillaDeBorde)}"
                : string.Empty;
            return $"Muro de concreto armado {forma} · {malla}{bordes}";
        }
    }

    private static string Cm(double v) => v.ToString("0.#", CultureInfo.InvariantCulture);

    private static string Nombre(double octavos) => "#" + octavos.ToString("0.##", CultureInfo.InvariantCulture);
}

/// <summary>Las secciones armadas del diagrama, con los datos que ya tiene la App.</summary>
public static class SeccionesDelDiagrama
{
    /// <summary>
    /// Rectangular de b (en x) por h (en y) con las barras como las da la App: x desde la cara
    /// izquierda y y desde la cara de abajo (las de PosicionesDeLecho y PosicionesLaterales de
    /// MainWindow). La sección queda centrada en el origen.
    /// </summary>
    public static SeccionArmada Rectangular(double b, double h, IEnumerable<BarraDada> barrasDesdeLaEsquina, double fc, double fy)
    {
        Positivo(b, nameof(b));
        Positivo(h, nameof(h));
        ArgumentNullException.ThrowIfNull(barrasDesdeLaEsquina);
        var barras = barrasDesdeLaEsquina.Select(x => Barra(x.X - (b / 2), x.Y - (h / 2), x.Diametro)).ToList();
        return new SeccionArmada(SeccionDeConcreto.Rectangular(b, h), barras, Concreto(fc), Acero(fy));
    }

    /// <summary>Circular de diámetro d con las barras desde el centro. zunchos: refuerzo helicoidal (14.7.4).</summary>
    public static SeccionArmada Circular(double d, IEnumerable<BarraDada> barrasDesdeElCentro, double fc, double fy, bool zunchos = false)
    {
        Positivo(d, nameof(d));
        ArgumentNullException.ThrowIfNull(barrasDesdeElCentro);
        var barras = barrasDesdeElCentro.Select(x => Barra(x.X, x.Y, x.Diametro)).ToList();
        return new SeccionArmada(SeccionDeConcreto.Circular(d), barras, Concreto(fc), Acero(fy), zunchos);
    }

    /// <summary>
    /// Cualquier contorno (las formas especiales L, T e irregular de la App): el contorno y las barras
    /// en cm, en las mismas coordenadas. Los momentos se toman en el centroide del contorno.
    /// </summary>
    public static SeccionArmada Poligonal(IReadOnlyList<PuntoXY> contorno, IEnumerable<BarraDada> barras, double fc, double fy)
    {
        ArgumentNullException.ThrowIfNull(contorno);
        ArgumentNullException.ThrowIfNull(barras);
        var forma = new SeccionDeConcreto(new IFiguraDeConcreto[] { new PoligonoDeConcreto(contorno) });
        return new SeccionArmada(forma, barras.Select(x => Barra(x.X, x.Y, x.Diametro)).ToList(), Concreto(fc), Acero(fy));
    }

    /// <summary>
    /// Un muro de concreto armado (SeccionesDeMuro): la sección completa, con los momentos en el
    /// centroide de la sección bruta (el punto en que ETABS da las fuerzas del pier).
    /// </summary>
    public static SeccionArmada Muro(DatosDeMuroDeConcreto datos) => SeccionDelMuro(datos).Armada;

    /// <summary>El muro de concreto armado con sus paños, su malla y sus elementos de borde, por si se quieren dibujar.</summary>
    public static SeccionDeMuro SeccionDelMuro(DatosDeMuroDeConcreto datos)
    {
        ArgumentNullException.ThrowIfNull(datos);
        Positivo(datos.Largo, nameof(datos.Largo));
        Positivo(datos.Espesor, nameof(datos.Espesor));
        Positivo(datos.SeparacionVertical, nameof(datos.SeparacionVertical));

        if (datos.Capas is < 1 or > 2)
        {
            throw new ArgumentOutOfRangeException(nameof(datos), datos.Capas, "El muro lleva una o dos capas de malla.");
        }

        if (datos.Forma != FormaDeMuroDeConcreto.Rectangular)
        {
            Positivo(datos.LargoPatin, nameof(datos.LargoPatin));
        }

        var concreto = Concreto(datos.Fc);
        var acero = Acero(datos.Fy);
        var vertical = CatalogoVarillas.Numero(datos.VarillaVertical);
        var malla = new MallaDePano(vertical, datos.SeparacionVertical, vertical, datos.SeparacionVertical, datos.Capas);
        PlantillaDeBorde? borde = null;

        if (datos.ConBordes)
        {
            Positivo(datos.LongitudDeBorde, nameof(datos.LongitudDeBorde));
            borde = new PlantillaDeBorde(datos.LongitudDeBorde, CatalogoVarillas.Numero(datos.VarillaDeBorde), datos.BarrasDeBordeAlLargo,
                Math.Max(2, datos.BarrasDeBordeEnElEspesor))
            {
                Estribo = datos.EstriboDeBorde > 0 ? CatalogoVarillas.Numero(datos.EstriboDeBorde) : CatalogoVarillas.Numero(3),

                // Solo dice que lleva estribo (y con él dónde quedan las varillas); no entra en el diagrama.
                Separacion = datos.EstriboDeBorde > 0 ? 10 : 0
            };
        }

        var rec = datos.Recubrimiento;
        var tp = datos.EspesorDelPatin;
        return datos.Forma switch
        {
            FormaDeMuroDeConcreto.T => SeccionesDeMuro.T(datos.Largo, datos.Espesor, datos.LargoPatin, tp, malla, malla, concreto, acero,
                bordeDelAlma: borde, bordeDelPatin: borde, bordeDelEncuentro: borde, recubrimiento: rec),

            // En la L, espesorX es el del brazo en y (se mide en x) y espesorY el del brazo en x.
            FormaDeMuroDeConcreto.L => SeccionesDeMuro.L(datos.Largo, datos.LargoPatin, tp, datos.Espesor, malla, malla, concreto, acero,
                bordeEnPuntas: borde, bordeEnEsquina: borde, recubrimiento: rec),
            FormaDeMuroDeConcreto.C => SeccionesDeMuro.C(datos.Largo, datos.Espesor, datos.LargoPatin, tp, malla, malla, concreto, acero,
                bordeEnPuntas: borde, bordeEnEsquinas: borde, recubrimiento: rec),
            _ => SeccionesDeMuro.Rectangular(datos.Largo, datos.Espesor, malla, concreto, acero, borde, rec)
        };
    }

    private static BarraDeSeccion Barra(double x, double y, double diametro)
    {
        if (!(diametro > 0) || !double.IsFinite(x) || !double.IsFinite(y))
        {
            throw new ArgumentException($"Una varilla en ({x}, {y}) con diámetro {diametro} cm no se puede usar.");
        }

        return new BarraDeSeccion(x, y, Math.PI * diametro * diametro / 4, diametro);
    }

    private static MaterialConcreto Concreto(double fc)
    {
        Positivo(fc, nameof(fc));
        return new MaterialConcreto(fc);
    }

    private static MaterialAcero Acero(double fy)
    {
        Positivo(fy, nameof(fy));
        return new MaterialAcero(fy);
    }

    private static void Positivo(double v, string nombre)
    {
        if (!(v > 0) || !double.IsFinite(v))
        {
            throw new ArgumentOutOfRangeException(nombre, v, "Debe ser un número mayor que cero.");
        }
    }
}
