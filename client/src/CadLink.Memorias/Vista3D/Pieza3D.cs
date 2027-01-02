namespace CadLink.Memorias.Vista3D;

// ============================================================================
//  UNA PIEZA DEL MODELO, COMO LA VE EL VISOR 3D
//
//  Es el ElementoEtabs de CadLink.Etabs con solo lo que hace falta para dibujarlo, y sin depender de
//  él: CadLink.Etabs es net8.0-windows (habla con ETABS por COM) y este proyecto es net8.0 pelado, el
//  que se prueba en cualquier máquina (tools/prueba-memorias). El paso de uno a otro lo hace la App
//  (CadLink.App/EscenaDelModelo.cs), que además pone el CONTORNO de la sección con las mismas
//  funciones del plano (SeccionEnPlanta.Contorno y Hueco), para que la sección del 3D sea la que se
//  dibuja en AutoCAD y la que se ve en la planta.
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>El tipo de una pieza, con los mismos nombres que <c>ClaseElemento</c>.</summary>
public enum TipoPieza3D
{
    Columna,
    Trabe,
    Diagonal,
    Muro,
    Losa
}

/// <summary>Una pieza del modelo para la vista 3D. Las medidas, en metros.</summary>
public sealed class Pieza3D
{
    public TipoPieza3D Tipo { get; set; }

    /// <summary>El nombre del elemento en ETABS (su etiqueta).</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>El nivel (Story).</summary>
    public string Nivel { get; set; } = string.Empty;

    /// <summary>El nombre de la sección o de la propiedad del área.</summary>
    public string Seccion { get; set; } = string.Empty;

    /// <summary>Las medidas como las dice la tabla («60 x 40 cm», «e = 15 cm»).</summary>
    public string Dimensiones { get; set; } = string.Empty;

    // ---- La barra: sus dos nudos, ya con el movimiento en planta del punto de inserción.

    public double X1 { get; set; }
    public double Y1 { get; set; }
    public double Z1 { get; set; }
    public double X2 { get; set; }
    public double Y2 { get; set; }
    public double Z2 { get; set; }

    /// <summary>
    /// El movimiento <b>vertical</b> del punto de inserción en cada extremo: el lector lo guarda
    /// aparte de la Z (ver <c>ElementoEtabs.MovidoZI</c>), y el 3D lo suma, como la vista extruida.
    /// </summary>
    public double MovidoZI { get; set; }

    public double MovidoZJ { get; set; }

    /// <summary>
    /// El ancho: en una barra la medida sobre el primer eje de su sección (el t2 de ETABS); en un
    /// muro o una losa, su <b>espesor</b>.
    /// </summary>
    public double Ancho { get; set; }

    /// <summary>El peralte de la barra (t3).</summary>
    public double Peralte { get; set; }

    /// <summary>El giro de los ejes locales 2 y 3 alrededor del eje de la barra, en grados.</summary>
    public double AnguloGrados { get; set; }

    /// <summary>La forma (RECT, CIRC, I, C, T, L, CAJON, TUBO…), como la da el lector.</summary>
    public string Forma { get; set; } = "RECT";

    /// <summary>
    /// El contorno de la sección centrado en el origen, pares X, Y: el de
    /// <c>SeccionEnPlanta.Contorno</c>. Vacío en las redondas y cuando faltan medidas.
    /// </summary>
    public double[] Contorno { get; set; } = Array.Empty<double>();

    /// <summary>El hueco del cajón, el de <c>SeccionEnPlanta.Hueco</c>. Vacío si no hay.</summary>
    public double[] Hueco { get; set; } = Array.Empty<double>();

    /// <summary>¿Sección redonda? (<c>SeccionEnPlanta.EsRedonda</c>: CIRC, TUBO o PIPE).</summary>
    public bool Redonda { get; set; }

    /// <summary>El radio del hueco del tubo redondo; 0 en el círculo macizo.</summary>
    public double RadioInterior { get; set; }

    // ---- Ronda 25: de que es (las vistas del modelo de la memoria, Vista3D/ModeloParaVistas.cs).

    /// <summary>El material de la propiedad en el modelo («CONC», «A992Fy50», «MAMPOSTERIA»); vacío si no se leyó.</summary>
    public string Material { get; set; } = string.Empty;

    /// <summary>El tipo de ese material en ETABS o SAP2000 («concreto», «acero», «mamposteria»…; ver MaterialDeVista); vacío si no se leyó.</summary>
    public string TipoMaterial { get; set; } = string.Empty;

    /// <summary>Las notas de la propiedad (donde el ingeniero escribe qué es).</summary>
    public string Notas { get; set; } = string.Empty;

    // ---- El muro y la losa: su contorno en el espacio.

    public List<(double X, double Y, double Z)> Vertices3D { get; } = new();
}
