using System.Text.Json;
using CadLink.Diseno.Graficos;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Salida;

// ============================================================================
//  EL MAPA DE LAS ZONAS SISMICAS EN LA MEMORIA (2.3.2), COMO CROQUIS
//
//  «Si pon el mapa sismico para mayor comprension.» El mapa de Mexico con las zonas A, B, C y D de la vista
//  de la hoja de espectro (Salida/SismoHtml.cs y su recurso Sismo/mapa-zonas-sismicas.json: los estados de
//  Natural Earth y las zonas digitalizadas de la figura 1.2 del MDOC CFE 2015) va en la memoria despues de
//  la grafica del espectro, como croquis sin numero: la zona de la hoja con su color y su contorno, las
//  demas tenues (los mismos colores de la vista, tema claro), la leyenda con la tabla 1.3 y la nota «zonas
//  aproximadas, de referencia; la zona que vale es la de la hoja». En la vista previa es SVG y en el Word
//  EMF, como los demas croquis.
//
//  Entra a la memoria como un dibujo de CadLink (IDibujoDeLaMemoria, DibujosDeLaMemoria.Registrados) que se
//  pone como croquis (FiguraDeCadLink.Croquis): la casilla «Con sus dibujos de CadLink» de la seccion lo
//  quita. La zona sale de la hoja (SismoDeHoja.Leer: la de C5 en ER; en EPR, la de ER), con lo que Excel
//  tenga en pantalla si el libro esta abierto.
//
//  EL SITIO (ronda 23: «cuando agregues el mapa de México pon un marcador de dónde queda la ubicación»): si la copia
//  del libro trae el sitio que guardo CadLink (los datos sitio.lon y sitio.lat de la hoja, o los de ER si la hoja es EPR:
//  RespuestaEnRocaDeHoja.SitioDe), el mapa lo marca con un punto negro en un anillo negro sobre un halo blanco (se ve
//  sobre el rojo, el naranja, el amarillo y el verde de las zonas), con su rotulo en un recuadro blanco (el municipio de
//  PRODISIS si son sus coordenadas, «Oaxaca De Juárez, Oaxaca», o «Sitio: lon −96.7242, lat 17.0646») y su renglon en
//  la leyenda («Sitio del proyecto» con sus coordenadas). Sin sitio, o fuera del marco del mapa, sin marcador.
//
//  En la pagina el mapa se recorta al pais con un clipPath; el EMF no tiene recortes, asi que aqui cada
//  region de zona se interseca con cada estado (Greiner–Hormann; las zonas no tienen huecos ni los
//  estados tampoco) y los contornos de la zona se cortan donde salen del pais. Se hace una vez.
// ============================================================================

/// <summary>El mapa de las zonas sismicas de la hoja de espectro, como croquis de la memoria (ver el encabezado del archivo).</summary>
internal sealed class MapaSismicoEnLaMemoria : IDibujoDeLaMemoria
{
    public string Nombre => "el mapa de las zonas sísmicas";

    // Sin leer la hoja: una «ESPECTRO (ER) …» o «ESPECTRO (EPR) …» de un libro con CORTANTE BASAL (el de sismo). Si no es una
    // hoja de espectro del MDOC, SismoDeHoja.Leer no la reconoce y no sale nada.
    public bool PuedeLlevar(LibroConFormato libro, string hoja) =>
        hoja.Trim().StartsWith("ESPECTRO (", StringComparison.OrdinalIgnoreCase)
        && libro.Hojas.Any(h => h.Nombre.Trim().StartsWith("CORTANTE BASAL", StringComparison.OrdinalIgnoreCase));

