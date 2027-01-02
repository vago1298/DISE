using System.Globalization;
using System.Text.Json;
using CadLink.Diseno.Graficos;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Salida;

// ============================================================================
//  LOS MODOS 1, 2 Y 3 DEFORMADOS EN 3D, EN LA MEMORIA (2.3.3, DEBAJO DE LA TABLA DE MODOS)
//
//  «En el capitulo 2.3.3 donde dice modos de vibrar, cuando se agrega la tabla con sus modos de vibrar,
//  hasta abajo, de la ultima parte de la tabla deben ir capturas de pantalla del modelo 3D deformado
//  conforme a su modo de vibrar, debe salir el modo 1, 2 y 3, con su respectivo periodo y direccion de
//  movimiento, que sea una captura del modelo 3D con colores que se vean bien.»
//
//  LOS DATOS son los de la animacion de la hoja MODOS (Calculo/ModosDeHoja, Salida/ModosHtml): el modelo que
//  las macros del libro guardan en _DATOS al extraer los modos de ETABS o SAP2000 (los nudos, las barras, los
//  muros y las losas) y la forma de cada modo en milesimas del nudo que mas se mueve (ModoAnimado.Forma, quepa
//  o no en la pagina), con lo que dice TBL_MODOS (periodo y masas UX, UY y RZ). Sin modelo guardado no sale
//  nada: un aviso dice por que (el de la animacion).
//
//  CADA FIGURA es numerada (va al indice de figuras) despues de la tabla de la hoja, que es lo ultimo que la
//  hoja pone en la memoria (su area de impresion es la tabla). Es una escena 2D del motor (Escena2D) que en la
//  vista previa va como SVG y en el Word como EMF vectorial (DibujosDeLaMemoria, EmfDeEscena), como el refuerzo
//  de los muros: nitida con cualquier zoom, sin Excel, sin capturar la pantalla y sin instalar nada. El papel
//  de la vista previa es blanco en los dos temas de la ventana, como el Word.
//
//  EL DIBUJO es la «captura» del modelo en la vista 3D de ETABS (planta 225°, elevacion 35°, la de la
//  animacion), ortografica, proyectada aqui:
//    - la estructura sin deformar en gris claro y delgado, debajo de todo;
//    - la deformada con el nudo que mas se mueve a Amplificacion·H de su lugar (H la altura del modelo; si es
//      plano, su lado mayor), con un minimo de AmplificacionEnPlanta del lado mayor de la planta para que un
//      edificio bajo y ancho tambien se vea moverse. Los muros y las losas translucidos y ordenados del mas
//      lejano al mas cercano (el pintor), cada uno del color de su |u| promedio; encima, las barras gruesas,
//      cada una en cuatro tramos con el color del |u| de su lugar;
//    - el color va de azul (no se mueve) a verde, amarillo y rojo (el que mas se mueve), con su escala a la
//      derecha (|u| / |u|max) y la triada X, Y, Z en la esquina, en rojo, verde y azul como en ETABS. La escala
//      del dibujo es la misma en las tres figuras.
//  El EMF no tiene transparencia: EmfDeEscena compone el color de cada area con lo que ya se pinto debajo
//  (por eso llevan Profundidad), y las barras van encima de las areas en los dos formatos.
//
//  RONDA 26: la estructura (la deformada y la sin deformar) ya no va como esos poligonos: RasterDeLaMalla la pinta como una captura de
//  ETABS, con los muros y las losas opacos y partidos en su malla, el color suave de cada pixel y un z-buffer (ver RasterDeLaMalla.cs);
//  el titulo, la escala y la triada siguen como vector encima. La figura va del alto en que caben dos por hoja (DosPorHoja).
//
//  EL PIE: «Modo 1: T = 0.310 s, dirección predominante: traslación en Y (UY = 75.1 %)». La direccion es la
//  de la mayor razon de masa de TBL_MODOS (UX, UY o RZ); si la tabla no la dice, la de la forma del modo: la
//  traslacion media en X, en Y o el giro medio alrededor del centro de la planta, la mayor.
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>Los modos 1, 2 y 3 deformados del libro MODOS DE VIBRACION, como figuras de la memoria (ver el encabezado del archivo).</summary>
internal sealed class ModosEnLaMemoria : IDibujoDeLaMemoria
{
    public string Nombre => "los modos de vibrar en 3D";

