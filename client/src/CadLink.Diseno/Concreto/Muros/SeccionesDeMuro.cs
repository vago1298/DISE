using CadLink.Diseno.Concreto.Columnas;

namespace CadLink.Diseno.Concreto.Muros;

// ============================================================================
//  LAS SECCIONES DE MURO DE FÁBRICA: RECTANGULAR, T, L Y C
//
//  Arman los paños (con sus ejes encontrándose, para que las esquinas y los encuentros queden
//  llenos) y ponen elementos de borde de una plantilla en los extremos que se pidan: en un extremo
//  libre el elemento empieza en la cara del muro; en una esquina el primero que se pone se queda
//  con el cuadrado común y el del otro paño empieza en su cara, como en el programa original, para
//  que no se traslapen.
//
//  Adaptado de motor/muros/seccion.py (seccion_rectangular, recortar_zonas y armar) de STRUCTURAL
//  DESIGN (© 2026 Luis Maldonado de la Torre, licencia MIT; ver AGRADECIMIENTOS.md). Las
//  ecuaciones son las de la NTC-Concreto 2023.
// ============================================================================

/// <summary>
/// Lo que se repite en cada elemento de borde: su longitud a lo largo del paño, sus barras y sus
/// estribos. Las direcciones se dicen respecto del paño («al largo», «en el espesor»).
/// </summary>
/// <param name="Longitud">Longitud a lo largo del paño, medida desde la cara del muro, cm.</param>
/// <param name="VarillaLongitudinal">La varilla longitudinal.</param>
/// <param name="BarrasAlLargo">Posiciones de barras a lo largo del paño (columnas).</param>
/// <param name="BarrasEnElEspesor">Posiciones de barras en el espesor (filas), al menos 2.</param>
public sealed record PlantillaDeBorde(double Longitud, VarillaCorrugada VarillaLongitudinal, int BarrasAlLargo, int BarrasEnElEspesor = 2)
{
    /// <summary>La varilla de los estribos y las grapas.</summary>
    public VarillaCorrugada Estribo { get; init; } = CatalogoVarillas.Numero(3);

    /// <summary>Separación de los estribos, cm; 0 para barras sin estribos.</summary>
    public double Separacion { get; init; }

    /// <summary>Estribos cerrados encadenados a lo largo del paño.</summary>
    public int EstribosCerrados { get; init; } = 1;

    /// <summary>Grapas que cruzan el espesor y soportan columnas intermedias.</summary>
    public int GrapasEnElEspesor { get; init; }

    /// <summary>Grapas a lo largo del paño, para filas intermedias en el espesor.</summary>
    public int GrapasAlLargo { get; init; }
}

/// <summary>Un elemento de borde pedido en un extremo de un paño.</summary>
/// <param name="Pano">El índice del paño.</param>
/// <param name="EnElMayor">En el extremo de mayor coordenada a lo largo del paño (si no, en el de menor).</param>
/// <param name="Plantilla">Cómo se arma.</param>
/// <param name="Nombre">Su nombre en la memoria.</param>
public sealed record BordeEnPano(int Pano, bool EnElMayor, PlantillaDeBorde Plantilla, string Nombre = "");

/// <summary>Las secciones de muro de fábrica.</summary>
public static class SeccionesDeMuro
{
    /// <summary>
    /// Un muro rectangular de largo L (en x) por t, centrado en el origen, con elementos de borde
    /// iguales en los dos extremos si se da la plantilla.
    /// </summary>
    public static SeccionDeMuro Rectangular(
        double largo, double espesor, MallaDePano malla, MaterialConcreto concreto, MaterialAcero acero, PlantillaDeBorde? bordes = null,
        double recubrimiento = 3.0)
    {
        var panos = new[] { new PanoDeMuro("muro", new PuntoXY(-largo / 2, 0), new PuntoXY(largo / 2, 0), espesor, malla) };
        var s = new SeccionDeMuro(panos, null, concreto, acero, recubrimiento);
        return bordes is null ? s : ConBordes(s, new[] { new BordeEnPano(0, false, bordes, "B1"), new BordeEnPano(0, true, bordes, "B2") });
    }