    public IReadOnlyList<FiguraDeCadLink> Figuras(HojaParaDibujar hoja, List<string> avisos)
    {
        if (SismoDeHoja.Leer(hoja.Calculo, hoja.Libro, hoja.Hoja, vivos: null) is not { } s)
        {
            return Array.Empty<FiguraDeCadLink>();
        }

        var zona = s.Zona.Trim().ToUpperInvariant();

        if (zona is not ("A" or "B" or "C" or "D"))
        {
            avisos.Add($"el mapa de las zonas sísmicas sale sin zona resaltada: la hoja dice «{s.Zona}».");
            zona = string.Empty;
        }

        var celda = s.HojaDeLaZona is { Length: > 0 } otra && !string.Equals(otra, hoja.Hoja.Nombre, StringComparison.Ordinal)
            ? $"se escoge en «{otra.Trim()}»"
            : s.Fila > 0 && s.Columna > 0 ? $"celda {LibroConFormato.NombreColumna(s.Columna)}{s.Fila}" : null;
        // Ronda 23: «cuando agregues el mapa de México pon un marcador de dónde queda la ubicación». El sitio que CadLink guardo en la
        // copia (datos sitio.lon y sitio.lat de la hoja, o los de ER si es EPR); sin sitio, sin marcador.
        var (lon, lat) = RespuestaEnRocaDeHoja.SitioDe(hoja.Calculo, hoja.Hoja.Nombre);
        var sitio = lon is { } x && lat is { } y && double.IsFinite(x) && double.IsFinite(y) ? (x, y) : ((double Lon, double Lat)?)null;

        if (sitio is { } fuera && !MapaSismico.DentroDelMarco(fuera.Lon, fuera.Lat))
        {
            avisos.Add($"el sitio (lon {MapaSismico.Grados(fuera.Lon)}, lat {MapaSismico.Grados(fuera.Lat)}) queda fuera del mapa de la República Mexicana: el mapa sale sin su marcador.");
            sitio = null;
        }

        var escena = MapaSismico.Escena(zona, celda, sitio);
        var huella = "mapa-sismico|" + zona + "|" + celda + (sitio is { } h ? "|" + h.Lon.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + ","
                                                                              + h.Lat.ToString("R", System.Globalization.CultureInfo.InvariantCulture) : string.Empty);
        return new[]
        {
            new FiguraDeCadLink(MapaSismico.Titulo, new[] { escena }, huella) { Croquis = true },
        };
    }
}

/// <summary>El mapa de Mexico con las zonas sismicas, como escena 2D (para la memoria).</summary>
public static class MapaSismico
{
    public const string Titulo = "Regionalización sísmica de la República Mexicana (MDOC CFE 2015, figura 1.2)";

    /// <summary>La nota que va debajo, despues de la zona.</summary>
    public const string Nota = "Zonas aproximadas, de referencia; la zona que vale es la de la hoja";

    public const string Fuente = "Estados: Natural Earth (dominio público). Zonas: digitalizadas de la figura 1.2 del MDOC CFE 2015.";

    /// <summary>El lienzo, px: al ancho util de la hoja carta a 0.75 pt por px.</summary>
    public const double AnchoPx = 672;

    // El mapa y la leyenda, px.
    private const double Margen = 8;

    private const double AnchoMapa = 452;

    private const double ArribaMapa = 30;

    private const double XLeyenda = 478;

    private static readonly string[] Zonas = { "A", "B", "C", "D" };

    private static readonly IReadOnlyDictionary<string, string> NombresDeZona = new Dictionary<string, string>
    {
        ["A"] = "Baja", ["B"] = "Moderada", ["C"] = "Alta", ["D"] = "Muy alta",
    };

    // La tabla 1.3 del MDOC CFE 2015 (la misma de SismoDeHoja.ZonaPorA0r).
    private static readonly IReadOnlyDictionary<string, string> RangosDeZona = new Dictionary<string, string>
    {
        ["A"] = "a0r < 50 cm/s²", ["B"] = "50 ≤ a0r < 100 cm/s²", ["C"] = "100 ≤ a0r < 200 cm/s²", ["D"] = "a0r ≥ 200 cm/s²",
    };

    private static readonly Color32 Negro = Color32.Rgb(31, 35, 40);

    private static readonly Color32 Tenue = Color32.Rgb(107, 114, 128);

    /// <summary>El texto de la leyenda del marcador del sitio.</summary>
    public const string LeyendaSitio = "Sitio del proyecto";

