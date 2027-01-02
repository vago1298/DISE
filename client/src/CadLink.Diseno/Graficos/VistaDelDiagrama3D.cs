namespace CadLink.Diseno.Graficos;

// ============================================================================
//  LA VISTA 3D DEL DIAGRAMA DE INTERACCIÓN: CÁMARA, PROYECCIÓN Y ORDEN DE PINTADO
//
//  Lo que en el original hacían Three.js y OrbitControls, en cuentas que se pueden probar: una
//  cámara que gira alrededor del eje P, una proyección ORTOGRÁFICA (sin perspectiva: más simple y
//  sin cortes con el plano cercano al acercarse) y el orden de pintado del pintor. Sale una escena
//  2D en píxeles que la ventana de WPF solo pinta.
//
//  LA ESCENA. x = Mx/Mmáx, y = My/Mmáx, z = 1.4·P/Pmáx (DiagramaDeInteraccion3D). La cámara mira al
//  punto (0, 0, zc), con zc a media altura de la superficie, desde la dirección de azimut α (desde
//  +x, alrededor del eje P) y elevación β: hacia el ojo e = (cos β cos α, cos β sen α, sen β), a la
//  derecha de la pantalla (−sen α, cos α, 0) y hacia arriba (−sen β cos α, −sen β sen α, cos β), que
//  es lo que da lookAt con el eje P hacia arriba. La vista inicial, α = −45° y β = 26°, es la del
//  original: la cámara en (2.9, −2.9, 2.5) mirando a (0, 0, 0.5).
//
//  EL ENCUADRE. La escala se toma de la esfera con centro en (0, 0, zc) que contiene la malla, las
//  demandas, los ejes y sus rótulos: su proyección es un círculo del mismo tamaño desde cualquier
//  dirección, así que el dibujo cabe con margen en cualquier giro y no «respira» al girar. Luego
//  van el zoom y el desplazamiento, en píxeles.
//
//  EL PINTOR. Cada cara de la malla (cuadrilátero, o triángulo junto a los polos) entra con la
//  profundidad media de sus vértices y cada demanda con la de su punto; se pintan de la más lejana a
//  la más cercana. La superficie es casi convexa y translúcida (opacidad 0.82, como el original), así
//  que el orden por profundidad media sale bien: las caras de atrás se ven a través de las de
//  adelante, y las demandas que quedan dentro se ven a través de la superficie. Los ejes, el
//  contorno resaltado, su demanda y los rótulos van encima de todo (como depthTest = false en el
//  original).
//
//  EL COLOR. Cada cara por su P media, de azul (la menor) a rojo (la mayor) pasando por celeste,
//  verde, amarillo y naranja: HSL con matiz (1 − t)·240°, saturación 1 y luminosidad 0.5. Encima, un
//  sombreado de Lambert suave con la luz del original (desde (2, −3, 4)) y su luz ambiente de 0.75:
//  el color se multiplica por 0.75 + 0.25·máx(0, n·l), con n la normal de la cara del lado que se ve
//  (las dos caras se pintan, como DoubleSide). Las caras de lado salen un poco más oscuras y se lee
//  la forma.
//
//  EL RATÓN (como OrbitControls): arrastrar a la derecha gira la cámara hacia la izquierda
//  (azimut − 0.4° por píxel) y arrastrar hacia abajo la sube (elevación + 0.4° por píxel); la rueda
//  acerca hacia el cursor, que se queda sobre el mismo punto.
//
//  Adaptado de desktop_app/src/components/views/graficosComunes.tsx (SuperficieInteraccion,
//  InteraccionBiaxial y ContornoCombinacionSvg) de STRUCTURAL DESIGN (© 2026 Luis Maldonado de la
//  Torre, licencia MIT; ver AGRADECIMIENTOS.md).
// ============================================================================

/// <summary>
/// La vista 3D de un diagrama de interacción: el estado de la cámara (giro, zoom, desplazamiento),
/// lo que hace el ratón con él y la escena 2D que resulta. Es del hilo de la ventana (no es
/// inmutable); el diagrama sí lo es.
/// </summary>
public sealed class VistaDelDiagrama3D
{
    /// <summary>Azimut inicial, grados: el del original (cámara en (2.9, −2.9, 2.5)).</summary>
    public const double AzimutInicial = -45;

    /// <summary>Elevación inicial, grados.</summary>
    public const double ElevacionInicial = 26;

