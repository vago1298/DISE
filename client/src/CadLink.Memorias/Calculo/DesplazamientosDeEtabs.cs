using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace CadLink.Memorias.Calculo;

// ============================================================================
//  LOS DESPLAZAMIENTOS DE LOS NUDOS LEIDOS DE ETABS O DE SAP2000 (SERVICIO X/Y Y COLAPSO X/Y)
//
//  «quiero que así como genera la animación de los modos de vibrar de la estructura, CadLink lea los casos SX_DIN, SY_DIN para
//  colapso y SERVICIO X y SERVICIO Y para servicio, primero que los lea y los dibuje en CadLink en la pestaña de DESPLAZAMIENTOS
//  HORIZONTALES, que cada tabla tenga a lado su modelo 3D de cómo se mueve y que de ahí tome la foto para la memoria de cálculo»
//
//  Lo que lee el boton de CadLink de la hoja DESPLAZAMIENTOS HORIZONTALES del libro de sismo (Macros/CadLinkDesplazamientos.bas con
//  CreateObject("CadLink.Desplazamientos"), Macros/DesplazamientosVba.cs): la geometria del modelo (nudos, barras y areas, como la
//  extraccion de los modos) y, de cada uno de los cuatro casos o combinaciones, el desplazamiento de cada nudo (Results.JointDispl:
//  U1, U2, U3 y R3). Un espectro de respuesta da envolventes (StepType «Max», o «Max» y «Min» en una combinacion): de cada nudo se
//  guarda, por componente, el valor de mayor magnitud de todos sus renglones (con su signo).
//
//  DONDE SE GUARDA: en la copia de trabajo del usuario, en una parte propia de CadLink (customXml/itemN.xml con su itemProps, como
//  las formulas forzadas y los datos de CadLink: LibroCalculo.Forzar.cs y LibroCalculo.Datos.cs), nunca en la plantilla ni en una
//  hoja. Excel conserva la parte y no la muestra. Compacto: los numeros van como float32 little-endian en base64 (coordenadas en
//  metros; U1, U2 y U3 en mm; R3 en radianes, cuatro por nudo y caso), los nombres de los nudos separados por tabuladores.
//
//      <desplazamientosDeCadLink xmlns="urn:cadlink:desplazamientos-etabs:1" hoja="DESPLAZAMIENTOS HORIZONTALES" programa="ETABS"
//          version="22.1.0" archivo="C:\...\Edificio.EDB" firmaArchivo="638...|123456" leido="2026-01-01T10:00:00" unidades="kgf-cm"
//          nudos="446" barras="547" areas="148">
//        <nombres>1&#9;2&#9;…</nombres><xyz>base64</xyz><barras>base64 (int32, pares de indices)</barras>
//        <areas>base64 (int32: 1 muro o 0 losa, cuantos vertices y sus indices)</areas>
//        <caso rol="servicio-x" buscado="SERVICIO X" nombre="SERVICIO X" combinacion="1" envolvente="1" conResultado="446">base64</caso>
//        …
//      </desplazamientosDeCadLink>
//
//  LOS NOMBRES DE LOS CASOS se configuran en la vista (datos de CadLink de la hoja: casos.servicio-x…, LibroCalculo.Datos.cs); por
//  omision SERVICIO X, SERVICIO Y, SX_DIN y SY_DIN. Se buscan sin distinguir mayusculas, espacios, guiones ni acentos, y con sus
//  variantes («SERVICIO_X», «SERVX», «SERV X»; «SX DIN», «SISMO X DIN»): ver Buscar.
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>Uno de los cuatro casos: su papel (servicio o colapso, X o Y) y el nombre por omision.</summary>
/// <param name="Rol">«servicio-x», «servicio-y», «colapso-x» o «colapso-y».</param>
/// <param name="Estado">«servicio» o «colapso» (el de DesplazamientosDeUnaDireccion).</param>
/// <param name="Direccion">«X» o «Y».</param>
/// <param name="PorOmision">El nombre del caso en el modelo, por omision (el de la macro DERIVAS del libro).</param>
/// <param name="Dato">El nombre del dato de CadLink con el nombre configurado.</param>
public sealed record RolDeDesplazamientos(string Rol, string Estado, string Direccion, string PorOmision, string Dato)
{
    /// <summary>«Servicio en X», «Colapso en Y».</summary>
    public string Texto => (Estado == "colapso" ? "Colapso" : "Servicio") + " en " + Direccion;

