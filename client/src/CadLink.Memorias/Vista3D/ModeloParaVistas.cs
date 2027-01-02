using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CadLink.Memorias.Vista3D;

// ============================================================================
//  EL MODELO DE ETABS O SAP2000 GUARDADO EN LA CARPETA DE LA MEMORIA, PARA SUS VISTAS (RONDA 25)
//
//  «en el capítulo 2.1.1 puedes sacar imágenes de ETABS y dibujarlas en CadLink en 3D y colocarlas en la memoria así como mi ejemplo
//  de Word». El boton «Agregar vistas del modelo» del panel de la seccion (MainWindow.VistasDelModelo.cs) lee el modelo abierto en
//  ETABS o SAP2000 (EtabsReader, el mismo lector del plano y del visor 3D) y lo deja aqui, en la carpeta de la memoria:
//
//      <carpeta>\modelo\modelo3d.json
//
//  Es de CadLink (no lo toca Excel ni ETABS): las piezas del visor 3D (Pieza3D: el tipo, el nivel, la seccion o la propiedad, los
//  nudos con su punto de insercion, las medidas, el contorno de la seccion, el giro) mas su MATERIAL (el nombre del material de la
//  propiedad y su tipo en el modelo: concreto, acero, mamposteria) y sus notas. Con el se pintan las vistas de 2.1.1
//  (Salida/VistasDelModelo.cs) y las de 2.2.1 (Salida/IdentificacionDeElementos.cs). Volver a leerlo lo reemplaza.
//
//  EL MATERIAL DE LA VISTA (De): por lo que dice el modelo y, si no dice, por el nombre:
//    1. si el nombre de la propiedad o sus notas dicen mamposteria o madera («MURO DE TABIQUE 15», «VIGA DE MADERA»), eso (aunque el
//       material sea uno de concreto: asi se modelan muchos muros de carga);
//    2. el nombre del material («MAMPOSTERIA», «A992Fy50», «CONC250»), por sus palabras, y si no dice, el de la propiedad («IPR 12X8»);
//    3. el tipo del material en ETABS o SAP2000 (Steel, Concrete, Masonry; Aluminum y ColdFormed cuentan como acero);
//    4. la forma de la seccion (I, C, L, T, TUBO, CAJON, PIPE: perfiles de acero);
//    5. si nada de eso dice, concreto.
//  Las palabras: MAMPOSTERIA, MAMPO, TABIQUE, TABICON, BLOCK, BLOQUE, LADRILLO, ADOBE, MASONRY (mamposteria); ACERO, STEEL, IPR, IPS, HSS,
//  PTR, OR, A36, A992, A572, A500, A50, FY50, ASTM (acero); MADERA, WOOD, TIMBER, PINO, ENCINO (madera); CONCRETO, CONCRETE, CONC, F'C
//  (concreto).
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>De qué se pinta una pieza en las vistas del modelo.</summary>
public enum MaterialDeVista
{
    Concreto,
    Mamposteria,
    Acero,
    Madera,
}

/// <summary>El modelo leído de ETABS o SAP2000 para las vistas de la memoria (ver el encabezado del archivo).</summary>
public sealed class ModeloParaVistas
{
    /// <summary>La carpeta dentro de la de la memoria y el archivo.</summary>
    public const string Carpeta = "modelo";

    public const string Archivo = "modelo3d.json";

    public const int VersionActual = 1;

    /// <summary>«ETABS» o «SAP2000».</summary>
    public string Programa { get; set; } = "ETABS";

    /// <summary>El archivo del modelo (solo su nombre, para decir de donde salio).</summary>
    public string Modelo { get; set; } = string.Empty;

    /// <summary>Cuando se leyo («2025-05-14 10:32»), lo pone quien lo lee.</summary>
    public string Leido { get; set; } = string.Empty;

    public List<Pieza3D> Piezas { get; } = new();

    /// <summary>La ruta del modelo en la carpeta de una memoria.</summary>
    public static string Ruta(string carpetaMemoria) => Path.Combine(carpetaMemoria, Carpeta, Archivo);