    /// <summary>
    /// Un muro T: patín de largo bf y espesor tf a lo largo de y en x = 0…tf, y alma a lo largo de x
    /// con largo total La (incluido el patín) y espesor ta. Elementos de borde opcionales en la punta
    /// del alma, en las dos puntas del patín y en el encuentro (del lado del alma, con el cuadrado
    /// común).
    /// </summary>
    /// <param name="giro">0, 90, 180 o 270 grados alrededor del origen, antihorario.</param>
    public static SeccionDeMuro T(
        double largoAlma, double espesorAlma, double largoPatin, double espesorPatin, MallaDePano mallaAlma, MallaDePano mallaPatin,
        MaterialConcreto concreto, MaterialAcero acero, PlantillaDeBorde? bordeDelAlma = null, PlantillaDeBorde? bordeDelPatin = null,
        PlantillaDeBorde? bordeDelEncuentro = null, double recubrimiento = 3.0, int giro = 0)
    {
        var xp = espesorPatin / 2;
        var panos = new[]
        {
            new PanoDeMuro("alma", new PuntoXY(xp, 0), new PuntoXY(largoAlma, 0), espesorAlma, mallaAlma),
            new PanoDeMuro("patín", new PuntoXY(xp, -largoPatin / 2), new PuntoXY(xp, largoPatin / 2), espesorPatin, mallaPatin)
        };
        var pedidos = new List<BordeEnPano>();

        if (bordeDelEncuentro is not null)
        {
            pedidos.Add(new BordeEnPano(0, false, bordeDelEncuentro, "encuentro"));
        }

        if (bordeDelAlma is not null)
        {
            pedidos.Add(new BordeEnPano(0, true, bordeDelAlma, "punta del alma"));
        }

        if (bordeDelPatin is not null)
        {
            pedidos.Add(new BordeEnPano(1, false, bordeDelPatin, "patín −y"));
            pedidos.Add(new BordeEnPano(1, true, bordeDelPatin, "patín +y"));
        }

        return Armar(panos, pedidos, concreto, acero, recubrimiento, giro);
    }

    /// <summary>
    /// Un muro L: brazo a lo largo de x de largo total Lx y espesor ty abajo, y brazo a lo largo de
    /// y de largo total Ly y espesor tx a la izquierda; la esquina exterior en el origen. Elementos de
    /// borde opcionales en las dos puntas y en la esquina (el del brazo x con el cuadrado común).
    /// </summary>
    public static SeccionDeMuro L(
        double largoX, double largoY, double espesorX, double espesorY, MallaDePano mallaX, MallaDePano mallaY,
        MaterialConcreto concreto, MaterialAcero acero, PlantillaDeBorde? bordeEnPuntas = null, PlantillaDeBorde? bordeEnEsquina = null,
        double recubrimiento = 3.0, int giro = 0)
    {
        // espesorX es el del brazo vertical (medido en x) y espesorY el del horizontal (medido en y).
        var esquina = new PuntoXY(espesorX / 2, espesorY / 2);
        var panos = new[]
        {
            new PanoDeMuro("brazo x", esquina, new PuntoXY(largoX, espesorY / 2), espesorY, mallaX),
            new PanoDeMuro("brazo y", esquina, new PuntoXY(espesorX / 2, largoY), espesorX, mallaY)
        };
        var pedidos = new List<BordeEnPano>();

        if (bordeEnEsquina is not null)
        {
            pedidos.Add(new BordeEnPano(0, false, bordeEnEsquina, "esquina (x)"));
            pedidos.Add(new BordeEnPano(1, false, bordeEnEsquina, "esquina (y)"));
        }

        if (bordeEnPuntas is not null)
        {
            pedidos.Add(new BordeEnPano(0, true, bordeEnPuntas, "punta x"));
            pedidos.Add(new BordeEnPano(1, true, bordeEnPuntas, "punta y"));
        }

        return Armar(panos, pedidos, concreto, acero, recubrimiento, giro);
    }

    /// <summary>
    /// Un muro C: alma (respaldo) a lo largo de y de largo total La y espesor ta en x = 0…ta, y dos
    /// patines a lo largo de x de largo total Lp (incluido el alma) y espesor tp, abajo y arriba.
    /// Elementos de borde opcionales en las puntas de los patines y en las dos esquinas.
    /// </summary>
    public static SeccionDeMuro C(
        double largoAlma, double espesorAlma, double largoPatin, double espesorPatin, MallaDePano mallaAlma, MallaDePano mallaPatin,
        MaterialConcreto concreto, MaterialAcero acero, PlantillaDeBorde? bordeEnPuntas = null, PlantillaDeBorde? bordeEnEsquinas = null,
        double recubrimiento = 3.0, int giro = 0)
    {
        var xa = espesorAlma / 2;
        var y0 = espesorPatin / 2;
        var y1 = largoAlma - (espesorPatin / 2);
        var panos = new[]
        {
            new PanoDeMuro("alma", new PuntoXY(xa, y0), new PuntoXY(xa, y1), espesorAlma, mallaAlma),
            new PanoDeMuro("patín inferior", new PuntoXY(xa, y0), new PuntoXY(largoPatin, y0), espesorPatin, mallaPatin),
            new PanoDeMuro("patín superior", new PuntoXY(xa, y1), new PuntoXY(largoPatin, y1), espesorPatin, mallaPatin)
        };
        var pedidos = new List<BordeEnPano>();

        if (bordeEnEsquinas is not null)
        {
            pedidos.Add(new BordeEnPano(1, false, bordeEnEsquinas, "esquina inferior"));
            pedidos.Add(new BordeEnPano(2, false, bordeEnEsquinas, "esquina superior"));
            pedidos.Add(new BordeEnPano(0, false, bordeEnEsquinas, "alma, abajo"));
            pedidos.Add(new BordeEnPano(0, true, bordeEnEsquinas, "alma, arriba"));
        }

        if (bordeEnPuntas is not null)
        {
            pedidos.Add(new BordeEnPano(1, true, bordeEnPuntas, "punta inferior"));
            pedidos.Add(new BordeEnPano(2, true, bordeEnPuntas, "punta superior"));
        }

        return Armar(panos, pedidos, concreto, acero, recubrimiento, giro);
    }

