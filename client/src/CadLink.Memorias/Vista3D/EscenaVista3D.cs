using System.Text.Json;

namespace CadLink.Memorias.Vista3D;

// ============================================================================
//  LA ESCENA DEL VISOR 3D: EL MODELO EN UN JSON COMPACTO PARA three.js
//
//  La pagina (PaginaVista3D, Motor/vista3d.js) no hace geometria de ingeniero: recibe cada pieza ya
//  resuelta y solo la extruye. Aqui se decide lo que antes decidian las vistas pintadas a mano de
//  CadLink.App (VistaModelo.cs y VistaModelo.Extruida.cs), con LAS MISMAS REGLAS, para que la vista
//  nueva no discrepe de la vieja ni del plano:
//
//    - LA BARRA (columna, trabe, diagonal) es su seccion extruida de un nudo al otro. El triedro de la
//      seccion sale como en la extruida (CarasDeBarra): la vertical de referencia, o el eje Y si la
//      barra ya es vertical, y luego el giro de los ejes locales alrededor del eje de la barra. Con los
//      signos escogidos aqui, en una columna el contorno queda EXACTAMENTE como en la planta y en
//      AutoCAD (SeccionEnPlanta.Colocar): X del contorno girada «angulo» desde la X global.
//    - EL PUNTO DE INSERCION: la Z de cada extremo mas su MovidoZ, como la extruida («las trabes
//      cuelgan de la losa, top center como en ETABS»). El movimiento en planta ya viene en X e Y.
//    - LAS MEDIDAS QUE FALTAN: una barra sin medidas sale de 12 x 12 cm, un muro sin espesor de 15 cm y
//      una losa de 10 (los respaldos de la extruida, de la planta y de PlantaDrawer).
//    - EL MURO Y LA LOSA: su poligono, su espesor y su normal (Newell, como NormalDe de la extruida); la
//      pagina lo extruye medio espesor a cada lado de su plano.
//
//  Las secciones iguales se escriben una sola vez (la tabla «secciones») y cada barra dice cual usa:
//  en un edificio hay miles de barras y unas pocas decenas de secciones.
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>Lo que se ve en el visor 3D: el tema, los filtros y el corte.</summary>
public sealed class EstadoVista3D
{
    public bool Oscuro { get; set; }

    public bool VerColumnas { get; set; } = true;

    public bool VerTrabes { get; set; } = true;

    public bool VerDiagonales { get; set; } = true;

    public bool VerMuros { get; set; } = true;

    public bool VerLosas { get; set; } = true;

    /// <summary>El nombre del eje del corte; vacío = sin corte.</summary>
    public string CorteEje { get; set; } = string.Empty;

    /// <summary><c>true</c> si el eje del corte es de los verticales (X constante).</summary>
    public bool CorteEnX { get; set; }

    public double CorteOrdenada { get; set; }

    /// <summary>La rebanada del corte, en metros (la de <c>VistaModelo.CorteEspesorM</c>).</summary>
    public double CorteEspesorM { get; set; } = 0.6;

    /// <summary>Qué lado del corte se mira: el de las coordenadas mayores, o el otro.</summary>
    public bool CorteHaciaMas { get; set; } = true;
}

/// <summary>Arma el JSON de la escena del visor 3D.</summary>
public static class EscenaVista3D
{
    /// <summary>La medida de una barra que no trae la suya (la de la vista extruida).</summary>
    public const double MedidaPorOmision = 0.12;

    /// <summary>El espesor de un muro sin espesor (el de PlantaDrawer y la planta).</summary>
    public const double EspesorMuroPorOmision = 0.15;

    /// <summary>El de una losa sin espesor: la más delgada que se construye.</summary>
    public const double EspesorLosaPorOmision = 0.10;

    /// <summary>Por debajo de esto una medida se toma por no dada (lo mismo que las vistas viejas).</summary>
    private const double Minima = 0.01;

