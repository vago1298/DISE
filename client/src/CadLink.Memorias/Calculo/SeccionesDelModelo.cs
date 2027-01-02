using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Xml;

namespace CadLink.Memorias.Calculo;

// ============================================================================
//  LAS SECCIONES DE LAS BARRAS Y LOS ESPESORES DE LAS AREAS, PARA LA VISTA «EXTRUIDO» (RONDA 23)
//
//  «me gustaria que pusieras una opcion para que tanto los modos de vibrar como los desplazamientos por sismo se vean extruidos o asi
//  como lo tienes». La vista 3D de los modos (ModosHtml) y la de DESPLAZAMIENTOS HORIZONTALES (DesplazamientosHtml) dibujan cada barra
//  como un prisma con su seccion y cada muro y losa como una placa con su espesor (Salida/SolidosDelModelo y SolidosHtml). El modelo que
//  guardan los modos (_DATOS, lo escribe la macro del libro) y lo leido de los desplazamientos (DesplazamientosDeEtabs) no traen
//  secciones: aqui se guardan, leidas de ETABS o de SAP2000 por los modulos de CadLink (CadLinkDesplazamientos.bas al leer los
//  desplazamientos; CadLinkModos.bas con «Leer secciones de ETABS / SAP2000» y al extraer los modos de SAP2000), por medio de
//  CreateObject("CadLink.Secciones") (Macros/SeccionesVba.cs).
//
//  QUE SE GUARDA: de cada barra, las coordenadas de sus dos extremos (m), el peralte y el ancho de su seccion (m, los de la API: T3 y
//  T2), el angulo de sus ejes locales (°) y la forma (1 rectangular, 2 circular, 3 I, 4 la de sus propiedades: un rectangulo con su area
//  y su inercia); de cada area, su centro (m), cuantos vertices tiene y su espesor (m). Por coordenadas y no por indices: asi sirve
//  para el modelo de _DATOS (otros indices, otro orden) y para el de los desplazamientos, con el mismo archivo de ETABS.
//
//  DONDE: en la copia de trabajo, en una parte propia de CadLink (customXml, urn:cadlink:secciones-modelo:1), como los desplazamientos
//  leidos (LibroCalculo.Desplazamientos.cs); Excel la conserva y no la muestra; nunca en una hoja ni en la plantilla.
//
//      <seccionesDeCadLink xmlns="urn:cadlink:secciones-modelo:1" programa="ETABS" version="22.1.0" leido="…" barras="547" areas="148">
//        <barras>base64 float32: x1, y1, z1, x2, y2, z2, peralte, ancho, angulo, forma (10 por barra)</barras>
//        <areas>base64 float32: cx, cy, cz, vertices, espesor (5 por area)</areas>
//      </seccionesDeCadLink>
//
//  SIN SECCION (no se leyo, o esa barra no se encontro): por el tipo de elemento, columnas (verticales) de 40 × 40 cm, trabes
//  (horizontales) de 25 × 50, diagonales de 15 × 15, losas de 12 cm y muros de 20 (Alinear).
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>Las secciones leidas de ETABS o de SAP2000, por la posicion de cada barra y de cada area (ver el encabezado del archivo).</summary>
public sealed class SeccionesDelModelo
{
    /// <summary>El espacio de nombres de su parte.</summary>
    public const string Urn = "urn:cadlink:secciones-modelo:1";

    /// <summary>Cuantos numeros por barra y por area.</summary>
    public const int PorBarra = 10;

    public const int PorArea = 5;

    /// <summary>Las formas de la seccion (el cuarto numero de cada barra en Alinear).</summary>
    public const int SinForma = 0;

    public const int Rectangular = 1;

    public const int Circular = 2;

    public const int FormaI = 3;

    public const int Equivalente = 4;

    /// <summary>Las medidas por omision, m: columna, trabe (ancho × peralte), diagonal, losa y muro.</summary>
    public const double ColumnaLado = 0.40;

    public const double TrabeAncho = 0.25;

    public const double TrabePeralte = 0.50;

    public const double DiagonalLado = 0.15;

    public const double LosaEspesor = 0.12;

    public const double MuroEspesor = 0.20;

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public string Programa { get; init; } = "ETABS";

    public string Version { get; init; } = string.Empty;

    public string Leido { get; init; } = string.Empty;

    /// <summary>10 por barra (ver el encabezado).</summary>
    public float[] Barras { get; init; } = Array.Empty<float>();

    /// <summary>5 por area (ver el encabezado).</summary>
    public float[] Areas { get; init; } = Array.Empty<float>();