    /// <summary>Lo que gira la cámara por cada píxel de arrastre, grados.</summary>
    public const double GradosPorPixel = 0.4;

    /// <summary>El menor zoom.</summary>
    public const double ZoomMinimo = 0.3;

    /// <summary>El mayor zoom.</summary>
    public const double ZoomMaximo = 8;

    /// <summary>La mayor elevación (y la menor, con signo), grados: a 90° el giro se indetermina.</summary>
    public const double ElevacionMaxima = 89;

    /// <summary>Lo que queda libre alrededor del dibujo en el encuadre, px.</summary>
    public const double Margen = 16;

    // Los colores del original.
    internal static readonly Color32 FondoClaro = Color32.Rgb(0xFF, 0xFF, 0xFF);
    internal static readonly Color32 FondoOscuro = Color32.Rgb(0x15, 0x19, 0x1E);
    internal static readonly Color32 Cumple = Color32.Rgb(0x2E, 0x9D, 0x4A);
    internal static readonly Color32 NoCumple = Color32.Rgb(0xDC, 0x26, 0x26);
    private static readonly Color32 RojoMx = Color32.Rgb(0xDC, 0x26, 0x26);
    private static readonly Color32 VerdeMy = Color32.Rgb(0x16, 0xA3, 0x4A);
    private static readonly Color32 AzulP = Color32.Rgb(0x25, 0x63, 0xEB);
    private static readonly Color32 Negro = Color32.Rgb(0, 0, 0);
    private static readonly Color32 Contorno = Color32.Rgb(0x11, 0x11, 0x11);
    private static readonly Color32 AristaClara = Color32.Rgb(0x1F, 0x29, 0x37).ConOpacidad(0.16);
    private static readonly Color32 AristaOscura = Color32.Rgb(0xFF, 0xFF, 0xFF).ConOpacidad(0.16);

    private double _azimut = AzimutInicial;
    private double _elevacion = ElevacionInicial;
    private double _zoom = 1;

    /// <summary>Giro alrededor del eje P, grados, de −180 a 180 (se normaliza).</summary>
    public double Azimut
    {
        get => _azimut;
        set
        {
            if (double.IsFinite(value))
            {
                _azimut = Normalizar(value);
            }
        }
    }

    /// <summary>Altura de la cámara sobre el plano Mx–My, grados, de −89 a 89.</summary>
    public double Elevacion
    {
        get => _elevacion;
        set
        {
            if (double.IsFinite(value))
            {
                _elevacion = Math.Clamp(value, -ElevacionMaxima, ElevacionMaxima);
            }
        }
    }

    /// <summary>El acercamiento sobre el encuadre, de 0.3 a 8.</summary>
    public double Zoom
    {
        get => _zoom;
        set
        {
            if (double.IsFinite(value))
            {
                _zoom = Math.Clamp(value, ZoomMinimo, ZoomMaximo);
            }
        }
    }

    /// <summary>Desplazamiento del dibujo, px (a la derecha).</summary>
    public double DesplazamientoX { get; set; }

    /// <summary>Desplazamiento del dibujo, px (hacia abajo).</summary>
    public double DesplazamientoY { get; set; }

    /// <summary>Pintar las aristas de la malla.</summary>
    public bool Malla { get; set; } = true;

    /// <summary>Fondo oscuro (el tema oscuro) en vez de blanco.</summary>
    public bool Oscuro { get; set; }

    /// <summary>La vista inicial: giro, zoom y desplazamiento (no cambia Malla ni Oscuro).</summary>
    public void Restablecer()
    {
        _azimut = AzimutInicial;
        _elevacion = ElevacionInicial;
        _zoom = 1;
        DesplazamientoX = 0;
        DesplazamientoY = 0;
    }

    /// <summary>Arrastre con el botón izquierdo: dx, dy en píxeles (0.4° por píxel).</summary>
    public void Girar(double dx, double dy)
    {
        if (double.IsFinite(dx))
        {
            Azimut = _azimut - (GradosPorPixel * dx);
        }

        if (double.IsFinite(dy))
        {
            Elevacion = _elevacion + (GradosPorPixel * dy);
        }
    }

    /// <summary>Arrastre con el botón central o derecho: el dibujo sigue al ratón.</summary>
    public void Desplazar(double dx, double dy)
    {
        if (double.IsFinite(dx) && double.IsFinite(dy))
        {
            DesplazamientoX += dx;
            DesplazamientoY += dy;
        }
    }