    /// <summary>
    /// El mapa con la zona de la hoja resaltada («»: ninguna, todas con su color), su leyenda y la nota. «deDonde»: de que
    /// celda sale la zona («celda C5»), o null. «sitio»: la longitud y la latitud del sitio (con su signo), marcado con un punto y su
    /// anillo, su rotulo (el municipio de PRODISIS si es el suyo, o sus coordenadas) y su renglon en la leyenda; null, sin marcador.
    /// </summary>
    public static Escena2D Escena(string zona, string? deDonde, (double Lon, double Lat)? sitio = null)
    {
        var g = GeometriaLeida.Value;
        var col = SismoHtml.Colores(oscuro: false);
        Color32 C(string k) => Color32.DeHex(col[k].TrimStart('#'));
        var hay = Zonas.Contains(zona);
        var k = AnchoMapa / g.Ancho;
        var altoMapa = g.Alto * k;
        Punto2D P((double X, double Y) p) => new(Margen + (p.X * k), ArribaMapa + (p.Y * k));
        List<Punto2D> Ps(IReadOnlyList<(double X, double Y)> r) => r.Select(P).ToList();

        // Las notas de abajo, partidas al ancho.
        var nota = Nota + (hay ? $": zona {zona}" + (deDonde is null ? "." : $" ({deDonde}).") : ".")
                   + " La tabla 1.3 da la zona con la a0r de PRODISIS del sitio.";
        var renglonesNota = Partir(nota, (AnchoPx - (2 * Margen)) * 0.94, 12, false);
        var renglonesFuente = Partir(Fuente, (AnchoPx - (2 * Margen)) * 0.94, 10.7, false);
        var alto = ArribaMapa + altoMapa + 8 + (renglonesNota.Count * 16) + (renglonesFuente.Count * 14.5) + 6;
        var e = new Escena2D(AnchoPx, Math.Ceiling(alto));

        e.Primitivas.Add(new Texto(new Punto2D(AnchoPx / 2, 6), Titulo, Negro, 13.3, AlineacionHorizontal.Centro, AlineacionVertical.Arriba, true)
        {
            Capa = "titulo",
        });

        // El pais sin zona (islas que la figura no pinta), y encima cada zona recortada a cada estado.
        foreach (var est in g.Estados)
        {
            foreach (var r in est)
            {
                e.Primitivas.Add(new Diseno.Graficos.Poligono(Ps(r), C("sin"), Color32.Transparente, 0) { Capa = "pais" });
            }
        }

        foreach (var z in Zonas)
        {
            var color = !hay || z == zona ? C(z) : C(z + "t");

            foreach (var r in g.Regiones[z])
            {
                e.Primitivas.Add(new Diseno.Graficos.Poligono(Ps(r), color, Color32.Transparente, 0) { Capa = "zona-" + z });
            }
        }

        // Los estados, con su borde.
        foreach (var est in g.Estados)
        {
            foreach (var r in est)
            {
                e.Primitivas.Add(new Polilinea(Ps(r), C("borde"), 0.75, true) { Capa = "estados" });
            }
        }

        // El contorno de la zona de la hoja: la orilla de su region y la de la siguiente, dentro del pais.
        if (hay)
        {
            var siguiente = zona switch { "A" => "B", "B" => "C", "C" => "D", _ => null };

            foreach (var z in new[] { zona, siguiente }.OfType<string>())
            {
                foreach (var l in g.Contornos[z])
                {
                    e.Primitivas.Add(new Polilinea(Ps(l), C("sel"), 2, false) { Capa = "contorno" });
                }
            }
        }

        // La leyenda: la tabla 1.3, con la zona de la hoja marcada.
        var y = ArribaMapa + 2;
        e.Primitivas.Add(new Texto(new Punto2D(XLeyenda, y), "Zona sísmica (tabla 1.3)", Negro, 12, AlineacionHorizontal.Izquierda, AlineacionVertical.Arriba, true)
        {
            Capa = "leyenda",
        });
        y += 24;

        foreach (var z in Enumerable.Reverse(Zonas))
        {
            var esta = hay && z == zona;
            var cuadro = new[] { new Punto2D(XLeyenda, y), new Punto2D(XLeyenda + 22, y), new Punto2D(XLeyenda + 22, y + 16), new Punto2D(XLeyenda, y + 16) };
            e.Primitivas.Add(new Diseno.Graficos.Poligono(cuadro, !hay || esta ? C(z) : C(z + "t"), esta ? C("sel") : C("borde"), esta ? 2 : 0.75) { Capa = "leyenda" });
            e.Primitivas.Add(new Texto(new Punto2D(XLeyenda + 30, y - 1), $"{z} · {NombresDeZona[z]}" + (esta ? " (la de la hoja)" : string.Empty),
                esta ? C("sel") : Negro, 12, AlineacionHorizontal.Izquierda, AlineacionVertical.Arriba, esta) { Capa = "leyenda" });
            e.Primitivas.Add(new Texto(new Punto2D(XLeyenda + 30, y + 15), RangosDeZona[z], Tenue, 10.7, AlineacionHorizontal.Izquierda, AlineacionVertical.Arriba)
            {
                Capa = "leyenda",
            });
            y += 40;
        }

        if (sitio is { } st)
        {
            Sitio(e, g, k, st.Lon, st.Lat, y + 4);
        }

        y = ArribaMapa + altoMapa + 8;

        foreach (var r in renglonesNota)
        {
            e.Primitivas.Add(new Texto(new Punto2D(Margen, y), r, Negro, 12, AlineacionHorizontal.Izquierda, AlineacionVertical.Arriba) { Capa = "nota" });
            y += 16;
        }

        foreach (var r in renglonesFuente)
        {
            e.Primitivas.Add(new Texto(new Punto2D(Margen, y), r, Tenue, 10.7, AlineacionHorizontal.Izquierda, AlineacionVertical.Arriba) { Capa = "fuente" });
            y += 14.5;
        }

        return e;
    }