    /// <summary>
    /// El triedro de una barra: sus dos nudos (con el punto de inserción) y las direcciones de la
    /// X y la Y de su contorno. <c>null</c> si la barra no tiene largo.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Es el de <c>VistaModelo.CarasDeBarra</c>: <c>n1 = eje × ref</c> y <c>n2 = eje × n1</c>, con
    /// <c>ref</c> la vertical o, si la barra es vertical, el eje Y. Aquí se usan cambiados de signo
    /// —<c>U = −n1</c>, <c>V = −n2</c>— que es el mismo prisma (un rectángulo no tiene signo) pero
    /// deja <c>U × V = eje</c> y, en la columna, la X del contorno sobre la X global y la Y sobre la
    /// Y: la sección queda como la pone <c>SeccionEnPlanta.Colocar</c> en la planta. En una trabe,
    /// <c>V</c> apunta hacia arriba, así que el patín de una T queda arriba, como se construye.
    /// </para>
    /// <para>
    /// La columna se recorre siempre <b>de abajo hacia arriba</b>: si el modelo la trajera al revés, el
    /// triedro saldría espejado y una sección en L o en C se vería volteada respecto de la planta.
    /// </para>
    /// </remarks>
    public static ((double X, double Y, double Z) P1, (double X, double Y, double Z) P2,
        (double X, double Y, double Z) U, (double X, double Y, double Z) V)? TriedroDeBarra(Pieza3D p)
    {
        var p1 = (X: p.X1, Y: p.Y1, Z: p.Z1 + p.MovidoZI);
        var p2 = (X: p.X2, Y: p.Y2, Z: p.Z2 + p.MovidoZJ);

        var eje = Restar(p2, p1);
        var largo = Norma(eje);

        if (largo < 1e-9)
        {
            return null;
        }

        eje = Escalar(eje, 1 / largo);

        var vertical = Math.Abs(eje.Z) > 0.99;

        if (vertical && eje.Z < 0)
        {
            (p1, p2) = (p2, p1);
            eje = Escalar(eje, -1);
        }

        var referencia = vertical ? (X: 0d, Y: 1d, Z: 0d) : (X: 0d, Y: 0d, Z: 1d);
        var u = Cruz(referencia, eje);
        var lu = Norma(u);

        if (lu < 1e-9)
        {
            return null;
        }

        u = Escalar(u, 1 / lu);
        var v = Cruz(eje, u);

        // El giro de los ejes locales 2 y 3 alrededor del eje 1 (GetLocalAxes), como en la extruida.
        if (Math.Abs(p.AnguloGrados) > 1e-9)
        {
            var a = p.AnguloGrados * Math.PI / 180;
            var (ca, sa) = (Math.Cos(a), Math.Sin(a));
            var giradaU = Sumar(Escalar(u, ca), Escalar(v, sa));
            var giradaV = Restar(Escalar(v, ca), Escalar(u, sa));
            u = giradaU;
            v = giradaV;
        }

        return (p1, p2, u, v);
    }

    /// <summary>
    /// La sección con la que se extruye una barra: su contorno y su hueco, o su radio si es redonda.
    /// </summary>
    /// <remarks>
    /// Si el lector no dio medidas, o la forma no dio contorno, se usa el rectángulo de las medidas que
    /// haya (12 cm las que falten): es mejor un prisma delgado que una barra que desaparece del dibujo
    /// sin avisar, que es el criterio de la vista extruida.
    /// </remarks>
    public static (double[] Contorno, double[] Hueco, double Radio, double RadioInterior) SeccionDeBarra(Pieza3D p)
    {
        var b = p.Ancho > Minima ? p.Ancho : MedidaPorOmision;
        var h = p.Peralte > Minima ? p.Peralte : MedidaPorOmision;

        if (p.Redonda)
        {
            var r = b / 2;
            var ri = p.RadioInterior > 1e-6 && p.RadioInterior < r ? p.RadioInterior : 0;
            return (Array.Empty<double>(), Array.Empty<double>(), r, ri);
        }

        if (p.Contorno.Length >= 6 && p.Ancho > Minima && p.Peralte > Minima)
        {
            return (p.Contorno, p.Hueco.Length >= 6 ? p.Hueco : Array.Empty<double>(), 0, 0);
        }

        var (mb, mh) = (b / 2, h / 2);
        return (new[] { -mb, -mh, mb, -mh, mb, mh, -mb, mh }, Array.Empty<double>(), 0, 0);
    }

    /// <summary>
    /// El espesor con que se extruye un muro o una losa: el del modelo o el respaldo
    /// (<c>VistaModelo.EspesorDePanel</c>).
    /// </summary>
    public static double EspesorDePanel(Pieza3D p) =>
        p.Ancho > Minima
            ? p.Ancho
            : p.Tipo == TipoPieza3D.Muro ? EspesorMuroPorOmision : EspesorLosaPorOmision;

    /// <summary>La normal unitaria de un polígono por Newell; (0, 0, 0) si es degenerado.</summary>
    public static (double X, double Y, double Z) NormalDe(IReadOnlyList<(double X, double Y, double Z)> v)
    {
        double nx = 0, ny = 0, nz = 0;

        for (var i = 0; i < v.Count; i++)
        {
            var a = v[i];
            var b = v[(i + 1) % v.Count];

            nx += (a.Y - b.Y) * (a.Z + b.Z);
            ny += (a.Z - b.Z) * (a.X + b.X);
            nz += (a.X - b.X) * (a.Y + b.Y);
        }

        var n = Norma((nx, ny, nz));
        return n < 1e-12 ? (0, 0, 0) : (nx / n, ny / n, nz / n);
    }

