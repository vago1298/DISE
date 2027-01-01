using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CadLink.Memorias.Proyecto;

// ============================================================================
//  EL PROYECTO DE UNA MEMORIA DE CALCULO
//
//  Una memoria es una CARPETA:
//
//      <carpeta>\<nombre>.memoria.json   los datos, los capitulos y que hojas entran
//      <carpeta>\hojas\                  las copias de los libros de Excel de ESTE proyecto
//      <carpeta>\viento\                 lo que genera MDOC Viento (proyecto y reporte .xlsx)
//      <carpeta>\imagenes\               plantas, renders, capturas de ETABS...
//
//  Las rutas de los libros y las imagenes se guardan RELATIVAS a la carpeta, para que la
//  memoria se pueda copiar a otra PC o a una USB y siga abriendo.
// ============================================================================

/// <summary>Los datos que van en la portada, en los textos y en los encabezados.</summary>
public sealed class DatosMemoria
{
    public string Proyecto { get; set; } = string.Empty;
    public string Ubicacion { get; set; } = string.Empty;
    public string Propietario { get; set; } = string.Empty;
    public string Solicitante { get; set; } = string.Empty;
    public string Calculo { get; set; } = string.Empty;
    public string Cargo { get; set; } = "ESTRUCTURISTA";
    public string Cedula { get; set; } = string.Empty;
    public string Fecha { get; set; } = string.Empty;
    public string Ciudad { get; set; } = string.Empty;
    public string Empresa { get; set; } = RotulosEmpresa.EmpresaModelo;

    // ---- Encabezado y pie (los del Word de la empresa, editables para otro ingeniero) ----

    /// <summary>El nombre del encabezado, debajo del logo («ROLANDO ORTIZ RAMOS»).</summary>
    public string Ingeniero { get; set; } = RotulosEmpresa.IngenieroModelo;

    /// <summary>La profesion del encabezado («INGENIERO CIVIL»).</summary>
    public string Profesion { get; set; } = RotulosEmpresa.ProfesionModelo;

    /// <summary>La direccion del encabezado, un renglon por linea.</summary>
    public string Direccion { get; set; } = RotulosEmpresa.DireccionModelo;

    /// <summary>El telefono del pie.</summary>
    public string Telefono { get; set; } = RotulosEmpresa.TelefonoModelo;

    // ---- Lo que pregunta el Word de la empresa al abrirse (sus campos FILLIN) ----

    public string AreaConstruccion { get; set; } = string.Empty;
    public string AlturaEdificio { get; set; } = string.Empty;
    public string LongitudX { get; set; } = string.Empty;
    public string LongitudY { get; set; } = string.Empty;
    public string CapacidadSuelo { get; set; } = string.Empty;
    public string ZonaSismica { get; set; } = "C";
    public string TipoSuelo { get; set; } = "II";
    public string Clasificacion { get; set; } = "B";
    public string Q { get; set; } = "2";

    /// <summary>
    /// La imagen grande de la portada (en la memoria modelo, el modelo 3D de ETABS), relativa a
    /// la carpeta de la memoria. Vacio = portada sin imagen.
    /// </summary>
    public string ImagenPortada { get; set; } = string.Empty;
}

/// <summary>Una hoja de un libro que entra en la memoria, con su rango si no se quiere el automatico.</summary>
public sealed class HojaIncluida
{
    public string Nombre { get; set; } = string.Empty;

    /// <summary>«A1:K60». Vacio = el area de impresion de la hoja, o lo usado si no tiene.</summary>
    public string? Rango { get; set; }

    /// <summary>
    /// «'CORTANTE BASAL X'!M8=ER»: la hoja solo sale si esa celda del libro tiene ese valor (el
    /// libro de sismo trae el espectro ER y el EPR; sale el que se eligio). Vacio = siempre.
    /// </summary>
    public string? SoloSi { get; set; }