    // ---------------------------------------------------------------- el sitio (ronda 23)

    private static readonly Color32 Blanco = Color32.Rgb(255, 255, 255);

    // El marcador: negro con un halo blanco, para que se vea sobre el rojo, el naranja, el amarillo y el verde de las zonas.
    private static readonly Color32 ColorMarcador = Color32.Rgb(17, 24, 39);

    /// <summary>¿El punto cae en el marco del mapa (el de la figura 1.2)?</summary>
    public static bool DentroDelMarco(double lon, double lat)
    {
        var g = GeometriaLeida.Value;
        return lon >= g.Marco[0] && lon <= g.Marco[2] && lat >= g.Marco[1] && lat <= g.Marco[3];
    }

    /// <summary>Unos grados con cuatro decimales y el signo menos tipografico: «−96.7242».</summary>
    public static string Grados(double v) => v.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture).Replace("-", "\u2212", StringComparison.Ordinal);

    /// <summary>
    /// El rotulo del sitio: «Oaxaca De Juárez, Oaxaca» si son las coordenadas de un municipio de PRODISIS (a 0.0001° o menos),
    /// o «Sitio: lon −96.7242, lat 17.0646».
    /// </summary>
    public static string RotuloDelSitio(double lon, double lat)
    {
        foreach (var (estado, municipios) in Sismo.Municipios.Estados)
        {
            foreach (var (municipio, mlon, mlat) in municipios)
            {
                if (Math.Abs(mlon - lon) <= 1.0001e-4 && Math.Abs(mlat - lat) <= 1.0001e-4)
                {
                    return municipio + ", " + estado;
                }
            }
        }

        return $"Sitio: lon {Grados(lon)}, lat {Grados(lat)}";
    }

    /// <summary>El punto del sitio en el lienzo, px.</summary>
    public static Punto2D EnElLienzo(double lon, double lat)
    {
        var g = GeometriaLeida.Value;
        var k = AnchoMapa / g.Ancho;
        var (x, y) = g.Proyectar(lon, lat);
        return new Punto2D(Margen + (x * k), ArribaMapa + (y * k));
    }

    /// <summary>El marcador (halo blanco, anillo y punto negros), un rotulo con fondo blanco y su renglon en la leyenda (desde «yLeyenda»).</summary>
    private static void Sitio(Escena2D e, GeometriaDelMapa g, double k, double lon, double lat, double yLeyenda)
    {
        var (mx, my) = g.Proyectar(lon, lat);
        var p = new Punto2D(Margen + (mx * k), ArribaMapa + (my * k));
        Marcador(e, p);

        // El rotulo, a la derecha del marcador (o a la izquierda si no cabe en el mapa), con un fondo blanco que no tape el punto.
        var rotulo = RotuloDelSitio(lon, lat);
        const double Letra = 11.3;
        var ancho = EmfDeEscena.AnchoEnArial(rotulo, Letra, true);
        var derecha = p.X + 13 + ancho + 4 <= Margen + AnchoMapa;
        var x0 = derecha ? p.X + 13 : p.X - 13 - ancho;
        var caja = new[]
        {
            new Punto2D(x0 - 3, p.Y - 9), new Punto2D(x0 + ancho + 3, p.Y - 9), new Punto2D(x0 + ancho + 3, p.Y + 9), new Punto2D(x0 - 3, p.Y + 9),
        };
        e.Primitivas.Add(new Diseno.Graficos.Poligono(caja, Blanco.ConOpacidad(0.88), ColorMarcador, 0.75) { Capa = "sitio" });
        e.Primitivas.Add(new Texto(new Punto2D(x0, p.Y), rotulo, ColorMarcador, Letra, AlineacionHorizontal.Izquierda, AlineacionVertical.Centro, true)
        {
            Capa = "sitio",
        });

        // En la leyenda: el mismo marcador, «Sitio del proyecto» y sus coordenadas.
        Marcador(e, new Punto2D(XLeyenda + 11, yLeyenda + 8));
        e.Primitivas.Add(new Texto(new Punto2D(XLeyenda + 30, yLeyenda - 1), LeyendaSitio, Negro, 12, AlineacionHorizontal.Izquierda, AlineacionVertical.Arriba, true)
        {
            Capa = "leyenda",
        });
        e.Primitivas.Add(new Texto(new Punto2D(XLeyenda + 30, yLeyenda + 15), $"lon {Grados(lon)}, lat {Grados(lat)}", Tenue, 10.7, AlineacionHorizontal.Izquierda,
            AlineacionVertical.Arriba) { Capa = "leyenda" });
    }

    private static void Marcador(Escena2D e, Punto2D p)
    {
        e.Primitivas.Add(new Circulo(p, 9.5, Blanco.ConOpacidad(0.9), Color32.Transparente, 0) { Capa = "sitio" });
        e.Primitivas.Add(new Circulo(p, 7, Color32.Transparente, ColorMarcador, 2.2) { Capa = "sitio" });
        e.Primitivas.Add(new Circulo(p, 3, ColorMarcador, Color32.Transparente, 0) { Capa = "sitio" });
    }

    /// <summary>Un texto en renglones que caben en «ancho» px con Arial de «em» px.</summary>
    private static List<string> Partir(string texto, double ancho, double em, bool negrita)
    {
        var res = new List<string>();
        var renglon = string.Empty;

        foreach (var p in texto.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var con = renglon.Length == 0 ? p : renglon + " " + p;

            if (renglon.Length > 0 && EmfDeEscena.AnchoEnArial(con, em, negrita) > ancho)
            {
                res.Add(renglon);
                renglon = p;
            }
            else
            {
                renglon = con;
            }
        }

        if (renglon.Length > 0)
        {
            res.Add(renglon);
        }

        return res;
    }

    // ---------------------------------------------------------------- la geometria (una vez)

    /// <summary>
    /// El mapa en unidades del mapa (las de la pagina: centesimas de grado, con x por cos 23.5°): los estados, cada region
    /// «zona ≥ z» recortada al pais (A es lo que cubre la figura) y sus orillas dentro del pais.
    /// </summary>
    public sealed record GeometriaDelMapa(double Ancho, double Alto, IReadOnlyList<IReadOnlyList<IReadOnlyList<(double X, double Y)>>> Estados,
        IReadOnlyDictionary<string, IReadOnlyList<IReadOnlyList<(double X, double Y)>>> Regiones,
        IReadOnlyDictionary<string, IReadOnlyList<IReadOnlyList<(double X, double Y)>>> Contornos,
        IReadOnlyDictionary<string, string> ZonaDeEstado)
    {
        /// <summary>El marco del mapa, grados: longitud y latitud menores, longitud y latitud mayores.</summary>
        public IReadOnlyList<double> Marco { get; init; } = Array.Empty<double>();

        /// <summary>Un punto (longitud y latitud, grados) en unidades del mapa, como la pagina (SismoHtml: px y py).</summary>
        public (double X, double Y) Proyectar(double lon, double lat) =>
            (((lon * 100) - Math.Round(Marco[0] * 100)) * Math.Cos(23.5 * Math.PI / 180), Math.Round(Marco[3] * 100) - (lat * 100));
    }

    private static readonly Lazy<GeometriaDelMapa> GeometriaLeida = new(Armar);

    /// <summary>La geometria del mapa, armada la primera vez que se pide.</summary>
    public static GeometriaDelMapa LeerGeometria() => GeometriaLeida.Value;

    private static GeometriaDelMapa Armar()
    {
        using var d = JsonDocument.Parse(SismoHtml.Mapa);
        var raiz = d.RootElement;
        var marco = raiz.GetProperty("marco").EnumerateArray().Select(x => x.GetDouble()).ToArray();
        var kx = Math.Cos(23.5 * Math.PI / 180);
        var x0 = Math.Round(marco[0] * 100);
        var y1 = Math.Round(marco[3] * 100);
        var ancho = (marco[2] - marco[0]) * 100 * kx;
        var alto = (marco[3] - marco[1]) * 100;

        List<(double X, double Y)> Anillo(JsonElement a)
        {
            var v = a.EnumerateArray().Select(x => x.GetDouble()).ToArray();
            var r = new List<(double, double)>(v.Length / 2);

            for (var i = 0; i + 1 < v.Length; i += 2)
            {
                r.Add(((v[i] - x0) * kx, y1 - v[i + 1]));
            }

            // Sin el ultimo si repite el primero.
            if (r.Count > 1 && r[0] == r[^1])
            {
                r.RemoveAt(r.Count - 1);
            }

            return r;
        }

        var estados = new List<IReadOnlyList<IReadOnlyList<(double X, double Y)>>>();
        var zonaDeEstado = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var est in raiz.GetProperty("estados").EnumerateArray())
        {
            // Cada poligono del estado: su anillo de afuera (no tienen huecos).
            estados.Add(est.GetProperty("p").EnumerateArray().Select(p => (IReadOnlyList<(double, double)>)Anillo(p.EnumerateArray().First())).ToList());

            if (est.TryGetProperty("z", out var z) && z.ValueKind == JsonValueKind.Object)
            {
                var mayor = z.EnumerateObject().OrderByDescending(x => x.Value.GetDouble()).FirstOrDefault();
                zonaDeEstado[est.GetProperty("n").GetString() ?? string.Empty] = mayor.Name ?? string.Empty;
            }
        }

        var capas = new Dictionary<string, List<List<(double X, double Y)>>>
        {
            ["A"] = raiz.GetProperty("cubre").EnumerateArray().Select(Anillo).ToList(),
        };
        var zonas = raiz.GetProperty("zonas");

        foreach (var z in new[] { "B", "C", "D" })
        {
            capas[z] = zonas.TryGetProperty(z, out var rs) ? rs.EnumerateArray().Select(Anillo).ToList() : new List<List<(double, double)>>();
        }

        var poligonos = estados.SelectMany(x => x).ToList();
        var cajas = poligonos.Select(Caja).ToList();
        var regiones = new Dictionary<string, IReadOnlyList<IReadOnlyList<(double X, double Y)>>>();
        var contornos = new Dictionary<string, IReadOnlyList<IReadOnlyList<(double X, double Y)>>>();

        foreach (var (z, anillos) in capas)
        {
            var res = new List<IReadOnlyList<(double, double)>>();

            foreach (var a in anillos.Where(a => a.Count >= 3))
            {
                var ca = Caja(a);

                for (var i = 0; i < poligonos.Count; i++)
                {
                    if (Tocan(ca, cajas[i]))
                    {
                        res.AddRange(Recorte.Interseccion(a, poligonos[i]).Where(p => p.Count >= 3));
                    }
                }
            }

            regiones[z] = res;
            contornos[z] = anillos.SelectMany(a => Recorte.DentroDe(a, poligonos, cajas)).ToList();
        }

        return new GeometriaDelMapa(ancho, alto, estados, regiones, contornos, zonaDeEstado) { Marco = marco };
    }

    private static (double X0, double Y0, double X1, double Y1) Caja(IReadOnlyList<(double X, double Y)> r) =>
        (r.Min(p => p.X), r.Min(p => p.Y), r.Max(p => p.X), r.Max(p => p.Y));

    private static bool Tocan((double X0, double Y0, double X1, double Y1) a, (double X0, double Y0, double X1, double Y1) b) =>
        a.X0 <= b.X1 && b.X0 <= a.X1 && a.Y0 <= b.Y1 && b.Y0 <= a.Y1;
}