    /// <summary>
    /// Rueda del ratón: un factor mayor que 1 acerca, hacia el punto del cursor (que se queda bajo
    /// el cursor). El zoom no pasa de 0.3 a 8.
    /// </summary>
    /// <remarks>
    /// En pantalla X = ancho/2 + Dx + k·u (u, la coordenada del punto en la cámara; k, la escala).
    /// Si k pasa a f·k, el punto bajo el cursor se queda ahí con Dx' = (cx − ancho/2) − f·(cx −
    /// ancho/2 − Dx), y lo mismo en y. No hace falta el diagrama: el encuadre no cambia con el zoom.
    /// </remarks>
    public void Acercar(double factor, Punto2D cursor, double ancho, double alto)
    {
        if (!(factor > 0) || !double.IsFinite(factor) || !double.IsFinite(cursor.X) || !double.IsFinite(cursor.Y))
        {
            return;
        }

        var nuevo = Math.Clamp(_zoom * factor, ZoomMinimo, ZoomMaximo);
        var f = nuevo / _zoom;
        var cx = ancho / 2;
        var cy = alto / 2;
        DesplazamientoX = (cursor.X - cx) - (f * (cursor.X - cx - DesplazamientoX));
        DesplazamientoY = (cursor.Y - cy) - (f * (cursor.Y - cy - DesplazamientoY));
        _zoom = nuevo;
    }

    /// <summary>
    /// La escena: la superficie, sus aristas y las demandas en el orden del pintor; encima, los ejes
    /// con flecha, el contorno de la demanda <paramref name="resaltada"/> (un índice de
    /// <see cref="DiagramaDeInteraccion3D.Demandas"/>, o null) con su punto más grande, y los rótulos
    /// de los ejes.
    /// </summary>
    public Escena2D Dibujar(DiagramaDeInteraccion3D d, double ancho, double alto, int? resaltada = null)
    {
        ArgumentNullException.ThrowIfNull(d);
        var escena = new Escena2D(ancho, alto) { Fondo = Oscuro ? FondoOscuro : FondoClaro };

        if (!(escena.Ancho >= 1 && escena.Alto >= 1))
        {
            return escena;
        }

        var g = d.Geometria;
        var cam = Camara(g, escena.Ancho, escena.Alto);

        // Los vértices en pantalla y su profundidad.
        var pantalla = new Punto2D[g.Vertices.Length];
        var profundidad = new double[g.Vertices.Length];

        for (var i = 0; i < g.Vertices.Length; i++)
        {
            (pantalla[i], profundidad[i]) = cam.Proyectar(g.Vertices[i]);
        }

        // Las caras y las demandas, con su profundidad, para el pintor.
        var pintables = new List<(double Profundidad, Primitiva Primitiva)>(g.Caras.Count + d.Demandas.Count);
        var arista = Malla ? (Oscuro ? AristaOscura : AristaClara) : Color32.Transparente;
        var grosor = Malla ? 0.6 : 0.0;

        foreach (var c in g.Caras)
        {
            var puntos = new Punto2D[c.Vertices.Length];
            var suma = 0.0;

            for (var i = 0; i < puntos.Length; i++)
            {
                puntos[i] = pantalla[c.Vertices[i]];
                suma += profundidad[c.Vertices[i]];
            }

            var media = suma / puntos.Length;
            var relleno = c.Normal.Por(cam.AlOjo) >= 0 ? c.DeFrente : c.PorDetras;
            pintables.Add((media, new Poligono(puntos, relleno, arista, grosor) { Capa = "superficie", Profundidad = media }));
        }

        for (var i = 0; i < d.Demandas.Count; i++)
        {
            var (s, z) = cam.Proyectar(g.Demandas[i]);
            var color = d.Demandas[i].Cumple ? Cumple : NoCumple;
            pintables.Add((z, new Circulo(s, 4, color, Negro, 0.9) { Capa = "demandas", Profundidad = z }));
        }

        // De la más lejana a la más cercana; las que empatan, en el orden en que entraron (OrderBy es estable).
        escena.Primitivas.AddRange(pintables.OrderByDescending(x => x.Profundidad).Select(x => x.Primitiva));

        // Encima de todo: los ejes con flecha, desde el origen.
        Eje(escena, cam, new Vector3D(1, 0, 0), 1.18, RojoMx);
        Eje(escena, cam, new Vector3D(0, 1, 0), 1.18, VerdeMy);
        Eje(escena, cam, new Vector3D(0, 0, 1), g.LargoP, AzulP);

        // El contorno resaltado a la altura de su Pu y su demanda, más grande.
        if (resaltada is int r && r >= 0 && r < d.Demandas.Count)
        {
            var de = d.Demandas[r];

            if (de.Contorno.Count > 2)
            {
                var puntos = de.Contorno.Select(m => cam.Proyectar(g.EnLaEscena(de.Demanda.Pu, m.Mx, m.My)).Pantalla).ToArray();
                escena.Primitivas.Add(new Polilinea(puntos, Contorno, 2.4, true) { Capa = "contorno" });
            }

            var (s, _) = cam.Proyectar(g.Demandas[r]);
            escena.Primitivas.Add(new Circulo(s, 6.5, de.Cumple ? Cumple : NoCumple, Negro, 1.2) { Capa = "resaltada" });
        }

        // Los rótulos de los ejes, un poco más allá de la punta, del color de su eje.
        Rotulo(escena, cam, "Mx", new Vector3D(GeometriaDelDiagrama.RotuloM, 0, 0), RojoMx);
        Rotulo(escena, cam, "My", new Vector3D(0, GeometriaDelDiagrama.RotuloM, 0), VerdeMy);
        Rotulo(escena, cam, "P", new Vector3D(0, 0, g.RotuloP), AzulP);
        return escena;
    }

