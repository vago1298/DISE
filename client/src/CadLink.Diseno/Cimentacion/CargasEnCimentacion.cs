namespace CadLink.Diseno.Cimentacion;

// ============================================================================
//  LAS FUERZAS QUE LLEGAN A LA CIMENTACIÓN
//
//  Una combinación de las fuerzas que una columna (o un dado) entrega a su zapata: P, Mx, My, Vx y
//  Vy, en el punto donde el análisis las da (la base de la columna en ETABS, normalmente arriba del
//  dado o de la zapata). Las combinaciones últimas llegan ya factorizadas con la NTC-Criterios
//  (NTC-Concreto 6.2.2.1 y 6.10.3.2.1); las de servicio, con factor unitario (NTC-Cimentaciones
//  3.3.1).
//
//  CONVENCIÓN DE SIGNOS (la de los libros de Excel del usuario):
//    - P positiva en compresión (hacia abajo).
//    - Mx: momento alrededor del eje X, positivo cuando comprime el lado +y. Equivale a mover P
//      hacia +y: ey = Mx/P.
//    - My: momento alrededor del eje Y, positivo cuando comprime el lado +x: ex = My/P.
//    - Vx, Vy: cortantes que la columna aplica a la zapata, positivos en +x y +y. Un cortante Vx a
//      una altura H sobre el fondo de la zapata suma Vx·H a My (empuja el lado +x hacia abajo).
//
//  Con los vectores de momento de ETABS (regla de la mano derecha, z hacia arriba) la equivalencia
//  es Mx = −MX y My = +MY para la acción de la columna sobre la zapata; DesdeVectores la aplica.
//
//  EL CORTANTE DE LA BASE NO SE DESCARTA. El programa original, en su análisis por elementos
//  finitos, solo aplicaba Fz, Mx y My (revisión, problema 6): perdía el momento V·H entre el punto
//  donde ETABS da la reacción y el fondo de la zapata. Aquí el brazo H es un dato de la zapata y
//  se suma siempre.
//
//  Escrito desde cero (las cargas del original salen de ETABS en cimentacion/cargas.py).
// ============================================================================

/// <summary>
/// Una combinación de fuerzas que la columna entrega a la cimentación, en kg y kg-cm, con la
/// convención del encabezado del archivo.
/// </summary>
/// <param name="Nombre">Como se llama la combinación: «1.3CM + 1.5CV», «1.1(CM + CVi + SX + 0.3SY)».</param>
/// <param name="P">Carga axial, kg, positiva en compresión.</param>
/// <param name="Mx">Momento que comprime el lado +y, kg-cm.</param>
/// <param name="My">Momento que comprime el lado +x, kg-cm.</param>
/// <param name="Vx">Cortante en +x, kg.</param>
/// <param name="Vy">Cortante en +y, kg.</param>
public sealed record CargaEnCimentacion(string Nombre, double P, double Mx, double My, double Vx, double Vy)
{
    /// <summary>La combinación incluye sismo: cambia el FR del cortante en dos direcciones (tabla 3.8.2.1.d).</summary>
    public bool ConSismo { get; init; }

    /// <summary>
    /// El factor de carga de las acciones permanentes en esta combinación (NTC-Criterios): con él se
    /// factoriza el peso propio del concreto de la zapata y del dado. 1.3 en la combinación de cargas
    /// permanentes y variables del grupo B, 1.1 con sismo, 1.0 en servicio. El peso del suelo va
    /// siempre con factor unitario (NTC-Cimentaciones 3.3.1).
    /// </summary>
    public double FactorDePermanentes { get; init; } = 1.3;

    /// <summary>
    /// La carga vertical con factor de carga 0.9 (carga favorable, NTC-Cimentaciones 3.3.2.b), kg:
    /// 0.9 veces la carga vertical de servicio. Si se da, la capacidad de carga se revisa también con
    /// ella, que aumenta la excentricidad y la inclinación de la resultante.
    /// </summary>
    public double? PFavorable { get; init; }

    /// <summary>La resultante de los cortantes, kg.</summary>
    public double CortanteHorizontal => Math.Sqrt((Vx * Vx) + (Vy * Vy));

    /// <summary>
    /// La combinación con sus fuerzas en toneladas y t-m, como salen de ETABS o de la bajada de cargas.
    /// </summary>
    public static CargaEnCimentacion EnToneladas(string nombre, double pTon, double mxTonMetro, double myTonMetro, double vxTon = 0, double vyTon = 0) =>
        new(nombre, UnidadesMks.TonAKg(pTon), UnidadesMks.TonMetroAKgCm(mxTonMetro), UnidadesMks.TonMetroAKgCm(myTonMetro),
            UnidadesMks.TonAKg(vxTon), UnidadesMks.TonAKg(vyTon));

    /// <summary>
    /// La combinación a partir de los vectores de la acción de la columna sobre la zapata en ejes
    /// globales (regla de la mano derecha, z hacia arriba, como los da ETABS con el signo de −R):
    /// Fz (negativa en compresión), MX, MY, FX, FY, en kg y kg-cm.
    /// </summary>
    public static CargaEnCimentacion DesdeVectores(string nombre, double fz, double mxVector, double myVector, double fx, double fy) =>
        new(nombre, -fz, -mxVector, myVector, fx, fy);
}