    /// <summary>
    /// El nombre de una grafica de la hoja («Gráfico 2»): sale esa grafica sola, en lugar de un
    /// rango de celdas. La dibuja CadLink (Salida/GraficaEnLaMemoria.cs); una de barras o de area,
    /// Excel, como imagen.
    /// </summary>
    public string? Grafico { get; set; }
}

/// <summary>De donde salen los calculos de una seccion: un libro de Excel del proyecto.</summary>
public sealed class FuenteExcel
{
    /// <summary>Ruta del libro, relativa a la carpeta de la memoria (p. ej. «hojas\TRABES.xlsm»).</summary>
    public string Archivo { get; set; } = string.Empty;

    public List<HojaIncluida> Hojas { get; set; } = new();

    /// <summary>
    /// Los calculos van como IMAGEN del rango de Excel, como en la memoria modelo (la imagen la
    /// hace Excel, asi sale igual a la hoja, con su formato condicional). Sin Excel en la PC se
    /// usa la tabla de Word. False = siempre tabla de Word (editable en Word).
    /// </summary>
    public bool ComoImagen { get; set; } = true;

    /// <summary>Cada hoja empieza en pagina nueva, como cuando se imprime.</summary>
    public bool HojaPorPagina { get; set; } = true;

    /// <summary>
    /// Los dibujos que hace CadLink de los datos salen como figuras numeradas despues de los calculos de
    /// su hoja: el diagrama de interaccion 3D de la hoja que lo trae (columnas y muros de concreto armado,
    /// bloque CadLink_3D) y los de Salida/DibujosEnLaMemoria (el refuerzo del muro). False = la seccion
    /// sale solo con sus hojas, como antes. Las memorias hechas antes no lo traen: salen.
    /// </summary>
    public bool Diagramas { get; set; } = true;

    /// <summary>
    /// «Usar estos datos en la memoria»: el libro sale aunque todavia tenga los datos de ejemplo de su plantilla (los de la
    /// obra son iguales a los del ejemplo, a proposito). False = un libro con los datos de ejemplo no sale
    /// (ArmadorMemoria.EsDeEjemplo). Las memorias hechas antes no lo traen: false.
    /// </summary>
    public bool UsarDatosDeEjemplo { get; set; }
}

public sealed class ImagenMemoria
{
    /// <summary>Ruta relativa a la carpeta de la memoria.</summary>
    public string Archivo { get; set; } = string.Empty;

    /// <summary>El pie de la figura, sin el «Fig. 1.1», que se numera solo.</summary>
    public string Pie { get; set; } = string.Empty;

    /// <summary>
    /// Lo que mide a lo ancho en la memoria, pt (ronda 25: las vistas del modelo, dos por hoja como en la memoria modelo). Null = lo que
    /// da la imagen, hasta el ancho de la hoja (como siempre).
    /// </summary>
    public double? AnchoPt { get; set; }
}