    /// <summary>La demanda que queda bajo el cursor (a menos de <paramref name="radio"/> píxeles), para el tooltip y el clic; la más cercana al cursor, y si empatan, la más cercana al ojo.</summary>
    public int? DemandaEn(DiagramaDeInteraccion3D d, double ancho, double alto, Punto2D cursor, double radio = 7)
    {
        ArgumentNullException.ThrowIfNull(d);

        if (d.Demandas.Count == 0 || !(ancho >= 1 && alto >= 1))
        {
            return null;
        }

        var g = d.Geometria;
        var cam = Camara(g, ancho, alto);
        int? mejor = null;
        var distancia = double.PositiveInfinity;
        var profundidad = double.PositiveInfinity;

        for (var i = 0; i < g.Demandas.Length; i++)
        {
            var (s, z) = cam.Proyectar(g.Demandas[i]);
            var dist = Math.Sqrt(((s.X - cursor.X) * (s.X - cursor.X)) + ((s.Y - cursor.Y) * (s.Y - cursor.Y)));

            if (dist > radio)
            {
                continue;
            }

            if (dist < distancia - 1e-9 || (Math.Abs(dist - distancia) <= 1e-9 && z < profundidad))
            {
                mejor = i;
                distancia = dist;
                profundidad = z;
            }
        }

        return mejor;
    }

    /// <summary>
    /// Dónde cae en pantalla un punto (P, Mx, My) del diagrama (kg y kg-cm) con esta vista, y su
    /// profundidad (mayor = más lejos del ojo): para poner algo junto a una demanda o comprobar la vista.
    /// </summary>
    public (Punto2D Pantalla, double Profundidad) Proyectar(DiagramaDeInteraccion3D d, double ancho, double alto, double p, double mx, double my)
    {
        ArgumentNullException.ThrowIfNull(d);
        var g = d.Geometria;
        return Camara(g, Math.Max(1, ancho), Math.Max(1, alto)).Proyectar(g.EnLaEscena(p, mx, my));
    }

    private static double Normalizar(double grados)
    {
        var a = grados % 360;
        return a <= -180 ? a + 360 : a > 180 ? a - 360 : a;
    }

    private CamaraOrtografica Camara(GeometriaDelDiagrama g, double ancho, double alto)
    {
        var az = _azimut * Math.PI / 180;
        var el = _elevacion * Math.PI / 180;
        var (sa, ca) = Math.SinCos(az);
        var (se, ce) = Math.SinCos(el);
        var alOjo = new Vector3D(ce * ca, ce * sa, se);
        var derecha = new Vector3D(-sa, ca, 0);
        var arriba = new Vector3D(-se * ca, -se * sa, ce);
        var base0 = Math.Max(1e-6, ((Math.Min(ancho, alto) / 2) - Margen) / g.Radio);
        return new CamaraOrtografica(g.Objetivo, derecha, arriba, alOjo, base0 * _zoom, (ancho / 2) + DesplazamientoX, (alto / 2) + DesplazamientoY);
    }