    // Sin leer la hoja: la del ancla de la animacion (GRAF_ANCLA o, sin ella, TBL_MODOS) de un libro con el modelo en _DATOS,
    // la misma regla de ModosDeHoja.Leer.
    public bool PuedeLlevar(LibroConFormato libro, string hoja)
    {
        var n = libro.Nombres;

        if (!new[]
            {
                ModosDeHoja.NombreNudos, ModosDeHoja.NombreConexiones, ModosDeHoja.NombreDesplazamientos, ModosDeHoja.NombreNumeroDeNudos,
                ModosDeHoja.NombreNumeroDeConexiones, ModosDeHoja.NombreNumeroDeModos,
            }.All(n.ContainsKey))
        {
            return false;
        }

        var ancla = n.TryGetValue(ModosDeHoja.NombreAncla, out var a) ? a : n.TryGetValue(ModosDeHoja.NombreTabla, out var t) ? t : default;
        return ancla.Hoja is not null && string.Equals(ancla.Hoja, hoja, StringComparison.OrdinalIgnoreCase);
    }

    public IReadOnlyList<FiguraDeCadLink> Figuras(HojaParaDibujar hoja, List<string> avisos)
    {
        if (ModosDeHoja.Leer(hoja.Calculo, hoja.Libro, hoja.Hoja, vivos: null) is not { } app)
        {
            return Array.Empty<FiguraDeCadLink>();
        }

        return ModosEnTresD.Figuras(app, avisos, hoja.Estilo3D);
    }
}