    /// <summary>Cambia si cambia lo leido (los nombres de las imagenes la llevan: la vista previa no se queda con la vieja).</summary>
    public string Huella => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Json()))).Substring(0, 10).ToLowerInvariant();

    // ------------------------------------------------------------------ el material

    private static readonly string[] PalabrasMamposteria = { "MAMPOSTERIA", "MAMPOSTERÍA", "MAMPO", "TABIQUE", "TABICON", "TABICÓN", "BLOCK", "BLOQUE", "LADRILLO", "ADOBE", "MASONRY" };

    private static readonly string[] PalabrasAcero = { "ACERO", "STEEL", "IPR", "IPS", "HSS", "PTR", "OR", "A36", "A992", "A572", "A500", "A50", "FY50", "ASTM" };

    private static readonly string[] PalabrasMadera = { "MADERA", "WOOD", "TIMBER", "PINO", "ENCINO" };

    private static readonly string[] PalabrasConcreto = { "CONCRETO", "CONCRETE", "CONC", "F'C", "FC" };

    private static readonly string[] FormasDeAcero = { "I", "C", "L", "T", "TUBO", "CAJON", "CAJÓN", "PIPE", "BOX", "2L", "DOBLEANGULO" };

    /// <summary>De qué se pinta la pieza (ver el encabezado del archivo).</summary>
    public static MaterialDeVista De(Pieza3D p)
    {
        ArgumentNullException.ThrowIfNull(p);

        // La mamposteria y la madera las dice el nombre de la propiedad aunque su material sea uno de concreto («MURO DE TABIQUE 15»
        // con CONC250: asi se modelan muchos muros de carga).
        var delNombre = PorPalabras(p.Seccion + " " + p.Notas);

        if (delNombre is MaterialDeVista.Mamposteria or MaterialDeVista.Madera)
        {
            return delNombre.Value;
        }

        if (PorPalabras(p.Material) is { } m)
        {
            return m;
        }

        if (delNombre is { } s)
        {
            return s;
        }

        if (PorTipo(p.TipoMaterial) is { } t)
        {
            return t;
        }

        var forma = (p.Forma ?? string.Empty).Trim().ToUpperInvariant();
        return p.Tipo is not (TipoPieza3D.Muro or TipoPieza3D.Losa) && FormasDeAcero.Contains(forma) ? MaterialDeVista.Acero : MaterialDeVista.Concreto;
    }

    /// <summary>El material por las palabras de un nombre (ver el encabezado), o null si no dice.</summary>
    public static MaterialDeVista? PorPalabras(string? texto)
    {
        var palabras = Palabras(texto);

        if (palabras.Count == 0)
        {
            return null;
        }

        bool Alguna(string[] lista) => palabras.Any(w => lista.Any(x => w == x || (x.Length >= 4 && w.StartsWith(x, StringComparison.Ordinal))));

        // La mamposteria antes que el concreto: «MURO DE MAMPOSTERIA CON CASTILLOS DE CONCRETO» es un muro de mamposteria.
        if (Alguna(PalabrasMamposteria))
        {
            return MaterialDeVista.Mamposteria;
        }

        if (Alguna(PalabrasMadera))
        {
            return MaterialDeVista.Madera;
        }

        if (Alguna(PalabrasAcero))
        {
            return MaterialDeVista.Acero;
        }

        return Alguna(PalabrasConcreto) ? MaterialDeVista.Concreto : null;
    }

    /// <summary>El material por el tipo de ETABS o SAP2000 (eMatType: 1 acero, 2 concreto, 4 aluminio, 5 laminado en frio, 8 mamposteria).</summary>
    public static MaterialDeVista? PorTipo(string? tipo) => (tipo ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "acero" or "steel" or "1" or "aluminio" or "aluminum" or "4" or "coldformed" or "5" => MaterialDeVista.Acero,
        "concreto" or "concrete" or "2" => MaterialDeVista.Concreto,
        "mamposteria" or "masonry" or "8" => MaterialDeVista.Mamposteria,
        "madera" or "wood" => MaterialDeVista.Madera,
        _ => null,
    };

    /// <summary>El nombre del tipo de material de ETABS o SAP2000 (el numero de eMatType) como lo guarda CadLink; vacio si no es de los que se pintan.</summary>
    public static string NombreDelTipo(int eMatType) => eMatType switch
    {
        1 or 4 or 5 => "acero",
        2 => "concreto",
        8 => "mamposteria",
        _ => string.Empty,
    };

    private static List<string> Palabras(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return new List<string>();
        }

        var t = texto.ToUpperInvariant().Replace('Á', 'A').Replace('É', 'E').Replace('Í', 'I').Replace('Ó', 'O').Replace('Ú', 'U');
        var res = new List<string>();
        var sb = new StringBuilder();

        void Cerrar()
        {
            if (sb.Length > 0)
            {
                res.Add(sb.ToString());
                sb.Clear();
            }
        }

        foreach (var ch in t)
        {
            if (char.IsLetterOrDigit(ch) || ch == '\'')
            {
                // «A992FY50» se parte en letras y numeros al cambiar de letra a numero solo si empieza con letras: A992 se queda junto.
                sb.Append(ch);
            }
            else
            {
                Cerrar();
            }
        }

        Cerrar();

        // Tambien los pedazos de letras sueltas («IPR12X8» → «IPR»; «MURO15CM» → «MURO»).
        foreach (var w in res.ToList())
        {
            var letras = new string(w.TakeWhile(char.IsLetter).ToArray());

            if (letras.Length >= 2 && letras.Length < w.Length)
            {
                res.Add(letras);
            }
        }

        return res;
    }

    // ------------------------------------------------------------------ el archivo

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static readonly JsonSerializerOptions Opciones = new()
    {
        WriteIndented = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Una pieza en el archivo (nombres cortos: un edificio tiene miles).</summary>
    private sealed class PiezaJson
    {
        [JsonPropertyName("t")] public string T { get; set; } = "columna";
        [JsonPropertyName("id")] public string? Id { get; set; }
        [JsonPropertyName("n")] public string? N { get; set; }
        [JsonPropertyName("s")] public string? S { get; set; }
        [JsonPropertyName("d")] public string? D { get; set; }
        [JsonPropertyName("m")] public string? M { get; set; }
        [JsonPropertyName("mt")] public string? Mt { get; set; }
        [JsonPropertyName("no")] public string? No { get; set; }
        [JsonPropertyName("p")] public double[]? P { get; set; }
        [JsonPropertyName("mz")] public double[]? Mz { get; set; }
        [JsonPropertyName("b")] public double B { get; set; }
        [JsonPropertyName("h")] public double H { get; set; }
        [JsonPropertyName("a")] public double A { get; set; }
        [JsonPropertyName("f")] public string? F { get; set; }
        [JsonPropertyName("c")] public double[]? C { get; set; }
        [JsonPropertyName("hu")] public double[]? Hu { get; set; }
        [JsonPropertyName("r")] public bool R { get; set; }
        [JsonPropertyName("ri")] public double Ri { get; set; }
        [JsonPropertyName("v")] public double[]? V { get; set; }
    }

    private sealed class ArchivoJson
    {
        [JsonPropertyName("version")] public int Version { get; set; } = VersionActual;
        [JsonPropertyName("programa")] public string? Programa { get; set; }
        [JsonPropertyName("modelo")] public string? Modelo { get; set; }
        [JsonPropertyName("leido")] public string? Leido { get; set; }
        [JsonPropertyName("piezas")] public List<PiezaJson> Piezas { get; set; } = new();
    }

    private static double R4(double v) => Math.Round(v, 4) is var r && r == 0 ? 0 : r;

    /// <summary>El archivo como JSON (una linea).</summary>
    public string Json()
    {
        var a = new ArchivoJson { Programa = Programa, Modelo = Modelo, Leido = Leido };

        foreach (var p in Piezas)
        {
            a.Piezas.Add(new PiezaJson
            {
                T = EscenaVista3D.NombreDelTipo(p.Tipo),
                Id = Vacio(p.Id),
                N = Vacio(p.Nivel),
                S = Vacio(p.Seccion),
                D = Vacio(p.Dimensiones),
                M = Vacio(p.Material),
                Mt = Vacio(p.TipoMaterial),
                No = Vacio(p.Notas),
                P = p.Tipo is TipoPieza3D.Muro or TipoPieza3D.Losa ? null : new[] { R4(p.X1), R4(p.Y1), R4(p.Z1), R4(p.X2), R4(p.Y2), R4(p.Z2) },
                Mz = Math.Abs(p.MovidoZI) + Math.Abs(p.MovidoZJ) > 1e-9 ? new[] { R4(p.MovidoZI), R4(p.MovidoZJ) } : null,
                B = R4(p.Ancho),
                H = R4(p.Peralte),
                A = R4(p.AnguloGrados),
                F = p.Forma is "RECT" or "" ? null : p.Forma,
                C = p.Contorno.Length > 0 ? p.Contorno.Select(R4).ToArray() : null,
                Hu = p.Hueco.Length > 0 ? p.Hueco.Select(R4).ToArray() : null,
                R = p.Redonda,
                Ri = R4(p.RadioInterior),
                V = p.Vertices3D.Count > 0 ? p.Vertices3D.SelectMany(v => new[] { R4(v.X), R4(v.Y), R4(v.Z) }).ToArray() : null,
            });
        }

        return JsonSerializer.Serialize(a, Opciones);
    }

    private static string? Vacio(string? s) => string.IsNullOrEmpty(s) ? null : s;

    /// <summary>Lo lee de un JSON; InvalidDataException si no es el de CadLink o es de una version mas nueva.</summary>
    public static ModeloParaVistas DeJson(string json)
    {
        ArchivoJson? a;

        try
        {
            a = JsonSerializer.Deserialize<ArchivoJson>(json, Opciones);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("El modelo guardado de la memoria está dañado: " + ex.Message, ex);
        }

        if (a is null)
        {
            throw new InvalidDataException("El modelo guardado de la memoria está vacío.");
        }

        if (a.Version > VersionActual)
        {
            throw new InvalidDataException($"El modelo guardado es de una versión más nueva de CadLink (formato {a.Version.ToString(Inv)}).");
        }

        var m = new ModeloParaVistas { Programa = a.Programa ?? "ETABS", Modelo = a.Modelo ?? string.Empty, Leido = a.Leido ?? string.Empty };

        foreach (var j in a.Piezas ?? new List<PiezaJson>())
        {
            var p = new Pieza3D
            {
                Tipo = j.T switch
                {
                    "columna" => TipoPieza3D.Columna,
                    "trabe" => TipoPieza3D.Trabe,
                    "diagonal" => TipoPieza3D.Diagonal,
                    "muro" => TipoPieza3D.Muro,
                    _ => TipoPieza3D.Losa,
                },
                Id = j.Id ?? string.Empty,
                Nivel = j.N ?? string.Empty,
                Seccion = j.S ?? string.Empty,
                Dimensiones = j.D ?? string.Empty,
                Material = j.M ?? string.Empty,
                TipoMaterial = j.Mt ?? string.Empty,
                Notas = j.No ?? string.Empty,
                Ancho = j.B,
                Peralte = j.H,
                AnguloGrados = j.A,
                Forma = j.F ?? "RECT",
                Contorno = j.C ?? Array.Empty<double>(),
                Hueco = j.Hu ?? Array.Empty<double>(),
                Redonda = j.R,
                RadioInterior = j.Ri,
            };

            if (j.P is { Length: 6 } q)
            {
                (p.X1, p.Y1, p.Z1, p.X2, p.Y2, p.Z2) = (q[0], q[1], q[2], q[3], q[4], q[5]);
            }

            if (j.Mz is { Length: 2 } mz)
            {
                (p.MovidoZI, p.MovidoZJ) = (mz[0], mz[1]);
            }

            if (j.V is { } v)
            {
                for (var k = 0; k + 2 < v.Length; k += 3)
                {
                    p.Vertices3D.Add((v[k], v[k + 1], v[k + 2]));
                }
            }

            m.Piezas.Add(p);
        }

        return m;
    }

    /// <summary>Lo guarda en la carpeta de la memoria (a un temporal y luego se reemplaza). Devuelve la ruta.</summary>
    public string Guardar(string carpetaMemoria)
    {
        var ruta = Ruta(carpetaMemoria);
        Directory.CreateDirectory(Path.GetDirectoryName(ruta)!);
        var tmp = ruta + ".tmp";
        File.WriteAllText(tmp, Json(), new UTF8Encoding(false));
        File.Move(tmp, ruta, overwrite: true);
        return ruta;
    }

    /// <summary>El modelo guardado en la carpeta de la memoria, o null si no hay (InvalidDataException si esta dañado).</summary>
    public static ModeloParaVistas? Leer(string carpetaMemoria)
    {
        var ruta = Ruta(carpetaMemoria);
        return File.Exists(ruta) ? DeJson(File.ReadAllText(ruta)) : null;
    }

    /// <summary>Cuantas barras y cuantas areas, para decirlo («412 barras y 96 muros y losas»).</summary>
    public string Resumen()
    {
        var barras = Piezas.Count(p => p.Tipo is not (TipoPieza3D.Muro or TipoPieza3D.Losa));
        var areas = Piezas.Count - barras;
        return $"{barras.ToString(Inv)} barra{(barras == 1 ? "" : "s")} y {areas.ToString(Inv)} muro{(areas == 1 ? "" : "s")} y losa{(areas == 1 ? "" : "s")}";
    }
}