/// <summary>El recorte de poligonos sin huecos: la interseccion de dos (Greiner–Hormann) y una orilla dentro de otros.</summary>
public static class Recorte
{
    private sealed class Nodo
    {
        public double X;
        public double Y;
        public Nodo Siguiente = null!;
        public Nodo Anterior = null!;
        public bool Cruce;
        public bool Entra;
        public bool Visto;
        public Nodo? Vecino;
        public double Alfa;
    }

    /// <summary>¿El punto esta dentro del anillo? (par-impar)</summary>
    public static bool Dentro(IReadOnlyList<(double X, double Y)> r, double x, double y)
    {
        var d = false;

        for (int i = 0, j = r.Count - 1; i < r.Count; j = i++)
        {
            var (xi, yi) = r[i];
            var (xj, yj) = r[j];

            if ((yi > y) != (yj > y) && x < ((xj - xi) * (y - yi) / (yj - yi)) + xi)
            {
                d = !d;
            }
        }

        return d;
    }

    /// <summary>
    /// La interseccion de dos poligonos simples sin huecos («a» y «b»): cero, uno o varios poligonos. Si un vertice cae justo
    /// sobre una orilla del otro, «a» se mueve una millonesima de su tamaño y se vuelve a intentar.
    /// </summary>
    public static List<List<(double X, double Y)>> Interseccion(IReadOnlyList<(double X, double Y)> a, IReadOnlyList<(double X, double Y)> b)
    {
        var tam = Math.Max(1e-6, Math.Max(a.Max(p => p.X) - a.Min(p => p.X), a.Max(p => p.Y) - a.Min(p => p.Y)));

        for (var intento = 0; intento < 6; intento++)
        {
            var dx = tam * 1e-6 * (0.37 + (0.61 * intento));
            var dy = tam * 1e-6 * (0.19 + (0.43 * intento));
            var movido = intento == 0 ? a : a.Select(p => (p.X + dx, p.Y + dy)).ToList();

            if (Intentar(movido, b) is { } res)
            {
                return res;
            }
        }

        return new List<List<(double, double)>>();
    }