    /// <summary>Un eje: la línea del origen a la base de la punta y la punta (un cono como el de ArrowHelper: 0.1 de largo y 0.025 de radio).</summary>
    private static void Eje(Escena2D escena, CamaraOrtografica cam, Vector3D direccion, double largo, Color32 color)
    {
        const double largoDeLaPunta = 0.1;
        const double radioDeLaPunta = 0.025;
        var punta = largo * direccion;
        var baseDeLaPunta = (largo - largoDeLaPunta) * direccion;
        escena.Primitivas.Add(new Linea(cam.Proyectar(new Vector3D(0, 0, 0)).Pantalla, cam.Proyectar(baseDeLaPunta).Pantalla, color, 1.6) { Capa = "ejes" });

        // La silueta del cono en esta vista: la envolvente convexa del vértice y del círculo de su base.
        var (u, v) = direccion.Z != 0 ? (new Vector3D(1, 0, 0), new Vector3D(0, 1, 0))
            : direccion.Y != 0 ? (new Vector3D(1, 0, 0), new Vector3D(0, 0, 1))
            : (new Vector3D(0, 1, 0), new Vector3D(0, 0, 1));
        var puntos = new List<Punto2D>(17) { cam.Proyectar(punta).Pantalla };

        for (var i = 0; i < 16; i++)
        {
            var (s, c) = Math.SinCos(2 * Math.PI * i / 16);
            puntos.Add(cam.Proyectar(baseDeLaPunta + (radioDeLaPunta * ((c * u) + (s * v)))).Pantalla);
        }

        escena.Primitivas.Add(new Poligono(EnvolventeConvexa(puntos), color, Color32.Transparente, 0) { Capa = "ejes" });
    }

    private static void Rotulo(Escena2D escena, CamaraOrtografica cam, string texto, Vector3D donde, Color32 color) =>
        escena.Primitivas.Add(new Texto(cam.Proyectar(donde).Pantalla, texto, color, 13, AlineacionHorizontal.Centro, AlineacionVertical.Centro, true)
        {
            Capa = "rotulos"
        });

    /// <summary>La envolvente convexa (cadena monótona de Andrew), en sentido horario en pantalla.</summary>
    private static List<Punto2D> EnvolventeConvexa(List<Punto2D> puntos)
    {
        var p = puntos.Distinct().OrderBy(q => q.X).ThenBy(q => q.Y).ToList();

        if (p.Count < 3)
        {
            return p;
        }

        static double Giro(Punto2D o, Punto2D a, Punto2D b) => ((a.X - o.X) * (b.Y - o.Y)) - ((a.Y - o.Y) * (b.X - o.X));

        var casco = new List<Punto2D>(p.Count * 2);

        for (var pasada = 0; pasada < 2; pasada++)
        {
            var inicio = casco.Count;

            foreach (var q in pasada == 0 ? p : Enumerable.Reverse(p))
            {
                while (casco.Count >= inicio + 2 && Giro(casco[^2], casco[^1], q) <= 0)
                {
                    casco.RemoveAt(casco.Count - 1);
                }

                casco.Add(q);
            }

            casco.RemoveAt(casco.Count - 1);
        }

        return casco;
    }
}

/// <summary>Un vector de la escena 3D.</summary>
internal readonly record struct Vector3D(double X, double Y, double Z)
{
    public static Vector3D operator +(Vector3D a, Vector3D b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);

    public static Vector3D operator -(Vector3D a, Vector3D b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);

    public static Vector3D operator *(double k, Vector3D a) => new(k * a.X, k * a.Y, k * a.Z);

    /// <summary>Producto punto.</summary>
    public double Por(Vector3D b) => (X * b.X) + (Y * b.Y) + (Z * b.Z);

    public double Norma => Math.Sqrt(Por(this));

    public Vector3D Unitario()
    {
        var n = Norma;
        return n > 0 ? (1 / n) * this : this;
    }
}