    /// <summary>«servicio en X», «colapso en Y» (en medio de una frase).</summary>
    public string EnFrase => (Estado == "colapso" ? "colapso" : "servicio") + " en " + Direccion;
}

/// <summary>Los desplazamientos de un caso (o combinacion) en cada nudo.</summary>
/// <param name="U">Cuatro por nudo: U1, U2 y U3 (mm) y R3 (rad).</param>
/// <param name="ConResultado">Cuantos nudos trajeron resultado.</param>
/// <param name="EsEnvolvente">Sus renglones eran de una envolvente (StepType Max o Min: un espectro de respuesta o una combinacion de envolvente).</param>
public sealed record CasoDeDesplazamientos(string Rol, string Buscado, string Nombre, bool EsCombinacion, bool EsEnvolvente, int ConResultado, float[] U)
{
    /// <summary>El papel de este caso (RolDeDesplazamientos).</summary>
    public RolDeDesplazamientos? DelRol => DesplazamientosDeEtabs.Roles.FirstOrDefault(r => r.Rol == Rol);

    /// <summary>El desplazamiento horizontal mayor, mm (√(U1² + U2²)), y el nudo que lo tiene.</summary>
    public (double Mm, int Nudo) Mayor
    {
        get
        {
            var (m, k) = (0.0, -1);

            for (var i = 0; i + 3 < U.Length; i += 4)
            {
                var h = Math.Sqrt((U[i] * (double)U[i]) + (U[i + 1] * (double)U[i + 1]));

                if (h > m)
                {
                    (m, k) = (h, i / 4);
                }
            }

            return (m, k);
        }
    }

    /// <summary>El mayor |U| en la direccion del caso (U1 en X, U2 en Y), mm.</summary>
    public double MayorEnSuDireccion
    {
        get
        {
            var d = DelRol?.Direccion == "Y" ? 1 : 0;
            var m = 0.0;

            for (var i = d; i < U.Length; i += 4)
            {
                m = Math.Max(m, Math.Abs(U[i]));
            }

            return m;
        }
    }
}

/// <summary>Lo que leyo el boton de CadLink de ETABS o de SAP2000: la geometria del modelo y los cuatro casos.</summary>
public sealed class DesplazamientosDeEtabs
{
    /// <summary>El espacio de nombres de la parte de CadLink (customXml).</summary>
    public const string Urn = "urn:cadlink:desplazamientos-etabs:1";

    /// <summary>Cuantos nudos se guardan como mucho (un modelo mas grande no se guarda: se dice).</summary>
    public const int NudosMaximos = 200_000;

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Los cuatro casos, en el orden de las tablas de la hoja.</summary>
    public static readonly IReadOnlyList<RolDeDesplazamientos> Roles = new[]
    {
        new RolDeDesplazamientos("servicio-x", "servicio", "X", "SERVICIO X", "casos.servicio-x"),
        new RolDeDesplazamientos("servicio-y", "servicio", "Y", "SERVICIO Y", "casos.servicio-y"),
        new RolDeDesplazamientos("colapso-x", "colapso", "X", "SX_DIN", "casos.colapso-x"),
        new RolDeDesplazamientos("colapso-y", "colapso", "Y", "SY_DIN", "casos.colapso-y"),
    };

    public static RolDeDesplazamientos? Rol(string estado, string direccion) =>
        Roles.FirstOrDefault(r => r.Estado == estado && string.Equals(r.Direccion, direccion, StringComparison.OrdinalIgnoreCase));

    public string Hoja { get; init; } = string.Empty;

    /// <summary>«ETABS» o «SAP2000».</summary>
    public string Programa { get; init; } = "ETABS";

    /// <summary>La version que dijo el programa (GetProgramInfo), o vacio.</summary>
    public string Version { get; init; } = string.Empty;

    /// <summary>El archivo del modelo (GetModelFilename), o vacio.</summary>
    public string Archivo { get; init; } = string.Empty;

    /// <summary>La fecha (ticks UTC) y el tamaño del archivo del modelo al leer («ticks|bytes»), o vacio si no se encontro.</summary>
    public string FirmaArchivo { get; init; } = string.Empty;

    /// <summary>Cuando se leyo (hora local, «yyyy-MM-ddTHH:mm:ss»).</summary>
    public string Leido { get; init; } = string.Empty;