/// <summary>Un capitulo (nivel 1), seccion (nivel 2) o subseccion (nivel 3) de la memoria.</summary>
public sealed class SeccionMemoria
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..10];

    /// <summary>1 = capitulo, 2 = seccion, 3 = subseccion. El numero (2.1.3) se pone solo.</summary>
    public int Nivel { get; set; } = 2;

    public string Titulo { get; set; } = string.Empty;

    /// <summary>
    /// El texto que va antes de los calculos. Cada renglon es un parrafo; «- » al principio
    /// hace una viñeta y «# » un subtitulo en negritas. Se pueden usar los campos
    /// {PROYECTO}, {UBICACION}, {CALCULO}, {FECHA}... (ver Campos.Lista).
    /// </summary>
    public string Texto { get; set; } = string.Empty;

    /// <summary>
    /// Que aparezca en el documento. Con Incluir = false NO aparece nunca. Con Incluir = true
    /// aparece si tiene algo (texto, figuras, hojas de calculo o subsecciones que aparecen), o
    /// siempre si <see cref="Siempre"/>.
    /// </summary>
    public bool Incluir { get; set; } = true;

    /// <summary>Aparece aunque este vacia (solo su titulo).</summary>
    public bool Siempre { get; set; }

    public FuenteExcel? Fuente { get; set; }

    public List<ImagenMemoria> Imagenes { get; set; } = new();

    /// <summary>Clave del catalogo de hojas de donde salio (para no agregarla dos veces), o null.</summary>
    public string? Plantilla { get; set; }

    /// <summary>
    /// El nombre de esta copia del libro dentro de su seccion («Trabe T-1 (25 × 50 cm)»), cuando el mismo
    /// libro va en varias copias en los capitulos 3, 4 y 5 (una por trabe, por zapata...): todas salen en una
    /// sola seccion y cada una con este subtitulo, sin numero. Null = lo dice la hoja del libro (su nombre
    /// y sus medidas) o, si no lo dice, «Trabe 2» (ver ArmadorMemoria.Subtitulos).
    /// </summary>
    public string? Subtitulo { get; set; }
}

public sealed class ProyectoMemoria
{
    public const int VersionActual = 1;

    public int Version { get; set; } = VersionActual;

    public DatosMemoria Datos { get; set; } = new();

    /// <summary>La plantilla de Word (.docx) con los encabezados y estilos de la empresa. Vacio = la de fabrica.</summary>
    public string? PlantillaWord { get; set; }

    public List<SeccionMemoria> Secciones { get; set; } = new();

    /// <summary>
    /// Las secciones de los libros del catalogo ya estan en el orden del catalogo dentro de su capitulo
    /// (4.1 muros, 4.2 trabes...). Las memorias hechas antes no lo traen: al abrirlas se ordenan una vez
    /// (EditorMemoria.OrdenarDelCatalogo) y despues se respeta lo que se mueva con «Subir» y «Bajar».
    /// </summary>
    public bool SeccionesEnOrden { get; set; }

    /// <summary>
    /// Como salen las figuras 3D que dibuja CadLink en la memoria (los modos de 2.3.3 y los desplazamientos de 2.3.6 y 2.3.7): «lineas»
    /// o «extruido» (EstiloDeVista3D). Null = lo que se escogio en la vista de su hoja (el dato de la copia del libro) o, si nunca se
    /// escogio, lineas. Lo escoge el panel de la seccion («Figuras 3D: Líneas / Extruido», ronda 25).
    /// </summary>
    public string? Figuras3D { get; set; }
}

public static class ArchivoMemoria
{
    public const string Extension = ".memoria.json";

    // Lo que Windows no deja en un nombre de archivo (en Linux Path.GetInvalidFileNameChars solo trae «/»).
    private static readonly char[] NoVanEnUnNombre = { '\\', '/', ':', '*', '?', '"', '<', '>', '|' };

    /// <summary>
    /// El nombre del PDF de la memoria: «MEMORIA DE CÁLCULO NOMBRE DEL PROYECTO.pdf», todo en
    /// mayusculas, como se llama la memoria modelo («MEMORIA DE CÁLCULO CASA THANIA RAMOS»).
    /// Sin nombre de proyecto, el del archivo de la memoria («respaldo»). Lo que Windows no deja
    /// en un nombre de archivo (/ : * ? " &lt; &gt; |) se cambia por un espacio.
    /// </summary>
    public static string NombrePdf(DatosMemoria datos, string? respaldo)
    {
        var nombre = string.IsNullOrWhiteSpace(datos.Proyecto) ? respaldo ?? string.Empty : datos.Proyecto;
        var t = ("MEMORIA DE CÁLCULO " + nombre.Trim()).ToUpperInvariant();
        t = string.Concat(t.Select(c => char.IsControl(c) || NoVanEnUnNombre.Contains(c) || Path.GetInvalidFileNameChars().Contains(c) ? ' ' : c));

        // Sin espacios dobles; Windows tampoco deja un nombre que acabe en punto o espacio.
        t = System.Text.RegularExpressions.Regex.Replace(t, @"\s+", " ").Trim().TrimEnd('.', ' ');
        return t + ".pdf";
    }