/// <summary>Una cámara ortográfica ya encuadrada: el punto al que mira, sus tres ejes y la escala en píxeles.</summary>
internal readonly record struct CamaraOrtografica(
    Vector3D Objetivo, Vector3D Derecha, Vector3D Arriba, Vector3D AlOjo, double Escala, double CentroX, double CentroY)
{
    /// <summary>El punto en pantalla (y hacia abajo) y su profundidad (mayor = más lejos del ojo).</summary>
    public (Punto2D Pantalla, double Profundidad) Proyectar(Vector3D p)
    {
        var q = p - Objetivo;
        return (new Punto2D(CentroX + (Escala * q.Por(Derecha)), CentroY - (Escala * q.Por(Arriba))), -q.Por(AlOjo));
    }
}

/// <summary>Una cara de la malla: sus vértices (índices en <see cref="GeometriaDelDiagrama.Vertices"/>), su normal hacia afuera y su color de cada lado.</summary>
internal sealed record CaraDeLaMalla(int[] Vertices, Vector3D Normal, Color32 DeFrente, Color32 PorDetras);

/// <summary>
/// La malla y las demandas en coordenadas de la escena, con las caras ya armadas, coloreadas y
/// sombreadas: lo que no depende de la vista. Se arma una vez por diagrama.
/// </summary>
internal sealed class GeometriaDelDiagrama
{
    /// <summary>Hasta dónde llegan los ejes Mx y My.</summary>
    public const double LargoM = 1.18;

    /// <summary>Dónde van los rótulos de Mx y My.</summary>
    public const double RotuloM = 1.28;

    /// <summary>La opacidad de la superficie (la del original).</summary>
    public const double Opacidad = 0.82;

    /// <summary>La luz ambiente del original.</summary>
    public const double Ambiente = 0.75;

    /// <summary>Hacia la luz direccional del original, que está en (2, −3, 4).</summary>
    private static readonly Vector3D HaciaLaLuz = new Vector3D(2, -3, 4).Unitario();

    private readonly double _escalaM;
    private readonly double _escalaP;

    public GeometriaDelDiagrama(DiagramaDeInteraccion3D d)
    {
        _escalaM = 1.0 / d.MomentoMaximo;
        _escalaP = DiagramaDeInteraccion3D.AlturaDeLaEscena / d.CargaMaxima;
        var n = d.Malla.Count;
        var m = n == 0 ? 0 : d.Malla[0].Count;
        Vertices = new Vector3D[n * m];

        for (var k = 0; k < n; k++)
        {
            for (var j = 0; j < m; j++)
            {
                var q = d.Malla[k][j];
                Vertices[(k * m) + j] = EnLaEscena(q.P, q.Mx, q.My);
            }
        }

        ZMinima = Vertices.Length == 0 ? 0 : Vertices.Min(v => v.Z);
        ZMaxima = Vertices.Length == 0 ? 0 : Vertices.Max(v => v.Z);
        Objetivo = new Vector3D(0, 0, (ZMinima + ZMaxima) / 2);
        LargoP = Math.Max(ZMaxima, 0) + 0.22;
        RotuloP = LargoP + 0.12;
        Demandas = d.Demandas.Select(x => EnLaEscena(x.Demanda.Pu, x.Demanda.Mux, x.Demanda.Muy)).ToArray();
        Caras = ArmarCaras(n, m);

        // La esfera del encuadre: todo lo que se dibuja, visto desde el punto al que mira la cámara.
        var extremos = new[]
        {
            new Vector3D(0, 0, 0), new Vector3D(LargoM, 0, 0), new Vector3D(0, LargoM, 0), new Vector3D(0, 0, LargoP),
            new Vector3D(RotuloM, 0, 0), new Vector3D(0, RotuloM, 0), new Vector3D(0, 0, RotuloP)
        };
        Radio = Math.Max(1e-6, Vertices.Concat(Demandas).Concat(extremos).Max(v => (v - Objetivo).Norma));
    }

    /// <summary>Los vértices de la malla, el meridiano k y el punto j en k·(puntos) + j.</summary>
    public Vector3D[] Vertices { get; }

    /// <summary>Las demandas, en el orden del diagrama.</summary>
    public Vector3D[] Demandas { get; }

    /// <summary>Las caras de la malla.</summary>
    public IReadOnlyList<CaraDeLaMalla> Caras { get; }

    /// <summary>La z menor de la malla.</summary>
    public double ZMinima { get; }

    /// <summary>La z mayor de la malla.</summary>
    public double ZMaxima { get; }