    private static List<List<(double X, double Y)>>? Intentar(IReadOnlyList<(double X, double Y)> a, IReadOnlyList<(double X, double Y)> b)
    {
        var na = Lista(a);
        var nb = Lista(b);
        var cruces = 0;

        // Los cruces de cada orilla de «a» con cada orilla de «b», en su lugar en las dos listas.
        for (var i = 0; i < a.Count; i++)
        {
            var (ax, ay) = a[i];
            var (bx, by) = a[(i + 1) % a.Count];
            var minX = Math.Min(ax, bx);
            var maxX = Math.Max(ax, bx);
            var minY = Math.Min(ay, by);
            var maxY = Math.Max(ay, by);

            for (var j = 0; j < b.Count; j++)
            {
                var (cx, cy) = b[j];
                var (ex, ey) = b[(j + 1) % b.Count];

                if (Math.Max(cx, ex) < minX || Math.Min(cx, ex) > maxX || Math.Max(cy, ey) < minY || Math.Min(cy, ey) > maxY)
                {
                    continue;
                }

                var den = ((bx - ax) * (ey - cy)) - ((by - ay) * (ex - cx));

                if (Math.Abs(den) < 1e-15)
                {
                    continue;
                }

                var ta = (((cx - ax) * (ey - cy)) - ((cy - ay) * (ex - cx))) / den;
                var tb = (((cx - ax) * (by - ay)) - ((cy - ay) * (bx - ax))) / den;
                const double eps = 1e-9;

                if (ta < -eps || ta > 1 + eps || tb < -eps || tb > 1 + eps)
                {
                    continue;
                }

                // Un vertice sobre una orilla: se mueve «a» y se vuelve a empezar.
                if (ta < eps || ta > 1 - eps || tb < eps || tb > 1 - eps)
                {
                    return null;
                }

                var x = ax + (ta * (bx - ax));
                var y = ay + (ta * (by - ay));
                var p = new Nodo { X = x, Y = y, Cruce = true, Alfa = ta };
                var q = new Nodo { X = x, Y = y, Cruce = true, Alfa = tb, Vecino = p };
                p.Vecino = q;
                Insertar(na[i], na[(i + 1) % a.Count], p);
                Insertar(nb[j], nb[(j + 1) % b.Count], q);
                cruces++;
            }
        }

        if (cruces == 0)
        {
            // Uno dentro del otro, o separados.
            if (Dentro(b, a[0].X, a[0].Y))
            {
                return new List<List<(double, double)>> { a.ToList() };
            }

            if (Dentro(a, b[0].X, b[0].Y))
            {
                return new List<List<(double, double)>> { b.ToList() };
            }

            return new List<List<(double, double)>>();
        }

        // Entra o sale en cada cruce, alternando desde el primer vertice.
        void Marcar(Nodo inicio, IReadOnlyList<(double X, double Y)> otro)
        {
            var entra = !Dentro(otro, inicio.X, inicio.Y);
            var n = inicio;

            do
            {
                if (n.Cruce)
                {
                    n.Entra = entra;
                    entra = !entra;
                }

                n = n.Siguiente;
            }
            while (!ReferenceEquals(n, inicio));
        }

        Marcar(na[0], b);
        Marcar(nb[0], a);

        // Las piezas: de un cruce sin ver, hacia adelante si entra y hacia atras si sale, saltando de lista en cada cruce.
        var res = new List<List<(double X, double Y)>>();
        var limite = (a.Count + b.Count + (4 * cruces)) * 2;

        for (var n = na[0]; ; n = n.Siguiente)
        {
            if (n.Cruce && !n.Visto)
            {
                var pieza = new List<(double X, double Y)> { (n.X, n.Y) };
                var actual = n;
                var pasos = 0;

                while (!actual.Visto && pasos++ < limite)
                {
                    actual.Visto = true;
                    actual.Vecino!.Visto = true;
                    var adelante = actual.Entra;

                    do
                    {
                        actual = adelante ? actual.Siguiente : actual.Anterior;
                        pieza.Add((actual.X, actual.Y));
                    }
                    while (!actual.Cruce && pasos++ < limite);

                    actual = actual.Vecino!;
                }

                if (pieza.Count > 1 && pieza[0] == pieza[^1])
                {
                    pieza.RemoveAt(pieza.Count - 1);
                }

                res.Add(pieza);
            }

            if (ReferenceEquals(n.Siguiente, na[0]))
            {
                break;
            }
        }

        return res;
    }