    /// <summary>Las unidades que tenia el programa (a las que volvio): «kgf-cm».</summary>
    public string Unidades { get; init; } = string.Empty;

    public IReadOnlyList<string> Nombres { get; init; } = Array.Empty<string>();

    /// <summary>x, y, z de cada nudo, m.</summary>
    public float[] Xyz { get; init; } = Array.Empty<float>();

    /// <summary>Pares de indices de nudo.</summary>
    public int[] Barras { get; init; } = Array.Empty<int>();

    /// <summary>1 muro o 0 losa, cuantos vertices y sus indices, area tras area.</summary>
    public int[] Areas { get; init; } = Array.Empty<int>();

    public IReadOnlyList<CasoDeDesplazamientos> Casos { get; init; } = Array.Empty<CasoDeDesplazamientos>();

    public int Nudos => Xyz.Length / 3;

    public int NumeroDeBarras => Barras.Length / 2;

    public int NumeroDeAreas
    {
        get
        {
            var n = 0;

            for (var i = 0; i + 1 < Areas.Length; i += 2 + Areas[i + 1])
            {
                n++;
            }

            return n;
        }
    }

    public CasoDeDesplazamientos? Caso(string rol) => Casos.FirstOrDefault(c => c.Rol == rol);

    public CasoDeDesplazamientos? Caso(string estado, string direccion) => Rol(estado, direccion) is { } r ? Caso(r.Rol) : null;

    /// <summary>«ETABS 22.1.0».</summary>
    public string ProgramaYVersion => Version.Length > 0 ? Programa + " " + Version : Programa;

    /// <summary>El nombre del archivo del modelo, sin carpeta.</summary>
    public string ArchivoCorto => Archivo.Length == 0 ? string.Empty : Archivo[(Archivo.LastIndexOfAny(new[] { '\\', '/' }) + 1)..];