    public const string CarpetaHojas = "hojas";

    public const string CarpetaViento = "viento";

    public const string CarpetaImagenes = "imagenes";

    private static readonly JsonSerializerOptions Opciones = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        // Los acentos y la ñ se escriben tal cual: el archivo se puede leer con el Bloc de notas.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static void Guardar(ProyectoMemoria proyecto, string ruta)
    {
        var carpeta = Path.GetDirectoryName(Path.GetFullPath(ruta))!;
        Directory.CreateDirectory(carpeta);

        // Primero a un temporal y luego se reemplaza: si algo falla a medias, el archivo bueno
        // sigue ahi. Es lo mismo que hace el .clk.
        var tmp = ruta + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(proyecto, Opciones), new System.Text.UTF8Encoding(false));
        File.Move(tmp, ruta, overwrite: true);
    }

    public static ProyectoMemoria Leer(string ruta)
    {
        var p = JsonSerializer.Deserialize<ProyectoMemoria>(File.ReadAllText(ruta), Opciones)
                ?? throw new InvalidDataException("El archivo de la memoria esta vacio.");

        if (p.Version > ProyectoMemoria.VersionActual)
        {
            throw new InvalidDataException(
                $"La memoria se hizo con una version mas nueva de CadLink (formato {p.Version}). Actualiza el programa para abrirla.");
        }

        p.Secciones ??= new List<SeccionMemoria>();
        p.Datos ??= new DatosMemoria();

        foreach (var s in p.Secciones)
        {
            s.Imagenes ??= new List<ImagenMemoria>();
            s.Texto ??= string.Empty;
            s.Titulo ??= string.Empty;

            if (s.Fuente is not null)
            {
                s.Fuente.Hojas ??= new List<HojaIncluida>();
            }
        }

        // Una memoria hecha con una version anterior: la grafica del espectro que ahora va
        // aparte y los rangos que cambiaron en el catalogo.
        EditorMemoria.ActualizarDelCatalogo(p);

        // Las copias de un mismo libro (dos trabes, tres zapatas) que quedaron separadas van juntas, en
        // una sola seccion; y una memoria de antes se pone una vez en el orden del catalogo. No se
        // pierde nada: solo se mueven secciones enteras, con lo que se les escribio y palomeo.
        if (!p.SeccionesEnOrden)
        {
            EditorMemoria.OrdenarDelCatalogo(p);
            p.SeccionesEnOrden = true;
        }

        EditorMemoria.JuntarCopias(p);
        return p;
    }

    /// <summary>
    /// Una copia independiente del proyecto. La vista previa y el Word se arman en segundo
    /// plano con la copia, mientras la ventana sigue editando el original.
    /// </summary>
    public static ProyectoMemoria Copiar(ProyectoMemoria p) =>
        JsonSerializer.Deserialize<ProyectoMemoria>(JsonSerializer.Serialize(p, Opciones), Opciones)!;

    /// <summary>Ruta absoluta de algo guardado relativo a la carpeta de la memoria.</summary>
    public static string Absoluta(string carpeta, string relativa) =>
        Path.IsPathRooted(relativa) ? relativa : Path.GetFullPath(Path.Combine(carpeta, relativa.Replace('\\', Path.DirectorySeparatorChar)));

    /// <summary>Ruta relativa a la carpeta si cae dentro de ella; si no, la absoluta.</summary>
    public static string Relativa(string carpeta, string ruta)
    {
        var rel = Path.GetRelativePath(carpeta, ruta);
        return rel.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(rel) ? ruta : rel.Replace(Path.DirectorySeparatorChar, '\\');
    }
}