    /// <summary>Los vertices del anillo como lista circular; devuelve los nodos de los vertices, en orden.</summary>
    private static Nodo[] Lista(IReadOnlyList<(double X, double Y)> r)
    {
        var n = r.Select(p => new Nodo { X = p.X, Y = p.Y }).ToArray();

        for (var i = 0; i < n.Length; i++)
        {
            n[i].Siguiente = n[(i + 1) % n.Length];
            n[i].Anterior = n[(i + n.Length - 1) % n.Length];
        }

        return n;
    }

    /// <summary>Pone un cruce entre dos vertices seguidos, en el orden de su Alfa.</summary>
    private static void Insertar(Nodo desde, Nodo hasta, Nodo nuevo)
    {
        var antes = desde;

        while (!ReferenceEquals(antes.Siguiente, hasta) && antes.Siguiente.Alfa < nuevo.Alfa)
        {
            antes = antes.Siguiente;
        }

        nuevo.Siguiente = antes.Siguiente;
        nuevo.Anterior = antes;
        antes.Siguiente.Anterior = nuevo;
        antes.Siguiente = nuevo;
    }

    /// <summary>La orilla de un anillo (cerrado) en los pedazos que quedan dentro de alguno de los poligonos.</summary>
    public static List<List<(double X, double Y)>> DentroDe(IReadOnlyList<(double X, double Y)> anillo,
        IReadOnlyList<IReadOnlyList<(double X, double Y)>> poligonos, IReadOnlyList<(double X0, double Y0, double X1, double Y1)> cajas)
    {
        var res = new List<List<(double X, double Y)>>();
        List<(double X, double Y)>? actual = null;

        bool EnAlguno(double x, double y)
        {
            for (var i = 0; i < poligonos.Count; i++)
            {
                var c = cajas[i];

                if (x >= c.X0 && x <= c.X1 && y >= c.Y0 && y <= c.Y1 && Dentro(poligonos[i], x, y))
                {
                    return true;
                }
            }

            return false;
        }

        for (var i = 0; i < anillo.Count; i++)
        {
            var (ax, ay) = anillo[i];
            var (bx, by) = anillo[(i + 1) % anillo.Count];

            // Donde la orilla cruza las orillas de los estados.
            var ts = new List<double> { 0, 1 };

            for (var k = 0; k < poligonos.Count; k++)
            {
                var c = cajas[k];

                if (Math.Max(ax, bx) < c.X0 || Math.Min(ax, bx) > c.X1 || Math.Max(ay, by) < c.Y0 || Math.Min(ay, by) > c.Y1)
                {
                    continue;
                }

                var p = poligonos[k];

                for (var j = 0; j < p.Count; j++)
                {
                    var (cx, cy) = p[j];
                    var (ex, ey) = p[(j + 1) % p.Count];
                    var den = ((bx - ax) * (ey - cy)) - ((by - ay) * (ex - cx));

                    if (Math.Abs(den) < 1e-15)
                    {
                        continue;
                    }

                    var ta = (((cx - ax) * (ey - cy)) - ((cy - ay) * (ex - cx))) / den;
                    var tb = (((cx - ax) * (by - ay)) - ((cy - ay) * (bx - ax))) / den;

                    if (ta > 0 && ta < 1 && tb >= 0 && tb <= 1)
                    {
                        ts.Add(ta);
                    }
                }
            }

            ts.Sort();

            for (var k = 0; k + 1 < ts.Count; k++)
            {
                var (t0, t1) = (ts[k], ts[k + 1]);

                if (t1 - t0 < 1e-12)
                {
                    continue;
                }

                var tm = (t0 + t1) / 2;
                var p0 = (ax + (t0 * (bx - ax)), ay + (t0 * (by - ay)));
                var p1 = (ax + (t1 * (bx - ax)), ay + (t1 * (by - ay)));

                if (EnAlguno(ax + (tm * (bx - ax)), ay + (tm * (by - ay))))
                {
                    if (actual is null)
                    {
                        actual = new List<(double, double)> { p0 };
                        res.Add(actual);
                    }

                    actual.Add(p1);
                }
                else
                {
                    actual = null;
                }
            }
        }

        // Un anillo que acaba donde empezo: el ultimo pedazo sigue en el primero.
        if (res.Count > 1 && res[^1][^1] == res[0][0])
        {
            res[^1].AddRange(res[0].Skip(1));
            res.RemoveAt(0);
        }

        return res;
    }
}