    /// <summary>Cambia si cambia lo leido (para la firma de la vista y las huellas de las figuras de la memoria).</summary>
    public string Huella => _huella ??= Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Xml()))).Substring(0, 16);

    private string? _huella;

    /// <summary>
    /// Si el archivo del modelo cambio desde que se leyo (otra fecha o tamaño): el texto que lo dice; null si es el mismo, o si no se
    /// puede saber (no hay archivo o no se encuentra aqui).
    /// </summary>
    public string? Viejo()
    {
        if (Archivo.Length == 0 || FirmaArchivo.Length == 0)
        {
            return null;
        }

        try
        {
            if (!File.Exists(Archivo))
            {
                return null;
            }

            var fi = new FileInfo(Archivo);
            var ahora = Firma(fi);

            if (ahora == FirmaArchivo)
            {
                return null;
            }

            return $"El modelo «{ArchivoCorto}» cambió desde que se leyeron los desplazamientos ({Leido.Replace('T', ' ')}; el archivo es del "
                   + $"{fi.LastWriteTime.ToString("yyyy-MM-dd HH:mm", Inv)}): vuelve a leerlos de {Programa} para que la vista y la memoria tengan los de ahora.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>La firma de un archivo: la fecha de modificacion (ticks UTC) y el tamaño.</summary>
    public static string Firma(FileInfo fi) =>
        fi.LastWriteTimeUtc.Ticks.ToString(Inv) + "|" + fi.Length.ToString(Inv);

    // ------------------------------------------------------------------ los nombres de los casos

    /// <summary>Un nombre sin mayusculas, acentos, espacios, guiones ni signos: «Servicio_X» → «SERVICIOX».</summary>
    public static string Normal(string? nombre)
    {
        var t = SismoDeHoja.Normal(nombre ?? string.Empty).ToUpperInvariant();
        var sb = new StringBuilder(t.Length);

        foreach (var ch in t)
        {
            if (char.IsLetterOrDigit(ch))
            {
                sb.Append(ch);
            }
        }

        return sb.ToString();
    }

    /// <summary>
    /// El nombre como esta en el modelo del caso o la combinacion que se busca («buscado», el configurado), y si es combinacion; null si
    /// no esta. Primero el mismo nombre (sin distinguir mayusculas, espacios, guiones ni acentos), en las combinaciones y luego en los
    /// casos; si no, sus variantes: en servicio «SERV…X» («SERVICIO_X», «SERVX», «SERV X»); en colapso «SX DIN», «SISMO X DIN», «DIN SX».
    /// </summary>
    public static (string Nombre, bool EsCombinacion)? Buscar(string buscado, RolDeDesplazamientos rol, IEnumerable<string> casos, IEnumerable<string> combinaciones)
    {
        var b = Normal(buscado);
        var k = combinaciones.Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
        var c = casos.Where(x => !string.IsNullOrWhiteSpace(x)).ToList();

        if (b.Length > 0)
        {
            if (k.FirstOrDefault(x => Normal(x) == b) is { } kk)
            {
                return (kk, true);
            }

            if (c.FirstOrDefault(x => Normal(x) == b) is { } cc)
            {
                return (cc, false);
            }
        }

        var d = rol.Direccion;
        var patron = rol.Estado == "servicio"
            ? new Regex("^SERV(ICIO)?(SISMO)?" + d + "$", RegexOptions.CultureInvariant)
            : new Regex("^((S|SISMO|SIS)" + d + "(DIN|DINAMICO)|(DIN|DINAMICO)(S|SISMO)?" + d + "|ESPECTRO" + d + "|RS" + d + ")$", RegexOptions.CultureInvariant);

        // La variante solo vale si lo configurado es el nombre por omision o tambien es una variante de lo mismo.
        if (b.Length > 0 && b != Normal(rol.PorOmision) && !patron.IsMatch(b))
        {
            return null;
        }

        if (k.FirstOrDefault(x => patron.IsMatch(Normal(x))) is { } vk)
        {
            return (vk, true);
        }

        if (c.FirstOrDefault(x => patron.IsMatch(Normal(x))) is { } vc)
        {
            return (vc, false);
        }

        return null;
    }

    // ------------------------------------------------------------------ la parte en el archivo

    /// <summary>La parte de CadLink con todo lo leido.</summary>
    public string Xml()
    {
        var sb = new StringBuilder(64 + (Xyz.Length * 6) + (Casos.Count * Nudos * 24));
        sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\r\n<desplazamientosDeCadLink xmlns=\"").Append(Urn).Append('"');
        Atributo(sb, "hoja", Hoja);
        Atributo(sb, "programa", Programa);
        Atributo(sb, "version", Version);
        Atributo(sb, "archivo", Archivo);
        Atributo(sb, "firmaArchivo", FirmaArchivo);
        Atributo(sb, "leido", Leido);
        Atributo(sb, "unidades", Unidades);
        Atributo(sb, "nudos", Nudos.ToString(Inv));
        Atributo(sb, "barras", NumeroDeBarras.ToString(Inv));
        Atributo(sb, "areas", NumeroDeAreas.ToString(Inv));
        sb.Append("><nombres>").Append(Esc(string.Join("\t", Nombres.Select(n => n.Replace('\t', ' '))))).Append("</nombres>");
        sb.Append("<xyz>").Append(Base64(Xyz)).Append("</xyz>");
        sb.Append("<barras>").Append(Base64(Barras)).Append("</barras>");
        sb.Append("<areas>").Append(Base64(Areas)).Append("</areas>");

        foreach (var c in Casos)
        {
            sb.Append("<caso");
            Atributo(sb, "rol", c.Rol);
            Atributo(sb, "buscado", c.Buscado);
            Atributo(sb, "nombre", c.Nombre);
            Atributo(sb, "combinacion", c.EsCombinacion ? "1" : "0");
            Atributo(sb, "envolvente", c.EsEnvolvente ? "1" : "0");
            Atributo(sb, "conResultado", c.ConResultado.ToString(Inv));
            sb.Append('>').Append(Base64(c.U)).Append("</caso>");
        }

        return sb.Append("</desplazamientosDeCadLink>").ToString();
    }

    /// <summary>Lo leido de la parte, o null si no es la de CadLink o esta dañada (entonces no cuenta: como si no se hubiera leido).</summary>
    public static DesplazamientosDeEtabs? DeXml(XmlDocument doc)
    {
        if (doc.DocumentElement is not { NamespaceURI: Urn } r)
        {
            return null;
        }

        try
        {
            string A(XmlElement e, string n) => e.GetAttribute(n);
            string Hijo(string n) => r.GetElementsByTagName(n, Urn).Cast<XmlElement>().FirstOrDefault()?.InnerText.Trim() ?? string.Empty;
            var xyz = Flotantes(Hijo("xyz"));
            var nudos = xyz.Length / 3;
            var nombres = Hijo("nombres");
            var barras = Enteros(Hijo("barras"));
            var areas = Enteros(Hijo("areas"));

            if (xyz.Length % 3 != 0 || barras.Any(i => i < 0 || i >= nudos) || !AreasBien(areas, nudos))
            {
                return null;
            }

            var casos = new List<CasoDeDesplazamientos>();

            foreach (XmlElement c in r.GetElementsByTagName("caso", Urn))
            {
                // Un caso dañado no cuenta (los demas si).
                float[] u;

                try
                {
                    u = Flotantes(c.InnerText.Trim());
                }
                catch (FormatException)
                {
                    continue;
                }

                if (u.Length != nudos * 4 || Roles.All(x => x.Rol != A(c, "rol")))
                {
                    continue;
                }

                casos.Add(new CasoDeDesplazamientos(A(c, "rol"), A(c, "buscado"), A(c, "nombre"), A(c, "combinacion") == "1", A(c, "envolvente") == "1",
                    int.TryParse(A(c, "conResultado"), NumberStyles.Integer, Inv, out var n) ? n : nudos, u));
            }

            return new DesplazamientosDeEtabs
            {
                Hoja = A(r, "hoja"),
                Programa = A(r, "programa") is { Length: > 0 } p ? p : "ETABS",
                Version = A(r, "version"),
                Archivo = A(r, "archivo"),
                FirmaArchivo = A(r, "firmaArchivo"),
                Leido = A(r, "leido"),
                Unidades = A(r, "unidades"),
                Nombres = nombres.Length == 0 ? Array.Empty<string>() : nombres.Split('\t'),
                Xyz = xyz,
                Barras = barras,
                Areas = areas,
                Casos = casos,
            };
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private static bool AreasBien(int[] a, int nudos)
    {
        for (var i = 0; i < a.Length;)
        {
            if (i + 1 >= a.Length || a[i + 1] < 3 || i + 2 + a[i + 1] > a.Length)
            {
                return false;
            }

            for (var j = 0; j < a[i + 1]; j++)
            {
                if (a[i + 2 + j] < 0 || a[i + 2 + j] >= nudos)
                {
                    return false;
                }
            }

            i += 2 + a[i + 1];
        }

        return true;
    }

    private static void Atributo(StringBuilder sb, string nombre, string valor) =>
        sb.Append(' ').Append(nombre).Append("=\"").Append(Esc(valor).Replace("\"", "&quot;", StringComparison.Ordinal)).Append('"');

    private static string Esc(string t) => new string(t.Where(ch => ch >= 0x20 || ch is '\t').ToArray())
        .Replace("&", "&amp;", StringComparison.Ordinal).Replace("<", "&lt;", StringComparison.Ordinal).Replace(">", "&gt;", StringComparison.Ordinal)
        .Replace("\t", "&#9;", StringComparison.Ordinal);

    internal static string Base64(float[] v)
    {
        var b = new byte[v.Length * 4];

        for (var i = 0; i < v.Length; i++)
        {
            System.Buffers.Binary.BinaryPrimitives.WriteSingleLittleEndian(b.AsSpan(i * 4), v[i]);
        }

        return Convert.ToBase64String(b);
    }

    internal static string Base64(int[] v)
    {
        var b = new byte[v.Length * 4];

        for (var i = 0; i < v.Length; i++)
        {
            System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(i * 4), v[i]);
        }

        return Convert.ToBase64String(b);
    }

    internal static float[] Flotantes(string t)
    {
        var b = t.Length == 0 ? Array.Empty<byte>() : Convert.FromBase64String(t);

        if (b.Length % 4 != 0)
        {
            throw new FormatException("largo");
        }

        var v = new float[b.Length / 4];

        for (var i = 0; i < v.Length; i++)
        {
            v[i] = System.Buffers.Binary.BinaryPrimitives.ReadSingleLittleEndian(b.AsSpan(i * 4));

            if (!float.IsFinite(v[i]))
            {
                throw new FormatException("no finito");
            }
        }

        return v;
    }

    internal static int[] Enteros(string t)
    {
        var b = t.Length == 0 ? Array.Empty<byte>() : Convert.FromBase64String(t);

        if (b.Length % 4 != 0)
        {
            throw new FormatException("largo");
        }

        var v = new int[b.Length / 4];

        for (var i = 0; i < v.Length; i++)
        {
            v[i] = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(i * 4));
        }

        return v;
    }
}