    public int NumeroDeBarras => Barras.Length / PorBarra;

    public int NumeroDeAreas => Areas.Length / PorArea;

    /// <summary>Cambia si cambia lo leido (para la firma de la vista y las huellas de las figuras).</summary>
    public string Huella => _huella ??= Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Xml()))).Substring(0, 16);

    private string? _huella;

    /// <summary>«ETABS 22.1.0».</summary>
    public string ProgramaYVersion => Version.Length > 0 ? Programa + " " + Version : Programa;

    // ------------------------------------------------------------------ con el modelo de la vista

    /// <summary>
    /// Las medidas de cada barra y de cada area de un modelo (coordenadas en m), en su orden: de la barra en la misma posicion (los dos
    /// extremos a 1 cm, en cualquier orden) y del area con el mismo centro (a 1 cm) y los mismos vertices; las que no se encuentran, por
    /// su tipo. «secciones» puede ser null (todas por su tipo).
    /// </summary>
    public static SeccionesAlineadas Alinear(SeccionesDelModelo? secciones, IReadOnlyList<double> xyz, IReadOnlyList<int> barras, IReadOnlyList<(bool Muro, int[] V)> areas)
    {
        var nb = barras.Count / 2;
        var porBarra = new float[nb * 4];
        var porArea = new float[areas.Count];
        var reales = 0;
        var deBarras = new Dictionary<string, int>(StringComparer.Ordinal);
        var deAreas = new Dictionary<string, int>(StringComparer.Ordinal);

        if (secciones is not null)
        {
            var s = secciones.Barras;

            for (var k = 0; k + PorBarra <= s.Length; k += PorBarra)
            {
                deBarras.TryAdd(LlaveDeBarra(s[k], s[k + 1], s[k + 2], s[k + 3], s[k + 4], s[k + 5]), k);
            }

            var a = secciones.Areas;

            for (var k = 0; k + PorArea <= a.Length; k += PorArea)
            {
                deAreas.TryAdd(LlaveDeArea(a[k], a[k + 1], a[k + 2], (int)Math.Round(a[k + 3])), k);
            }
        }

        for (var b = 0; b < nb; b++)
        {
            var (i, j) = (barras[2 * b], barras[(2 * b) + 1]);
            var (x1, y1, z1, x2, y2, z2) = (xyz[3 * i], xyz[(3 * i) + 1], xyz[(3 * i) + 2], xyz[3 * j], xyz[(3 * j) + 1], xyz[(3 * j) + 2]);

            if (deBarras.TryGetValue(LlaveDeBarra(x1, y1, z1, x2, y2, z2), out var k) && secciones!.Barras[k + 6] > 0 && secciones.Barras[k + 9] > SinForma)
            {
                var s = secciones.Barras;
                (porBarra[4 * b], porBarra[(4 * b) + 1], porBarra[(4 * b) + 2], porBarra[(4 * b) + 3]) = (s[k + 6], s[k + 7] > 0 ? s[k + 7] : s[k + 6], s[k + 8], s[k + 9]);
                reales++;
                continue;
            }

            var (peralte, ancho) = PorTipo(x2 - x1, y2 - y1, z2 - z1);
            (porBarra[4 * b], porBarra[(4 * b) + 1], porBarra[(4 * b) + 2], porBarra[(4 * b) + 3]) = ((float)peralte, (float)ancho, 0, SinForma);
        }

        var realesAreas = 0;

        for (var a = 0; a < areas.Count; a++)
        {
            var vs = areas[a].V;
            var (cx, cy, cz) = (0.0, 0.0, 0.0);

            foreach (var v in vs)
            {
                (cx, cy, cz) = (cx + (xyz[3 * v] / vs.Length), cy + (xyz[(3 * v) + 1] / vs.Length), cz + (xyz[(3 * v) + 2] / vs.Length));
            }

            if (vs.Length > 0 && deAreas.TryGetValue(LlaveDeArea(cx, cy, cz, vs.Length), out var k) && secciones!.Areas[k + 4] > 0)
            {
                porArea[a] = secciones.Areas[k + 4];
                realesAreas++;
                continue;
            }

            porArea[a] = (float)(areas[a].Muro ? MuroEspesor : LosaEspesor);
        }

        return new SeccionesAlineadas(porBarra, porArea, reales, realesAreas);
    }

    /// <summary>Peralte y ancho por el tipo de barra: vertical (columna), horizontal (trabe) o inclinada (diagonal).</summary>
    public static (double Peralte, double Ancho) PorTipo(double dx, double dy, double dz)
    {
        var l = Math.Sqrt((dx * dx) + (dy * dy) + (dz * dz));

        if (l <= 1e-9)
        {
            return (ColumnaLado, ColumnaLado);
        }

        var vertical = Math.Abs(dz) / l;
        return vertical >= 0.985 ? (ColumnaLado, ColumnaLado) : vertical <= 0.05 ? (TrabePeralte, TrabeAncho) : (DiagonalLado, DiagonalLado);
    }

    private static string Cm(double v) => Math.Round(v * 100).ToString("0", Inv);

    private static string LlaveDeBarra(double x1, double y1, double z1, double x2, double y2, double z2)
    {
        var a = Cm(x1) + "," + Cm(y1) + "," + Cm(z1);
        var b = Cm(x2) + "," + Cm(y2) + "," + Cm(z2);
        return string.CompareOrdinal(a, b) <= 0 ? a + "|" + b : b + "|" + a;
    }

    private static string LlaveDeArea(double cx, double cy, double cz, int n) => Cm(cx) + "," + Cm(cy) + "," + Cm(cz) + "#" + n.ToString(Inv);

    // ------------------------------------------------------------------ la parte en el archivo

    public string Xml()
    {
        var sb = new StringBuilder(128 + ((Barras.Length + Areas.Length) * 6));
        sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\r\n<seccionesDeCadLink xmlns=\"").Append(Urn).Append('"');
        Atributo(sb, "programa", Programa);
        Atributo(sb, "version", Version);
        Atributo(sb, "leido", Leido);
        Atributo(sb, "barras", NumeroDeBarras.ToString(Inv));
        Atributo(sb, "areas", NumeroDeAreas.ToString(Inv));
        sb.Append("><barras>").Append(DesplazamientosDeEtabs.Base64(Barras)).Append("</barras><areas>").Append(DesplazamientosDeEtabs.Base64(Areas))
          .Append("</areas></seccionesDeCadLink>");
        return sb.ToString();
    }

    /// <summary>Lo guardado, o null si la parte no es la de CadLink o esta dañada (entonces no cuenta).</summary>
    public static SeccionesDelModelo? DeXml(XmlDocument doc)
    {
        if (doc.DocumentElement is not { NamespaceURI: Urn } r)
        {
            return null;
        }

        try
        {
            string Hijo(string n) => r.GetElementsByTagName(n, Urn).Cast<XmlElement>().FirstOrDefault()?.InnerText.Trim() ?? string.Empty;
            var barras = DesplazamientosDeEtabs.Flotantes(Hijo("barras"));
            var areas = DesplazamientosDeEtabs.Flotantes(Hijo("areas"));

            if (barras.Length % PorBarra != 0 || areas.Length % PorArea != 0 || barras.Length + areas.Length == 0)
            {
                return null;
            }

            return new SeccionesDelModelo
            {
                Programa = r.GetAttribute("programa") is { Length: > 0 } p ? p : "ETABS",
                Version = r.GetAttribute("version"),
                Leido = r.GetAttribute("leido"),
                Barras = barras,
                Areas = areas,
            };
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private static void Atributo(StringBuilder sb, string nombre, string valor) =>
        sb.Append(' ').Append(nombre).Append("=\"").Append(System.Security.SecurityElement.Escape(new string(valor.Where(ch => ch >= 0x20).ToArray()))).Append('"');
}

/// <summary>
/// Las medidas de cada barra y de cada area de un modelo, en su orden (SeccionesDelModelo.Alinear).
/// </summary>
/// <param name="Barras">Cuatro por barra: peralte (m, a lo largo del eje local 2), ancho (m, eje 3), angulo de los ejes locales (°) y forma
/// (SeccionesDelModelo.SinForma si va por su tipo).</param>
/// <param name="Areas">El espesor de cada area, m.</param>
/// <param name="BarrasLeidas">Cuantas barras tienen su seccion leida.</param>
/// <param name="AreasLeidas">Cuantas areas tienen su espesor leido.</param>
public sealed record SeccionesAlineadas(float[] Barras, float[] Areas, int BarrasLeidas, int AreasLeidas)
{
    public int NumeroDeBarras => Barras.Length / 4;

    /// <summary>Lo que dice la vista de donde salen las medidas.</summary>
    public string Texto(SeccionesDelModelo? leidas)
    {
        var porTipo = "columnas de 40 × 40 cm, trabes de 25 × 50, diagonales de 15 × 15, losas de 12 cm y muros de 20";

        if (leidas is null || (BarrasLeidas == 0 && AreasLeidas == 0))
        {
            return "Secciones por tipo de elemento (" + porTipo + "): para las reales, lee las secciones de ETABS o SAP2000.";
        }

        var total = NumeroDeBarras + Areas.Length;
        var leidos = BarrasLeidas + AreasLeidas;
        return $"Secciones leídas de {leidas.ProgramaYVersion}" + (leidas.Leido.Length >= 10 ? $" el {leidas.Leido[..10]}" : string.Empty)
               + (leidos < total ? $" ({leidos.ToString(CultureInfo.InvariantCulture)} de {total.ToString(CultureInfo.InvariantCulture)} elementos; los demás por tipo: {porTipo})." : ".");
    }
}

public sealed partial class LibroCalculo
{
    // Su itemID: uno fijo, distinto de los de las otras partes de CadLink.
    private const string IdDeLaParteDeSecciones = "{7A4E1C93-2B6D-4F15-8E70-CAD1DE5EC23A}";

    private SeccionesDelModelo? _secciones;

    /// <summary>Las secciones leidas de ETABS o de SAP2000 para la vista «Extruido», o null si no se han leido.</summary>
    public SeccionesDelModelo? SeccionesLeidas() => _secciones;

    /// <summary>Pone (o con null, quita) las secciones leidas. Cambia la version del calculo y queda por guardar.</summary>
    public void PonerSecciones(SeccionesDelModelo? s)
    {
        _secciones = s;
        _version++;
        _cambiosSinGuardar = true;
    }

    private void LeerSecciones(ZipArchive zip)
    {
        foreach (var e in zip.Entries)
        {
            if (EsParteDeDatos(e.FullName) && LeerParte(e) is { DocumentElement.NamespaceURI: SeccionesDelModelo.Urn } doc
                && SeccionesDelModelo.DeXml(doc) is { } s)
            {
                _secciones = s;
                return;
            }
        }
    }

    /// <summary>Al guardar: la parte con las secciones (se agrega, se cambia si cambio, o sin nada leido se quita con todo lo suyo).</summary>
    internal static void PonerSecciones(EscritorLibro.PartesNuevas partes, LibroCalculo libro) =>
        PonerParte(partes, SeccionesDelModelo.Urn, IdDeLaParteDeSecciones, libro._secciones?.Xml());
}

/// <summary>Como se ve la vista 3D de los modos y de los desplazamientos: «Líneas» (como siempre) o «Extruido» (ronda 23).</summary>
public static class EstiloDeVista3D
{
    /// <summary>El dato de CadLink de la hoja (renglon 0, columna 15) con lo que se escogio en la vista.</summary>
    public const string Dato = "vista3d.estilo";

    public const string Lineas = "lineas";

    public const string Extruido = "extruido";

    public static readonly IReadOnlyList<string> Opciones = new[] { Lineas, Extruido };

    /// <summary>Si en esa hoja se escogio «Extruido» (el dato de la copia); por omision, «Líneas».</summary>
    public static bool EsExtruido(LibroCalculo? calc, string hoja) =>
        calc is not null && string.Equals(calc.Dato(hoja, Dato), Extruido, StringComparison.Ordinal);

    /// <summary>
    /// Ronda 25 («¿y si quiero que en la memoria las capturas del modelo salgan extruidas cómo le hago?»): lo que escogio la memoria
    /// (ProyectoMemoria.Figuras3D) gana; sin escoger, lo de la hoja; sin nada, lineas.
    /// </summary>
    public static bool EsExtruido(LibroCalculo? calc, string hoja, string? deLaMemoria) =>
        Opciones.Contains(deLaMemoria ?? string.Empty) ? deLaMemoria == Extruido : EsExtruido(calc, hoja);

    /// <summary>Lo que va en la memoria con lo escogido en ella («deLaMemoria», o null) y lo de la hoja («deLaHoja», o null).</summary>
    public static bool EnLaMemoria(string? deLaMemoria, string? deLaHoja) =>
        Opciones.Contains(deLaMemoria ?? string.Empty) ? deLaMemoria == Extruido : deLaHoja == Extruido;

    /// <summary>Lo escogido en esa hoja, o null si nunca se escogio (la pagina usa lo ultimo que se escogio en esta computadora).</summary>
    public static string? Escogido(LibroCalculo? calc, string hoja) => calc?.Dato(hoja, Dato) is { } v && Opciones.Contains(v) ? v : null;
}
