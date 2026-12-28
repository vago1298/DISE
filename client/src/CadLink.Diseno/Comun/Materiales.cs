namespace CadLink.Diseno;

/// <summary>Las dos clases de concreto estructural de la NTC-Concreto 2023 (2.2).</summary>
public enum ClaseConcreto
{
    /// <summary>Peso volumétrico fresco mayor de 2 200 kg/m³. 1A de 250 a 400 kg/cm², 1B de 400 a 700.</summary>
    Clase1,

    /// <summary>De 1 900 a 2 200 kg/m³ y 200 a 350 kg/cm². Solo en estructuras menores del grupo B2 (2.2.3.1).</summary>
    Clase2
}

/// <summary>El agregado grueso del concreto Clase 1: cambia el módulo de elasticidad (tabla 2.2.1).</summary>
public enum AgregadoGrueso
{
    Calizo,
    Basaltico
}

/// <summary>El concreto, con las propiedades que pide el diseño según la NTC-Concreto 2023.</summary>
/// <param name="Fc">Resistencia especificada a compresión, f'c, en kg/cm².</param>
/// <param name="Lambda">
/// El factor λ del concreto ligero (2.3.3.2): 1.0 para concreto de peso normal, que es el de todas
/// las obras usuales; 0.75 para el ligero.
/// </param>
public sealed record MaterialConcreto(
    double Fc, ClaseConcreto Clase = ClaseConcreto.Clase1, AgregadoGrueso Agregado = AgregadoGrueso.Calizo,
    double Lambda = 1.0)
{
    /// <summary>
    /// f''c = 0.85 f'c: el esfuerzo uniforme del bloque equivalente de compresión (3.6.1.e).
    /// </summary>
    /// <remarks>
    /// Desde las NTC 2004 ya no existe f*c = 0.8 f'c: el bloque se calcula directo con f'c y la
    /// confiabilidad se ajustó en los factores de carga y de resistencia (comentario a 3.6).
    /// </remarks>
    public double Fcpp => 0.85 * Fc;

    /// <summary>β1 de la ec. 3.6.1: 0.85 hasta 300 kg/cm², luego 1.05 − f'c/1 400, nunca menos de 0.65.</summary>
    public double Beta1 => Fc <= 300.0 ? 0.85 : Math.Max(0.65, 1.05 - (Fc / 1400.0));

    /// <summary>¿Es Clase 1B? Las de más de 400 kg/cm² (2.2.2.b), que tienen otra fórmula de Ec.</summary>
    public bool EsClase1B => Clase == ClaseConcreto.Clase1 && Fc > 400.0;

    /// <summary>
    /// El módulo de elasticidad, Ec, de la tabla 2.2.1, en kg/cm². Para el diseño se usan estos
    /// valores especificados (2.2.8.4), no los de un ensaye.
    /// </summary>
    /// <remarks>
    /// Clase 1A: 14 000√f'c con caliza, 11 000√f'c con basalto. Clase 1B: 8 500√f'c + 110 000 con
    /// caliza, 8 500√f'c + 50 000 con basalto. Clase 2: 8 000√f'c.
    /// </remarks>
    public double Ec
    {
        get
        {
            var r = Math.Sqrt(Fc);

            if (Clase == ClaseConcreto.Clase2)
            {
                return 8000.0 * r;
            }

            if (EsClase1B)
            {
                return Agregado == AgregadoGrueso.Calizo ? (8500.0 * r) + 110_000.0 : (8500.0 * r) + 50_000.0;
            }

            return Agregado == AgregadoGrueso.Calizo ? 14_000.0 * r : 11_000.0 * r;
        }
    }

    /// <summary>
    /// √f'c para la fuerza cortante en una dirección: f'c no pasa de 1 000 kg/cm² (5.5.2.4.1).
    /// </summary>
    public double RaizFcCortante => Math.Sqrt(Math.Min(Fc, 1000.0));

    /// <summary>
    /// √f'c para las longitudes de desarrollo, con el tope de 14.4.1.4: el de un concreto de
    /// 700 kg/cm², √700 = 26.5.
    /// </summary>
    /// <remarks>
    /// El texto dice «√f'c no deberá exceder 8.3 MPa (83 kg/cm²)». El 83 es la conversión de 8.3 MPa
    /// como si fuera un esfuerzo; como raíz, 8.3 √MPa equivale a 26.5 √(kg/cm²), y el comentario del
    /// mismo inciso confirma que el tope corresponde a unos 70 MPa (700 kg/cm²). Con 83 el tope no
    /// limitaría nunca.
    /// </remarks>
    public double RaizFcDesarrollo => Math.Sqrt(Math.Min(Fc, 700.0));

    /// <summary>La deformación unitaria del concreto cuando la sección alcanza su resistencia (3.6.1.d).</summary>
    public const double DeformacionUltima = 0.003;
}

/// <summary>El acero de refuerzo ordinario.</summary>
/// <param name="Fy">Esfuerzo especificado de fluencia, en kg/cm²: 4 200 para el Grado 42.</param>
/// <param name="Es">
/// Módulo de elasticidad, en kg/cm²: 2×10⁶ kg/cm² (2×10⁵ MPa), NTC-Concreto 2023 2.4.2.2.2.
/// </param>
public sealed record MaterialAcero(double Fy = 4200.0, double Es = 2_000_000.0)
{
    /// <summary>
    /// La deformación de fluencia, εty: fy/Es, salvo en el Grado 42, para el que la norma acepta 0.002
    /// (3.8.2.4). Es la frontera de la tabla 3.8.2.2 entre una sección controlada por compresión y una
    /// en transición.
    /// </summary>
    public double Ety => Math.Abs(Fy - 4200.0) < 1.0 ? 0.002 : Fy / Es;

    /// <summary>El grado: 42, 56 o 70 (fy en kg/cm² entre 100).</summary>
    public int Grado => (int)Math.Round(Fy / 100.0);
}