    /// <summary>El nombre del tipo en la escena (lo que la página usa para el filtro y el color).</summary>
    public static string NombreDelTipo(TipoPieza3D t) => t switch
    {
        TipoPieza3D.Columna => "columna",
        TipoPieza3D.Trabe => "trabe",
        TipoPieza3D.Diagonal => "diagonal",
        TipoPieza3D.Muro => "muro",
        _ => "losa"
    };

    /// <summary>
    /// El JSON de la escena: <c>{"version":1,"secciones":[…],"elementos":[…]}</c>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Cada barra: <c>t</c> (tipo), <c>id</c>, <c>n</c> (nivel), <c>s</c> (sección), <c>d</c> (medidas),
    /// <c>k</c> (su sección en la tabla), <c>p</c> (los dos nudos), <c>u</c> y <c>v</c> (las
    /// direcciones de la X y la Y del contorno). Cada muro o losa: <c>pol</c> (sus vértices), <c>e</c>
    /// (espesor) y <c>nr</c> (normal). Una sección: <c>c</c> (contorno) y <c>h</c> (hueco), o <c>r</c>
    /// y <c>ri</c> (radios) si es redonda.
    /// </para>
    /// <para>
    /// Las coordenadas van a la décima de milímetro y las direcciones a cuatro decimales: es más de lo
    /// que se ve en pantalla y deja el archivo en la mitad. Los textos van con los caracteres de HTML
    /// escapados (<c>&lt;</c> sale como <c>\u003C</c>), así que el JSON se puede meter tal cual en un
    /// <c>&lt;script&gt;</c> de la página.
    /// </para>
    /// <para>
    /// Las piezas que no se pueden dibujar (una barra de largo cero, un área de menos de tres vértices o
    /// sin plano) no se escriben: la página no tiene nada que hacer con ellas.
    /// </para>
    /// </remarks>
    public static string Json(IEnumerable<Pieza3D> piezas)
    {
        var secciones = new List<(double[] C, double[] H, double R, double Ri)>();
        var indice = new Dictionary<string, int>(StringComparer.Ordinal);

        using var ms = new MemoryStream();

        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteNumber("version", 1);
            w.WritePropertyName("elementos");
            w.WriteStartArray();

            foreach (var p in piezas)
            {
                if (p.Tipo is TipoPieza3D.Muro or TipoPieza3D.Losa)
                {
                    EscribirPanel(w, p);
                }
                else
                {
                    EscribirBarra(w, p, secciones, indice);
                }
            }

            w.WriteEndArray();
            w.WritePropertyName("secciones");
            w.WriteStartArray();

            foreach (var (c, h, r, ri) in secciones)
            {
                w.WriteStartObject();

                if (r > 0)
                {
                    Numero(w, "r", r);

                    if (ri > 0)
                    {
                        Numero(w, "ri", ri);
                    }
                }
                else
                {
                    Lista(w, "c", c);

                    if (h.Length > 0)
                    {
                        Lista(w, "h", h);
                    }
                }

                w.WriteEndObject();
            }

            w.WriteEndArray();
            w.WriteEndObject();
        }