    /// <summary>El punto al que mira la cámara: (0, 0, zc), a media altura de la superficie.</summary>
    public Vector3D Objetivo { get; }

    /// <summary>El radio de la esfera del encuadre, unidades de la escena.</summary>
    public double Radio { get; }

    /// <summary>Hasta dónde llega el eje P: máx(zmáx, 0) + 0.22, como en el original.</summary>
    public double LargoP { get; }

    /// <summary>Dónde va el rótulo de P.</summary>
    public double RotuloP { get; }

    /// <summary>Un punto (kg y kg-cm) en coordenadas de la escena.</summary>
    public Vector3D EnLaEscena(double p, double mx, double my) => new(mx * _escalaM, my * _escalaM, p * _escalaP);

    private List<CaraDeLaMalla> ArmarCaras(int n, int m)
    {
        var crudas = new List<(int[] Vertices, Vector3D Normal, Vector3D Centro, double Z)>(n * Math.Max(0, m - 1));

        for (var k = 0; k < n; k++)
        {
            var k1 = (k + 1) % n;

            for (var j = 0; j + 1 < m; j++)
            {
                var indices = Distintos(new[] { (k * m) + j, (k1 * m) + j, (k1 * m) + j + 1, (k * m) + j + 1 });

                if (indices.Length < 3)
                {
                    continue;
                }

                // Normal de Newell: sirve igual para un cuadrilátero alabeado que para un triángulo.
                double nx = 0, ny = 0, nz = 0, cx = 0, cy = 0, cz = 0;

                for (var i = 0; i < indices.Length; i++)
                {
                    var a = Vertices[indices[i]];
                    var b = Vertices[indices[(i + 1) % indices.Length]];
                    nx += (a.Y - b.Y) * (a.Z + b.Z);
                    ny += (a.Z - b.Z) * (a.X + b.X);
                    nz += (a.X - b.X) * (a.Y + b.Y);
                    cx += a.X;
                    cy += a.Y;
                    cz += a.Z;
                }

                var centro = (1.0 / indices.Length) * new Vector3D(cx, cy, cz);
                crudas.Add((indices, new Vector3D(nx, ny, nz), centro, centro.Z));
            }
        }

        // Todas las caras tienen la misma orientación (la malla es una rejilla); hacia afuera es la
        // que, sumada sobre la superficie, se aleja del centro de los vértices.
        var referencia = Vertices.Length == 0 ? default
            : (1.0 / Vertices.Length) * new Vector3D(Vertices.Sum(v => v.X), Vertices.Sum(v => v.Y), Vertices.Sum(v => v.Z));
        var signo = crudas.Sum(c => c.Normal.Por(c.Centro - referencia)) < 0 ? -1.0 : 1.0;
        var rango = ZMaxima - ZMinima;
        var caras = new List<CaraDeLaMalla>(crudas.Count);

        foreach (var (vertices, normal, _, z) in crudas)
        {
            var t = rango > 1e-12 ? Math.Clamp((z - ZMinima) / rango, 0, 1) : 0.5;
            var color = Color32.Hsl((1 - t) * 240, 1, 0.5, Opacidad);
            var afuera = (signo * normal).Unitario();
            var luz = afuera.Por(HaciaLaLuz);
            caras.Add(new CaraDeLaMalla(vertices, afuera,
                color.Escalado(Ambiente + ((1 - Ambiente) * Math.Max(0, luz))),
                color.Escalado(Ambiente + ((1 - Ambiente) * Math.Max(0, -luz)))));
        }

        return caras;
    }

    /// <summary>Los índices sin los vértices repetidos seguidos (los polos): un cuadrilátero que toca un polo queda en triángulo.</summary>
    private int[] Distintos(int[] indices)
    {
        var lista = new List<int>(indices.Length);

        foreach (var i in indices)
        {
            if (lista.Count == 0 || !Iguales(Vertices[lista[^1]], Vertices[i]))
            {
                lista.Add(i);
            }
        }

        while (lista.Count > 1 && Iguales(Vertices[lista[0]], Vertices[lista[^1]]))
        {
            lista.RemoveAt(lista.Count - 1);
        }

        return lista.ToArray();
    }

    private static bool Iguales(Vector3D a, Vector3D b) => Math.Abs(a.X - b.X) <= 1e-12 && Math.Abs(a.Y - b.Y) <= 1e-12 && Math.Abs(a.Z - b.Z) <= 1e-12;
}