/// <summary>Los modos de vibrar deformados en una vista 3D, como escenas 2D (para la memoria).</summary>
public static class ModosEnTresD
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Cuantos modos van: el 1, el 2 y el 3.</summary>
    public const int Modos = 3;

    /// <summary>El lienzo, px: al ancho util de la hoja carta (504 pt) a 0.75 pt por px.</summary>
    public const double AnchoPx = 672;

    public const double AltoPx = 440;

    /// <summary>La vista: la 3D de ETABS (la de la animacion de la hoja, ModosHtml).</summary>
    public const double Azimut = ModosHtml.AzimutInicial;

    public const double Elevacion = ModosHtml.ElevacionInicial;

    /// <summary>El nudo que mas se mueve se dibuja a esta fraccion de la altura del modelo…</summary>
    public const double Amplificacion = 0.10;

    /// <summary>…o, si es mas, a esta fraccion del lado mayor de la planta (un edificio bajo y ancho).</summary>
    public const double AmplificacionEnPlanta = 0.06;

    /// <summary>Las opacidades de las losas y de los muros de la deformada.</summary>
    public const double OpacidadLosa = 0.40;

    public const double OpacidadMuro = 0.55;

    // Lo que ocupa cada cosa en el lienzo, px.
    private const double Margen = 10;
    private const double ArribaDibujo = 64;
    private const double AnchoLeyenda = 112;
    private const double GrosorBarra = 2.2;
    private const double GrosorSinDeformar = 0.8;
    private const int TramosPorBarra = 4;

    private static readonly Color32 Negro = Color32.Rgb(31, 35, 40);
    private static readonly Color32 Tenue = Color32.Rgb(107, 114, 128);
    private static readonly Color32 SinDeformar = Color32.Rgb(184, 190, 199);

    // Los ejes de la triada, los de la animacion en el tema claro (ModosHtml.Paleta).
    private static readonly Color32 EjeX = Color32.DeHex("#d11f1f");
    private static readonly Color32 EjeY = Color32.DeHex("#1a8f3a");
    private static readonly Color32 EjeZ = Color32.DeHex("#1f4fd1");

    /// <summary>La escala de colores, de |u| = 0 a |u| = |u|max: azul, cian, verde, amarillo y rojo.</summary>
    private static readonly (double T, Color32 C)[] Escala =
    {
        (0.00, Color32.Rgb(40, 70, 200)),
        (0.25, Color32.Rgb(20, 160, 215)),
        (0.50, Color32.Rgb(40, 175, 75)),
        (0.75, Color32.Rgb(240, 200, 30)),
        (1.00, Color32.Rgb(215, 40, 30)),
    };

    /// <summary>Las paradas de la escala de colores (para la vista 3D de DESPLAZAMIENTOS HORIZONTALES, que pinta con la misma).</summary>
    internal static IReadOnlyList<(double T, Color32 C)> Paradas => Escala;

    /// <summary>El color de |u| / |u|max (de 0 a 1) en la escala.</summary>
    public static Color32 ColorDe(double t)
    {
        t = double.IsFinite(t) ? Math.Clamp(t, 0, 1) : 0;

        for (var i = 1; i < Escala.Length; i++)
        {
            if (t <= Escala[i].T)
            {
                var (t0, a) = Escala[i - 1];
                var (t1, b) = Escala[i];
                var f = (t - t0) / (t1 - t0);
                static byte M(byte x, byte y, double f) => (byte)Math.Round(x + ((y - x) * f));
                return Color32.Rgb(M(a.R, b.R, f), M(a.G, b.G, f), M(a.B, b.B, f));
            }
        }

        return Escala[^1].C;
    }

    // ---------------------------------------------------------------- el modelo

    /// <summary>El modelo de la animacion: coordenadas de los nudos, barras (pares de indices) y areas (muro, vertices).</summary>
    internal sealed record Modelo(double[] Xyz, int[] Barras, List<(bool Muro, int[] V)> Areas, double Altura)
    {
        public int Nudos => Xyz.Length / 3;

        /// <summary>Las secciones leidas de su libro para «Extruido» (ronda 23), o null.</summary>
        public SeccionesDelModelo? Secciones { get; init; }
    }

    internal static Modelo? LeerModelo(ModosApp app)
    {
        if (app.Datos is null)
        {
            return null;
        }

        using var d = JsonDocument.Parse(app.Datos);
        var r = d.RootElement;
        var xyz = r.GetProperty("n").EnumerateArray().Select(x => x.GetDouble()).ToArray();
        var barras = r.GetProperty("b").EnumerateArray().Select(x => x.GetInt32()).ToArray();
        var plano = r.GetProperty("a").EnumerateArray().Select(x => x.GetInt32()).ToArray();
        var areas = new List<(bool, int[])>();

        for (var i = 0; i + 1 < plano.Length;)
        {
            var nv = plano[i + 1];
            areas.Add((plano[i] != 0, plano.Skip(i + 2).Take(nv).ToArray()));
            i += 2 + nv;
        }

        return new Modelo(xyz, barras, areas, app.Altura > 0 ? app.Altura : 1) { Secciones = app.Secciones };
    }

    // ---------------------------------------------------------------- las figuras

    /// <summary>
    /// Las figuras de los modos 1, 2 y 3 (los primeros tres guardados) con su pie; ninguna sin modelo. Lo que no se puede dibujar
    /// va en «avisos».
    /// </summary>
    public static IReadOnlyList<FiguraDeCadLink> Figuras(ModosApp app, List<string> avisos, string? estilo3D = null)
    {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentNullException.ThrowIfNull(avisos);

        if (app.Aviso is not null || LeerModelo(app) is not { } m || m.Nudos < 2)
        {
            avisos.Add("los modos 1, 2 y 3 deformados no se dibujan: " + (app.Aviso ?? "el libro no tiene un modelo guardado."));
            return Array.Empty<FiguraDeCadLink>();
        }

        var modos = new List<(ModoAnimado Modo, double[] U)>();

        foreach (var modo in app.Modos.Take(Modos))
        {
            if (modo.Forma is not { } q || q.Count != m.Xyz.Length)
            {
                avisos.Add($"el modo {modo.Numero.ToString(Inv)} no trae desplazamientos en DAT_DESPL: no se dibuja deformado (vuelve a pulsar «Extraer Modos»).");
                continue;
            }

            modos.Add((modo, q.Select(v => v / 1000.0).ToArray()));
        }

        if (app.Modos.Count < Modos)
        {
            avisos.Add(app.Modos.Count == 0
                ? "el libro no tiene modos guardados: no se dibujan los modos deformados."
                : $"el libro solo tiene {app.Modos.Count.ToString(Inv)} modo{(app.Modos.Count == 1 ? "" : "s")} guardado{(app.Modos.Count == 1 ? "" : "s")}: se dibuja{(app.Modos.Count == 1 ? "" : "n")} ese{(app.Modos.Count == 1 ? "" : "s")}.");
        }

        if (modos.Count == 0)
        {
            return Array.Empty<FiguraDeCadLink>();
        }

        // Ronda 25: lo escogido en la memoria («Figuras 3D») gana a lo de la vista de la hoja.
        var extruido = EstiloDeVista3D.EnLaMemoria(estilo3D, app.Estilo);
        var (amp, escala) = Amplitud(m);
        var vista = VistaDelModelo.De(m, modos.Select(x => x.U).ToList(), amp);
        return modos.Select(x =>
        {
            var direccion = Direccion(x.Modo, m, x.U);
            var pie = Pie(x.Modo, direccion);
            var escena = Escena(m, x.Modo, x.U, amp, escala, vista, direccion);

            // Ronda 23: con «Extruido» en la hoja, las barras y las areas como solidos (SolidosDelModelo).
            if (extruido)
            {
                SolidosDelModelo.ExtruirModo(escena, m, x.U, amp, vista);
            }

            // Ronda 26: la estructura pintada con su malla y sus contornos, como una captura de ETABS (RasterDeLaMalla).
            RasterDeLaMalla.Poner(escena, m, x.U, amp, vista, soloXY: false, extruido, null, GrosorBarra);

            return new FiguraDeCadLink(pie, new[] { escena },
                "modos-3d|malla26|" + app.Huella + "|" + x.Modo.Indice.ToString(Inv) + (extruido ? "|extruido|" + (app.Secciones?.Huella ?? "por-tipo") : string.Empty)) { DosPorHoja = true };
        }).ToList();
    }

    /// <summary>A cuanto se dibuja el nudo que mas se mueve, en las unidades del modelo.</summary>
    private static (double Amplitud, string Texto) Amplitud(Modelo m)
    {
        double Lado(int d)
        {
            var (lo, hi) = (double.PositiveInfinity, double.NegativeInfinity);

            for (var i = 0; i < m.Nudos; i++)
            {
                lo = Math.Min(lo, m.Xyz[(3 * i) + d]);
                hi = Math.Max(hi, m.Xyz[(3 * i) + d]);
            }

            return hi - lo;
        }

        var (porAltura, porPlanta) = (Amplificacion * m.Altura, AmplificacionEnPlanta * Math.Max(Lado(0), Lado(1)));
        return porAltura >= porPlanta
            ? (porAltura, $"a {(100 * Amplificacion).ToString("0", Inv)} % de la altura del modelo")
            : (porPlanta, $"a {(100 * AmplificacionEnPlanta).ToString("0", Inv)} % del lado mayor de la planta");
    }

    /// <summary>La direccion que domina: (texto del pie, «X», «Y» o «RZ», si sale de la tabla).</summary>
    public sealed record DireccionDelModo(string Eje, string Texto, bool DeLaTabla);

    private static DireccionDelModo Direccion(ModoAnimado modo, Modelo m, double[] u)
    {
        if (modo.Domina is { } d && d.Razon > 0)
        {
            var masa = (100 * d.Razon).ToString("0.0", Inv);
            return d.Direccion switch
            {
                "X" => new DireccionDelModo("X", $"traslación en X (UX = {masa} %)", true),
                "Y" => new DireccionDelModo("Y", $"traslación en Y (UY = {masa} %)", true),
                _ => new DireccionDelModo("RZ", $"torsión alrededor de Z (RZ = {masa} %)", true),
            };
        }

        var eje = DeLaForma(m, u);
        return new DireccionDelModo(eje, eje switch
        {
            "X" => "traslación en X",
            "Y" => "traslación en Y",
            _ => "torsión alrededor de Z",
        } + " (según la forma del modo)", false);
    }

    /// <summary>
    /// La direccion de la forma del modo: la mayor de la traslacion media en X, la de Y y el giro medio (la componente de cada
    /// desplazamiento perpendicular a su radio, desde el centro de la planta).
    /// </summary>
    internal static string DeLaForma(double[] xyz, double[] u)
    {
        var n = xyz.Length / 3;
        var (xc, yc) = (0.0, 0.0);

        for (var i = 0; i < n; i++)
        {
            xc += xyz[3 * i] / n;
            yc += xyz[(3 * i) + 1] / n;
        }

        var (sx, sy, sr) = (0.0, 0.0, 0.0);

        for (var i = 0; i < n; i++)
        {
            var (rx, ry) = (xyz[3 * i] - xc, xyz[(3 * i) + 1] - yc);
            var r = Math.Sqrt((rx * rx) + (ry * ry));
            sx += u[3 * i];
            sy += u[(3 * i) + 1];

            if (r > 1e-9)
            {
                sr += ((rx * u[(3 * i) + 1]) - (ry * u[3 * i])) / r;
            }
        }

        var (ax, ay, ar) = (Math.Abs(sx), Math.Abs(sy), Math.Abs(sr));
        return ax >= ay && ax >= ar ? "X" : ay >= ar ? "Y" : "RZ";
    }

    private static string DeLaForma(Modelo m, double[] u) => DeLaForma(m.Xyz, u);

    /// <summary>«Modo 1: T = 0.310 s, dirección predominante: traslación en Y (UY = 75.1 %)».</summary>
    private static string Pie(ModoAnimado modo, DireccionDelModo d) =>
        $"Modo {modo.Numero.ToString(Inv)}: " + (modo.Periodo is { } t ? $"T = {t.ToString("0.000", Inv)} s" : "T sin dato en la tabla")
        + ", dirección predominante: " + d.Texto;

    // ---------------------------------------------------------------- la vista

    /// <summary>La proyeccion ortografica de la vista 3D de ETABS y la escala que hace caber todo (la misma en las tres figuras).</summary>
    internal sealed class VistaDelModelo
    {
        private double _rx, _ry, _ux, _uy, _uz, _ex, _ey, _ez;
        private double _cx, _cy, _cz;

        public double K { get; private set; }

        public double Ox { get; private set; }

        public double Oy { get; private set; }

        public static VistaDelModelo De(Modelo m, IReadOnlyList<double[]> formas, double amp) =>
            De(m, formas, amp, Margen, ArribaDibujo, AnchoPx - AnchoLeyenda - (2 * Margen), AltoPx - ArribaDibujo - Margen);

        /// <summary>La vista que hace caber la estructura y sus deformadas en el rectangulo (x, y, ancho, alto) del lienzo, px.</summary>
        public static VistaDelModelo De(Modelo m, IReadOnlyList<double[]> formas, double amp, double izquierda, double arriba, double ancho, double alto)
        {
            var a = Azimut * Math.PI / 180;
            var e = Elevacion * Math.PI / 180;
            var v = new VistaDelModelo
            {
                _rx = -Math.Sin(a), _ry = Math.Cos(a),
                _ux = -Math.Sin(e) * Math.Cos(a), _uy = -Math.Sin(e) * Math.Sin(a), _uz = Math.Cos(e),
                _ex = Math.Cos(e) * Math.Cos(a), _ey = Math.Cos(e) * Math.Sin(a), _ez = Math.Sin(e),
            };

            for (var i = 0; i < m.Nudos; i++)
            {
                v._cx += m.Xyz[3 * i] / m.Nudos;
                v._cy += m.Xyz[(3 * i) + 1] / m.Nudos;
                v._cz += m.Xyz[(3 * i) + 2] / m.Nudos;
            }

            // La caja en pantalla (con K = 1) de la estructura y de cada deformada.
            double x0 = double.PositiveInfinity, y0 = double.PositiveInfinity, x1 = double.NegativeInfinity, y1 = double.NegativeInfinity;

            void Ver(double x, double y, double z)
            {
                var (px, py) = v.Plano(x, y, z);
                (x0, x1, y0, y1) = (Math.Min(x0, px), Math.Max(x1, px), Math.Min(y0, py), Math.Max(y1, py));
            }

            for (var i = 0; i < m.Nudos; i++)
            {
                Ver(m.Xyz[3 * i], m.Xyz[(3 * i) + 1], m.Xyz[(3 * i) + 2]);

                foreach (var u in formas)
                {
                    Ver(m.Xyz[3 * i] + (amp * u[3 * i]), m.Xyz[(3 * i) + 1] + (amp * u[(3 * i) + 1]), m.Xyz[(3 * i) + 2] + (amp * u[(3 * i) + 2]));
                }
            }

            var k = Math.Min(ancho / Math.Max(1e-9, x1 - x0), alto / Math.Max(1e-9, y1 - y0));
            v.K = double.IsFinite(k) && k > 0 ? k : 1;
            v.Ox = izquierda + (ancho / 2) - (v.K * (x0 + x1) / 2);
            v.Oy = arriba + (alto / 2) - (v.K * (y0 + y1) / 2);
            return v;
        }

        /// <summary>El punto en el plano de la vista (x a la derecha, y hacia abajo), sin escala.</summary>
        private (double X, double Y) Plano(double x, double y, double z)
        {
            (x, y, z) = (x - _cx, y - _cy, z - _cz);
            return ((x * _rx) + (y * _ry), -((x * _ux) + (y * _uy) + (z * _uz)));
        }

        public Punto2D P(double x, double y, double z)
        {
            var (px, py) = Plano(x, y, z);
            return new Punto2D(Ox + (K * px), Oy + (K * py));
        }

        /// <summary>Que tan lejos queda del ojo (mayor = mas lejos).</summary>
        public double Profundidad(double x, double y, double z) => -(((x - _cx) * _ex) + ((y - _cy) * _ey) + ((z - _cz) * _ez));

        /// <summary>Hacia el ojo, a la derecha y hacia arriba de la vista (para los solidos: que caras se ven y su luz).</summary>
        internal (double X, double Y, double Z) HaciaElOjo => (_ex, _ey, _ez);

        internal (double X, double Y, double Z) Derecha => (_rx, _ry, 0);

        internal (double X, double Y, double Z) Arriba => (_ux, _uy, _uz);

        /// <summary>Un eje del modelo en pantalla (para la triada), sin escala.</summary>
        public (double X, double Y) Eje(double x, double y, double z) => ((x * _rx) + (y * _ry), -((x * _ux) + (y * _uy) + (z * _uz)));
    }

    // ---------------------------------------------------------------- la escena

    private static Escena2D Escena(Modelo m, ModoAnimado modo, double[] u, double amp, string escala, VistaDelModelo v, DireccionDelModo d)
    {
        var e = new Escena2D(AnchoPx, AltoPx);
        var n = m.Nudos;
        var sin = new Punto2D[n];
        var con = new Punto2D[n];
        var prof = new double[n];
        var mag = new double[n];

        for (var i = 0; i < n; i++)
        {
            var (x, y, z) = (m.Xyz[3 * i], m.Xyz[(3 * i) + 1], m.Xyz[(3 * i) + 2]);
            var (dx, dy, dz) = (u[3 * i], u[(3 * i) + 1], u[(3 * i) + 2]);
            sin[i] = v.P(x, y, z);
            con[i] = v.P(x + (amp * dx), y + (amp * dy), z + (amp * dz));
            prof[i] = v.Profundidad(x + (amp * dx), y + (amp * dy), z + (amp * dz));
            mag[i] = Math.Sqrt((dx * dx) + (dy * dy) + (dz * dz));
        }

        // El titulo y lo que se dibuja.
        var titulo = $"Modo {modo.Numero.ToString(Inv)}" + (modo.Periodo is { } t ? $"  ·  T = {t.ToString("0.000", Inv)} s" : string.Empty)
                     + "  ·  " + Capital(d.Texto);
        e.Primitivas.Add(new Texto(new Punto2D(Margen, 8), titulo, Negro, 13.3, AlineacionHorizontal.Izquierda, AlineacionVertical.Arriba, true) { Capa = "titulo" });
        // Sin los renglones grises que explicaban la vista y la amplificacion (ronda 23: «ese texto que subrayé quítalo en todas las capturas»).
        // La estructura sin deformar, en gris claro, debajo de todo.
        for (var b = 0; b + 1 < m.Barras.Length; b += 2)
        {
            e.Primitivas.Add(new Linea(sin[m.Barras[b]], sin[m.Barras[b + 1]], SinDeformar, GrosorSinDeformar) { Capa = "sin-deformar" });
        }

        foreach (var (_, vs) in m.Areas)
        {
            e.Primitivas.Add(new Polilinea(vs.Select(i => sin[i]).ToList(), SinDeformar, GrosorSinDeformar, true) { Capa = "sin-deformar" });
        }

        // Las areas de la deformada, de la mas lejana a la mas cercana.
        foreach (var (muro, vs, p) in m.Areas.Select(a => (a.Muro, a.V, P: a.V.Average(i => prof[i]))).OrderByDescending(a => a.P))
        {
            var c = ColorDe(vs.Average(i => mag[i]));
            e.Primitivas.Add(new Poligono(vs.Select(i => con[i]).ToList(), c.ConOpacidad(muro ? OpacidadMuro : OpacidadLosa), c.Escalado(0.72).ConOpacidad(0.9), 0.7)
            {
                Capa = muro ? "muro" : "losa",
                Profundidad = p,
            });
        }

        // Las barras de la deformada, encima, de la mas lejana a la mas cercana; cada una en tramos con el color de su |u|.
        var barras = new List<(int A, int B, double P)>(m.Barras.Length / 2);

        for (var b = 0; b + 1 < m.Barras.Length; b += 2)
        {
            barras.Add((m.Barras[b], m.Barras[b + 1], (prof[m.Barras[b]] + prof[m.Barras[b + 1]]) / 2));
        }

        foreach (var (a, b, _) in barras.OrderByDescending(x => x.P))
        {
            for (var s = 0; s < TramosPorBarra; s++)
            {
                var (t0, t1) = ((double)s / TramosPorBarra, (double)(s + 1) / TramosPorBarra);
                var tm = (t0 + t1) / 2;
                var ux = u[3 * a] + ((u[3 * b] - u[3 * a]) * tm);
                var uy = u[(3 * a) + 1] + ((u[(3 * b) + 1] - u[(3 * a) + 1]) * tm);
                var uz = u[(3 * a) + 2] + ((u[(3 * b) + 2] - u[(3 * a) + 2]) * tm);
                var c = ColorDe(Math.Sqrt((ux * ux) + (uy * uy) + (uz * uz)));
                e.Primitivas.Add(new Linea(Entre(con[a], con[b], t0), Entre(con[a], con[b], t1), c, GrosorBarra) { Capa = "barra" });
            }
        }

        Leyenda(e);
        Triada(e, v);
        return e;
    }

    private static Punto2D Entre(Punto2D a, Punto2D b, double t) => new(a.X + ((b.X - a.X) * t), a.Y + ((b.Y - a.Y) * t));

    /// <summary>La escala de colores a la derecha: |u| / |u|max de 0 (abajo) a 1 (arriba), y las dos lineas.</summary>
    private static void Leyenda(Escena2D e)
    {
        var x = AnchoPx - AnchoLeyenda + 14;
        var y0 = ArribaDibujo + 22;
        const double alto = 170, ancho = 16;
        const int pedazos = 34;
        e.Primitivas.Add(new Texto(new Punto2D(x - 4, ArribaDibujo + 2), "|u| / |u|máx", Negro, 11.3, AlineacionHorizontal.Izquierda, AlineacionVertical.Arriba, true)
        {
            Capa = "leyenda",
        });

        for (var i = 0; i < pedazos; i++)
        {
            // De arriba (1) a abajo (0); cada pedazo un poco mas alto para que no queden rayas entre ellos.
            var ya = y0 + (alto * i / pedazos);
            var yb = y0 + (alto * (i + 1) / pedazos) + (i + 1 < pedazos ? 0.6 : 0);
            var c = ColorDe(1 - ((i + 0.5) / pedazos));
            e.Primitivas.Add(new Poligono(new[] { new Punto2D(x, ya), new Punto2D(x + ancho, ya), new Punto2D(x + ancho, yb), new Punto2D(x, yb) }, c,
                Color32.Transparente, 0) { Capa = "leyenda" });
        }

        e.Primitivas.Add(new Polilinea(new[] { new Punto2D(x, y0), new Punto2D(x + ancho, y0), new Punto2D(x + ancho, y0 + alto), new Punto2D(x, y0 + alto) },
            Tenue, 0.75, true) { Capa = "leyenda" });

        foreach (var (valor, rotulo) in new[] { (1.0, "1.0  máx."), (0.75, "0.75"), (0.5, "0.5"), (0.25, "0.25"), (0.0, "0  fijo") })
        {
            var y = y0 + (alto * (1 - valor));
            e.Primitivas.Add(new Linea(new Punto2D(x + ancho, y), new Punto2D(x + ancho + 4, y), Tenue, 0.75) { Capa = "leyenda" });
            e.Primitivas.Add(new Texto(new Punto2D(x + ancho + 7, y), rotulo, Negro, 10.7, AlineacionHorizontal.Izquierda, AlineacionVertical.Centro)
            {
                Capa = "leyenda",
            });
        }

        // Las dos lineas: la deformada y la estructura sin deformar.
        var yl = y0 + alto + 26;
        e.Primitivas.Add(new Linea(new Punto2D(x - 4, yl), new Punto2D(x + 20, yl), ColorDe(0.85), GrosorBarra) { Capa = "leyenda" });
        e.Primitivas.Add(new Texto(new Punto2D(x + 26, yl), "Deformada", Negro, 10.7, AlineacionHorizontal.Izquierda, AlineacionVertical.Centro) { Capa = "leyenda" });
        yl += 18;
        e.Primitivas.Add(new Linea(new Punto2D(x - 4, yl), new Punto2D(x + 20, yl), SinDeformar, 1.4) { Capa = "leyenda" });
        e.Primitivas.Add(new Texto(new Punto2D(x + 26, yl), "Sin deformar", Negro, 10.7, AlineacionHorizontal.Izquierda, AlineacionVertical.Centro) { Capa = "leyenda" });
    }

    /// <summary>La triada X, Y, Z abajo a la izquierda, en rojo, verde y azul, como en ETABS y en la animacion.</summary>
    internal static void Triada(Escena2D e, VistaDelModelo v) => Triada(e, v, Margen + 30, AltoPx - Margen - 30);

    /// <summary>La triada con su origen en (x0, y0), px.</summary>
    internal static void Triada(Escena2D e, VistaDelModelo v, double x0, double y0)
    {
        const double largo = 28;

        foreach (var (dx, dy, dz, color, nombre) in new[] { (1.0, 0.0, 0.0, EjeX, "X"), (0.0, 1.0, 0.0, EjeY, "Y"), (0.0, 0.0, 1.0, EjeZ, "Z") })
        {
            var (px, py) = v.Eje(dx, dy, dz);
            var l = Math.Sqrt((px * px) + (py * py));

            if (l < 0.12)
            {
                e.Primitivas.Add(new Circulo(new Punto2D(x0, y0), 3.2, Color32.Transparente, color, 1.6) { Capa = "ejes" });
                e.Primitivas.Add(new Texto(new Punto2D(x0 + 9, y0 - 9), nombre, color, 11.3, AlineacionHorizontal.Centro, AlineacionVertical.Centro, true) { Capa = "ejes" });
                continue;
            }

            var (ux, uy) = (px / l, py / l);
            var punta = new Punto2D(x0 + (px * largo), y0 + (py * largo));
            e.Primitivas.Add(new Linea(new Punto2D(x0, y0), punta, color, 1.8) { Capa = "ejes" });
            e.Primitivas.Add(new Poligono(new[]
            {
                new Punto2D(punta.X + (ux * 6), punta.Y + (uy * 6)),
                new Punto2D(punta.X - (uy * 3.4), punta.Y + (ux * 3.4)),
                new Punto2D(punta.X + (uy * 3.4), punta.Y - (ux * 3.4)),
            }, color, Color32.Transparente, 0) { Capa = "ejes" });
            e.Primitivas.Add(new Texto(new Punto2D(x0 + (px * (largo + 14)), y0 + (py * (largo + 14))), nombre, color, 11.3, AlineacionHorizontal.Centro,
                AlineacionVertical.Centro, true) { Capa = "ejes" });
        }
    }

    private static string Capital(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
}