        return System.Text.Encoding.UTF8.GetString(ms.ToArray());
    }

    /// <summary>El estado del visor como JSON, para la página y para <c>vista.aplicar(…)</c>.</summary>
    public static string EstadoJson(EstadoVista3D e)
    {
        using var ms = new MemoryStream();

        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("tema", e.Oscuro ? "oscuro" : "claro");
            w.WritePropertyName("filtros");
            w.WriteStartObject();
            w.WriteBoolean("columna", e.VerColumnas);
            w.WriteBoolean("trabe", e.VerTrabes);
            w.WriteBoolean("diagonal", e.VerDiagonales);
            w.WriteBoolean("muro", e.VerMuros);
            w.WriteBoolean("losa", e.VerLosas);
            w.WriteEndObject();

            if (e.CorteEje.Length == 0)
            {
                w.WriteNull("corte");
            }
            else
            {
                w.WritePropertyName("corte");
                w.WriteStartObject();
                w.WriteString("eje", e.CorteEje);
                w.WriteBoolean("enX", e.CorteEnX);
                Numero(w, "o", e.CorteOrdenada);
                Numero(w, "espesor", Math.Max(e.CorteEspesorM, 0.05));
                w.WriteBoolean("haciaMas", e.CorteHaciaMas);
                w.WriteEndObject();
            }

            w.WriteEndObject();
        }

        return System.Text.Encoding.UTF8.GetString(ms.ToArray());
    }

    private static void EscribirBarra(Utf8JsonWriter w, Pieza3D p,
        List<(double[] C, double[] H, double R, double Ri)> secciones, Dictionary<string, int> indice)
    {
        if (TriedroDeBarra(p) is not { } t)
        {
            return;
        }

        var sec = SeccionDeBarra(p);
        var clave = sec.Radio > 0
            ? $"r{Redondo(sec.Radio)}|{Redondo(sec.RadioInterior)}"
            : string.Join(",", sec.Contorno.Select(Redondo)) + "|" + string.Join(",", sec.Hueco.Select(Redondo));

        if (!indice.TryGetValue(clave, out var k))
        {
            k = secciones.Count;
            indice[clave] = k;
            secciones.Add((sec.Contorno, sec.Hueco, sec.Radio, sec.RadioInterior));
        }

        w.WriteStartObject();
        Textos(w, p);
        w.WriteNumber("k", k);
        Lista(w, "p", new[] { t.P1.X, t.P1.Y, t.P1.Z, t.P2.X, t.P2.Y, t.P2.Z });
        Lista(w, "u", new[] { t.U.X, t.U.Y, t.U.Z }, 4);
        Lista(w, "v", new[] { t.V.X, t.V.Y, t.V.Z }, 4);
        w.WriteEndObject();
    }

    private static void EscribirPanel(Utf8JsonWriter w, Pieza3D p)
    {
        if (p.Vertices3D.Count < 3)
        {
            return;
        }

        var n = NormalDe(p.Vertices3D);

        if (n == (0, 0, 0))
        {
            return;
        }

        w.WriteStartObject();
        Textos(w, p);
        Lista(w, "pol", p.Vertices3D.SelectMany(v => new[] { v.X, v.Y, v.Z }).ToArray());
        Numero(w, "e", EspesorDePanel(p));
        Lista(w, "nr", new[] { n.X, n.Y, n.Z }, 4);
        w.WriteEndObject();
    }

    private static void Textos(Utf8JsonWriter w, Pieza3D p)
    {
        w.WriteString("t", NombreDelTipo(p.Tipo));
        w.WriteString("id", p.Id);

        if (p.Nivel.Length > 0)
        {
            w.WriteString("n", p.Nivel);
        }

        if (p.Seccion.Length > 0)
        {
            w.WriteString("s", p.Seccion);
        }

        if (p.Dimensiones.Length > 0 && p.Dimensiones != "—")
        {
            w.WriteString("d", p.Dimensiones);
        }
    }

    private static string Redondo(double v) =>
        Math.Round(v, 4).ToString("R", System.Globalization.CultureInfo.InvariantCulture);

    private static void Numero(Utf8JsonWriter w, string nombre, double v, int decimales = 4)
    {
        var r = Math.Round(v, decimales);
        w.WriteNumber(nombre, r == 0 ? 0 : r);
    }

    private static void Lista(Utf8JsonWriter w, string nombre, double[] valores, int decimales = 4)
    {
        w.WritePropertyName(nombre);
        w.WriteStartArray();

        foreach (var v in valores)
        {
            // El «−0» de un redondeo se escribe 0: en el JSON sobra y en las pruebas estorba.
            var r = Math.Round(v, decimales);
            w.WriteNumberValue(r == 0 ? 0 : r);
        }

        w.WriteEndArray();
    }

    // ---------------------------------------------------------------------- vectores

    private static double Norma((double X, double Y, double Z) v) =>
        Math.Sqrt((v.X * v.X) + (v.Y * v.Y) + (v.Z * v.Z));

    private static (double X, double Y, double Z) Escalar((double X, double Y, double Z) v, double k) =>
        (v.X * k, v.Y * k, v.Z * k);

    private static (double X, double Y, double Z) Sumar((double X, double Y, double Z) a, (double X, double Y, double Z) b) =>
        (a.X + b.X, a.Y + b.Y, a.Z + b.Z);

    private static (double X, double Y, double Z) Restar((double X, double Y, double Z) a, (double X, double Y, double Z) b) =>
        (a.X - b.X, a.Y - b.Y, a.Z - b.Z);

    private static (double X, double Y, double Z) Cruz((double X, double Y, double Z) a, (double X, double Y, double Z) b) =>
        ((a.Y * b.Z) - (a.Z * b.Y),
         (a.Z * b.X) - (a.X * b.Z),
         (a.X * b.Y) - (a.Y * b.X));
}