    /// <summary>
    /// La misma sección con elementos de borde puestos en extremos de paños. En orden: si uno se
    /// traslaparía con otro ya puesto, empieza en la cara de ese; si no le queda largo, no se pone.
    /// </summary>
    public static SeccionDeMuro ConBordes(SeccionDeMuro s, IEnumerable<BordeEnPano> pedidos) =>
        s.Con(bordes: s.Bordes.Concat(Zonas(s, pedidos)));

    /// <summary>Los elementos de borde de los pedidos, recortados para no traslaparse con los que ya tiene la sección.</summary>
    public static List<ElementoDeBorde> Zonas(SeccionDeMuro s, IEnumerable<BordeEnPano> pedidos)
    {
        var puestos = s.Bordes.Select(b => b.Zona).ToList();
        var salida = new List<ElementoDeBorde>();

        foreach (var pedido in pedidos)
        {
            var p = s.Panos[pedido.Pano];
            var d = p.Direccion;
            var r = s.Rectangulos[pedido.Pano];
            var plantilla = pedido.Plantilla;
            var (s0, s1) = SeccionDeMuro.Extension(r, d);
            var (a, b) = pedido.EnElMayor ? (s1 - plantilla.Longitud, s1) : (s0, s0 + plantilla.Longitud);
            a = Math.Max(a, s0);
            b = Math.Min(b, s1);

            // Lo que ya ocupan otros elementos en la franja del paño se le quita desde el extremo; y
            // tampoco pasa de largo por el cruce con otro paño (sí incluye el cuadrado de la punta,
            // en una esquina o en el encuentro del alma con el patín).
            var cruces = Enumerable.Range(0, s.Panos.Count).Where(j => j != pedido.Pano && s.Panos[j].Direccion != d)
                .Select(j => s.Rectangulos[j])
                .Where(q => !(pedido.EnElMayor ? SeccionDeMuro.Extension(q, d).Hasta >= s1 - 1e-6 : SeccionDeMuro.Extension(q, d).Desde <= s0 + 1e-6));

            foreach (var z in puestos.Concat(cruces))
            {
                var (f0, f1) = SeccionDeMuro.Franja(r, d);
                var (z0, z1) = SeccionDeMuro.Franja(z, d);

                if (Math.Min(f1, z1) - Math.Max(f0, z0) <= 0.5)
                {
                    continue;
                }

                var (e0, e1) = SeccionDeMuro.Extension(z, d);

                if (e1 <= a + 1e-9 || e0 >= b - 1e-9)
                {
                    continue;
                }

                // Si el otro ocupa la punta (el cuadrado de una esquina) el nuevo empieza en su cara;
                // si está más adentro (otro elemento a lo largo del paño), el nuevo termina antes.
                var enLaPunta = pedido.EnElMayor ? e1 >= b - 1e-6 : e0 <= a + 1e-6;

                if (pedido.EnElMayor == enLaPunta)
                {
                    b = Math.Min(b, e0);
                }
                else
                {
                    a = Math.Max(a, e1);
                }
            }

            if (b - a < 5.0)
            {
                continue;
            }

            var zona = d == DireccionDelMuro.X ? new RectanguloEnPlanta(a, r.Y0, b, r.Y1) : new RectanguloEnPlanta(r.X0, a, r.X1, b);
            var (nx, ny, gx, gy) = d == DireccionDelMuro.X
                ? (plantilla.BarrasAlLargo, plantilla.BarrasEnElEspesor, plantilla.GrapasAlLargo, plantilla.GrapasEnElEspesor)
                : (plantilla.BarrasEnElEspesor, plantilla.BarrasAlLargo, plantilla.GrapasEnElEspesor, plantilla.GrapasAlLargo);
            var nombre = pedido.Nombre.Length > 0 ? pedido.Nombre : "B" + (s.Bordes.Count + salida.Count + 1);
            salida.Add(new ElementoDeBorde(nombre, zona, plantilla.VarillaLongitudinal, Math.Max(2, nx), Math.Max(2, ny))
            {
                Estribo = plantilla.Estribo,
                Separacion = plantilla.Separacion,
                EstribosCerrados = plantilla.EstribosCerrados,
                GrapasEnX = gx,
                GrapasEnY = gy
            });
            puestos.Add(zona);
        }

        return salida;
    }

    /// <summary>Arma la sección, pone los bordes y la gira.</summary>
    private static SeccionDeMuro Armar(
        IReadOnlyList<PanoDeMuro> panos, IReadOnlyList<BordeEnPano> pedidos, MaterialConcreto concreto, MaterialAcero acero, double recubrimiento, int giro)
    {
        var s = new SeccionDeMuro(panos, null, concreto, acero, recubrimiento);
        var bordes = Zonas(s, pedidos);

        if (giro % 360 == 0)
        {
            return s.Con(bordes: bordes);
        }

        return new SeccionDeMuro(panos.Select(p => p.Girado(giro)), bordes.Select(b => b.Girado(giro)), concreto, acero, recubrimiento);
    }
}
