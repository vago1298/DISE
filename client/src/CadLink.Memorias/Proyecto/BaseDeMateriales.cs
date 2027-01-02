using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Proyecto;

// ============================================================================
//  LA BASE DE MATERIALES DEL LIBRO DE CARGAS, Y TUS MATERIALES
//
//  Lo pidio el usuario: «que en las cargas tenga yo una base de datos con las tablas que te pase para que
//  si quiero un material lo tome de ahi (si hay dos valores de un material que tome el mas desfavorable) y
//  que esa misma tabla me deje editarla por si mas adelante agrego mas materiales».
//
//  El libro «2. ANALISIS DE CARGAS» trae la hoja BASE DE MATERIALES (la escribe tools/cargas_base_materiales.py):
//  las tablas 1.A y 1.B de la NTC-Criterios y Acciones 2023 y, abajo, «TUS MATERIALES», renglones vacios
//  para los del usuario. En ANALISIS el material de cada capa se escoge de una lista y el peso sale solo.
//  Aqui esta lo que hace CadLink con eso:
//
//  1. TUS MATERIALES DE UN PROYECTO A OTRO. Los materiales que agregas viven en el libro de ese proyecto; para
//     que te sirvan en los siguientes, CadLink los guarda en su archivo (ArchivoDeMateriales:
//     LocalApplicationData\CadLink\materiales-cargas.json, junto a preferencias.json; no junto al programa,
//     porque 10-actualizar.bat baja una carpeta nueva). Las reglas:
//       - al abrir un libro de cargas (una copia nueva o la de una memoria), CadLink le pone en TUS MATERIALES
//         los de tu archivo que el libro no tiene, y pone en tu archivo los del libro que tu archivo no tiene
//         (los que agregaste en Excel, o los de un proyecto viejo). Nunca cambia ni quita lo que ya tiene el
//         libro: los numeros de un proyecto no cambian solos al volver a abrirlo;
//       - si un material esta en los dos con valores distintos, cada quien se queda con el suyo y CadLink lo
//         dice: el libro conserva el de su proyecto y tu archivo el ultimo que guardaste;
//       - lo que agregas o cambias en TUS MATERIALES desde CadLink (la hoja como app o como hoja) se guarda en
//         tu archivo en ese momento;
//       - si borras un material desde CadLink (o le cambias el nombre), sale de tu archivo y se anota como
//         borrado, para que un libro que todavia lo tiene no lo vuelva a meter. Los libros que ya lo tienen se
//         quedan con el suyo. Lo que borres en Excel solo se borra de ese libro: CadLink no se entera.
//     Se reconoce un material por su nombre, sin espacios a los lados y sin distinguir mayusculas (como el
//     BUSCARV de ANALISIS). Los renglones de la NTC no se guardan: son los del libro.
//
//  3. EL LIBRO DE CARGAS DE LAS NTC 2023 (ronda 27, CargasNtc2023). Sus materiales estan en una sola tabla, en la hoja
//     MATERIALES (el catalogo de la empresa, las tablas de la NTC y, al final, TUS MATERIALES), con las mismas columnas que BASE
//     DE MATERIALES (B a I y N). Sus renglones se conocen por el nombre MAT_TUYOS del libro (no hay un titulo «TUS MATERIALES»
//     entre ellos: la tabla es la lista de cada capa). Todo lo de arriba vale igual; no tiene ANALISIS que poner al dia.
//
//  2. LAS FORMULAS DE ANALISIS. Las de Peso vol., Carga y Tipo de cada capa buscan el material en MATERIALES,
//     en TUS MATERIALES y en la NTC. Las macros del libro, al traer un Load Set de ETABS o hacer uno nuevo
//     (ResetBloque), vuelven a escribir las de antes, que solo buscan en MATERIALES: un material de la base
//     saldria con peso 0. Las macros no se tocan; CadLink pone al dia esas formulas al terminar cada macro y
//     al abrir el libro (PonerAlDiaFormulas).
// ============================================================================

/// <summary>
/// Un material de la base: lo que da la tabla de la NTC (o lo que escribio el usuario). La unidad es t/m³ (peso
/// volumetrico) o kg/m² (peso por area); «PorCadaCm» es la x de los que la tabla da «por cada x cm de espesor».
/// </summary>
public sealed record MaterialDeBase(string Nombre, string Unidad, double? Minimo, double? Maximo, double? PorCadaCm = null,
    string Grupo = "", string Subgrupo = "", string Nota = "")
{
    /// <summary>t/m³ (empieza con «t», sin distinguir mayúsculas, como el LEFT(E8,1)="t" de la hoja).</summary>
    public bool EnToneladas => Unidad.TrimStart().StartsWith("t", StringComparison.OrdinalIgnoreCase);

    /// <summary>kg/m² (empieza con «k», sin distinguir mayúsculas, como el LEFT(E8,1)="k" de la hoja).</summary>
    public bool EnKilos => Unidad.TrimStart().StartsWith("k", StringComparison.OrdinalIgnoreCase);

    /// <summary>Tiene nombre, unidad y al menos un valor: ANALISIS lo puede usar.</summary>
    public bool Completo => Nombre.Trim().Length > 0 && (EnToneladas || EnKilos) && (Minimo ?? Maximo) is not null;

    /// <summary>El valor de diseño: el máximo, el más desfavorable para la carga muerta (o el mínimo, si se pide).</summary>
    public double? ValorDeDiseno(bool minimo = false) => (Minimo, Maximo) switch
    {
        (null, null) => null,
        ({ } a, null) => a,
        (null, { } b) => b,
        ({ } a, { } b) => minimo ? Math.Min(a, b) : Math.Max(a, b),
    };

    /// <summary>Lo que es en ANALISIS: ESPESOR (peso volumétrico × espesor) o CARGA FIJA (kg/m² directos).</summary>
    public string Tipo => EnKilos && PorCadaCm is not > 0 && ValorDeDiseno() is not null ? "CARGA FIJA" : "ESPESOR";

    /// <summary>El peso volumétrico (kg/m³) que usa ANALISIS: t/m³ × 1000, o «valor por cada x cm» × 100 / x.</summary>
    public double? PesoVolumetrico(bool minimo = false) => Tipo != "ESPESOR" || ValorDeDiseno(minimo) is not { } v ? null
        : EnToneladas ? v * 1000
        : EnKilos && PorCadaCm is > 0 and var x ? v * 100 / x
        : null;

    /// <summary>La carga (kg/m²) de un material de peso por área, sin espesor.</summary>
    public double? CargaFija(bool minimo = false) => Tipo == "CARGA FIJA" ? ValorDeDiseno(minimo) : null;

    /// <summary>El peso de una capa de ese espesor (m), en kg/m², como lo calcula ANALISIS.</summary>
    public double PesoDeCapa(double espesor, bool minimo = false) =>
        CargaFija(minimo) ?? (PesoVolumetrico(minimo) is { } g ? g * espesor : 0);

    /// <summary>Los mismos valores (unidad, mínimo, máximo, por cada x cm): lo que cambia el peso.</summary>
    public bool MismosValores(MaterialDeBase otro) =>
        EnToneladas == otro.EnToneladas && EnKilos == otro.EnKilos && Igual(Minimo, otro.Minimo) && Igual(Maximo, otro.Maximo)
        && Igual(PorCadaCm is > 0 ? PorCadaCm : null, otro.PorCadaCm is > 0 ? otro.PorCadaCm : null);

    private static bool Igual(double? a, double? b) => (a, b) switch
    {
        (null, null) => true,
        ({ } x, { } y) => Math.Abs(x - y) <= 1e-9 * Math.Max(1, Math.Max(Math.Abs(x), Math.Abs(y))),
        _ => false,
    };

    /// <summary>La clave con que se reconoce: el nombre sin espacios a los lados y sin distinguir mayúsculas.</summary>
    public static string Clave(string nombre) => nombre.Trim().ToUpperInvariant();
}

/// <summary>Lo que paso al poner tus materiales en un libro (BaseDeMateriales.Unir).</summary>
public sealed record UnionDeMateriales(
    IReadOnlyList<string> AlLibro, IReadOnlyList<string> AlArchivo, IReadOnlyList<string> Distintos, IReadOnlyList<string> SinLugar, int FormulasAlDia)
{
    public bool CambioElLibro => AlLibro.Count > 0 || FormulasAlDia > 0;

    /// <summary>Lo que se dice en la barra de estado (vacío si no pasó nada).</summary>
    public string Texto()
    {
        var partes = new List<string>();

        if (AlLibro.Count > 0)
        {
            partes.Add($"se pusieron {AlLibro.Count} de tus materiales en TUS MATERIALES ({Lista(AlLibro)})");
        }

        if (AlArchivo.Count > 0)
        {
            partes.Add($"{AlArchivo.Count} de este libro quedaron en tu base ({Lista(AlArchivo)})");
        }

        if (Distintos.Count > 0)
        {
            partes.Add($"este libro y tu base tienen valores distintos de {Lista(Distintos)}: el libro se queda con los suyos");
        }

        if (SinLugar.Count > 0)
        {
            partes.Add($"no cupieron {SinLugar.Count} en TUS MATERIALES ({Lista(SinLugar)})");
        }

        return partes.Count == 0 ? string.Empty : "Tus materiales: " + string.Join("; ", partes) + ".";
    }

    private static string Lista(IReadOnlyList<string> nombres) =>
        string.Join(", ", nombres.Take(3).Select(n => "«" + n + "»")) + (nombres.Count > 3 ? $" y {nombres.Count - 3} más" : string.Empty);
}

/// <summary>La hoja BASE DE MATERIALES de un libro de cargas: leerla, ponerle tus materiales y poner al día ANALISIS.</summary>
public static class BaseDeMateriales
{
    public const string Hoja = "BASE DE MATERIALES";
    public const string TituloNorma = "NTC-CRITERIOS Y ACCIONES 2023: TABLAS 1.A Y 1.B";
    public const string TituloTuyos = "TUS MATERIALES";
    public const string Analisis = "ANALISIS";

    // Las columnas de la hoja (B a I y N).
    private const int CNombre = 2;
    private const int CGrupo = 3;
    private const int CSubgrupo = 4;
    private const int CUnidad = 5;
    private const int CMinimo = 6;
    private const int CMaximo = 7;
    private const int CPorCada = 8;
    private const int CValor = 9;
    private const int CNota = 14;

    /// <summary>El nombre del libro de cargas de las NTC 2023 con los renglones de TUS MATERIALES (ronda 27).</summary>
    public const string NombreTuyos = "MAT_TUYOS";

    /// <summary>El de toda su tabla de materiales (catalogo, NTC y tuyos).</summary>
    public const string NombreTodos = "MAT_TODOS";

    /// <summary>El libro de cargas con su base: el de antes (CARGAS, ANALISIS, MATERIALES y BASE DE MATERIALES) o el de las NTC 2023 (MAT_TUYOS).</summary>
    public static bool EsLibroDeCargas(LibroCalculo libro) =>
        (libro.Hoja(Hoja) is not null && libro.Hoja(Analisis) is not null && libro.Hoja("CARGAS") is not null && libro.Hoja("MATERIALES") is not null)
        || EnLaTabla(libro) is not null;

    /// <summary>¿Trae una base de materiales (la hoja BASE DE MATERIALES, o el nombre MAT_TUYOS del libro de las NTC 2023)? Sin calcular.</summary>
    public static bool TieneBase(LibroConFormato libro) =>
        libro.Hoja(Hoja) is not null || libro.Nombres.ContainsKey(NombreTuyos);

    /// <summary>La hoja de la base del libro: BASE DE MATERIALES, o MATERIALES en el de las NTC 2023.</summary>
    public static string HojaDe(LibroCalculo libro) => EnLaTabla(libro)?.Hoja ?? Hoja;

    /// <summary>El libro de las NTC 2023: la hoja y los renglones de TUS MATERIALES (MAT_TUYOS), o null.</summary>
    private static (string Hoja, int Primera, int Ultima)? EnLaTabla(LibroCalculo libro) =>
        libro.RangoDelNombre(NombreTuyos) is { } r && libro.Hoja(r.Hoja) is not null ? (r.Hoja, r.Rango.Fila1, r.Rango.Fila2) : null;

    /// <summary>Los renglones de la NTC (los que siguen al encabezado de su título), con su material.</summary>
    public static IReadOnlyList<(int Fila, MaterialDeBase Material)> DeLaNorma(LibroCalculo libro)
    {
        // El de las NTC 2023: los renglones de su tabla cuya fuente (M) es la NTC.
        if (EnLaTabla(libro) is { } t && libro.RangoDelNombre(NombreTodos) is { } todos)
        {
            return Enumerable.Range(todos.Rango.Fila1, Math.Max(0, t.Primera - todos.Rango.Fila1))
                .Where(f => Convert.ToString(libro.Valor(t.Hoja, f, 13), CultureInfo.InvariantCulture)?.StartsWith("NTC", StringComparison.Ordinal) == true)
                .Select(f => (f, Leer(libro, f))).Where(x => x.Item2 is not null).Select(x => (x.f, x.Item2!)).ToList();
        }

        return Renglones(libro, TituloNorma).Where(r => r.Material is not null).Select(r => (r.Fila, r.Material!)).ToList();
    }

    /// <summary>Los renglones de TUS MATERIALES (todos, con null los vacíos).</summary>
    public static IReadOnlyList<(int Fila, MaterialDeBase? Material)> RenglonesTuyos(LibroCalculo libro)
    {
        if (EnLaTabla(libro) is { } t)
        {
            return Enumerable.Range(t.Primera, t.Ultima - t.Primera + 1).Where(f => libro.EsFormula(t.Hoja, f, CValor)).Select(f => (f, Leer(libro, f))).ToList();
        }

        return Renglones(libro, TituloTuyos);
    }

    /// <summary>Tus materiales del libro (los renglones con nombre).</summary>
    public static IReadOnlyList<MaterialDeBase> Tuyos(LibroCalculo libro) =>
        RenglonesTuyos(libro).Where(r => r.Material is not null).Select(r => r.Material!).ToList();

    /// <summary>El renglón de TUS MATERIALES, o null si esa fila no es de ahí.</summary>
    public static bool EsRenglonTuyo(LibroCalculo libro, int fila) => RenglonesTuyos(libro).Any(r => r.Fila == fila);

    /// <summary>El material de ese renglón de la hoja (null si no tiene nombre).</summary>
    public static MaterialDeBase? Leer(LibroCalculo libro, int fila)
    {
        var hoja = HojaDe(libro);

        string T(int c) => libro.Valor(hoja, fila, c) switch
        {
            null => string.Empty,
            double d => d.ToString("R", CultureInfo.InvariantCulture),
            var v => Convert.ToString(v, CultureInfo.InvariantCulture)?.Trim() ?? string.Empty,
        };

        double? N(int c) => libro.Valor(hoja, fila, c) switch
        {
            double d => d,
            string s when LibroCalculo.NumeroEscrito(s.Trim()) is { } x => x,
            _ => null,
        };

        var nombre = T(CNombre);
        return nombre.Length == 0 ? null : new MaterialDeBase(nombre, T(CUnidad), N(CMinimo), N(CMaximo), N(CPorCada), T(CGrupo), T(CSubgrupo), T(CNota));
    }

    /// <summary>Los renglones de una sección: del que sigue a su encabezado («Material») hasta el último con fórmula de valor de diseño.</summary>
    private static IReadOnlyList<(int Fila, MaterialDeBase? Material)> Renglones(LibroCalculo libro, string titulo)
    {
        var h = libro.Hoja(Hoja);

        if (h is null)
        {
            return Array.Empty<(int, MaterialDeBase?)>();
        }

        var inicio = 0;

        for (var f = 1; f <= h.MaxFila; f++)
        {
            if (Convert.ToString(libro.Valor(Hoja, f, CNombre), CultureInfo.InvariantCulture)?.Trim() == titulo)
            {
                inicio = f;
                break;
            }
        }

        if (inicio == 0)
        {
            return Array.Empty<(int, MaterialDeBase?)>();
        }

        // El encabezado («Material») y luego los renglones, mientras tengan la fórmula del valor de diseño.
        var primero = inicio + 1;

        while (primero <= h.MaxFila && !string.Equals(Convert.ToString(libro.Valor(Hoja, primero, CNombre), CultureInfo.InvariantCulture)?.Trim(), "Material",
                   StringComparison.Ordinal))
        {
            primero++;

            if (primero > inicio + 3)
            {
                return Array.Empty<(int, MaterialDeBase?)>();
            }
        }

        var res = new List<(int, MaterialDeBase?)>();

        for (var f = primero + 1; f <= h.MaxFila && libro.EsFormula(Hoja, f, CValor); f++)
        {
            res.Add((f, Leer(libro, f)));
        }

        return res;
    }

    /// <summary>Escribe un material en un renglón de la hoja (null lo vacía).</summary>
    public static void Escribir(LibroCalculo libro, int fila, MaterialDeBase? m)
    {
        var h = libro.Hoja(HojaDe(libro)) ?? throw new InvalidOperationException($"El libro no tiene la hoja «{HojaDe(libro)}».");
        object? Limpio(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
        object? Numero(double? x) => x;

        libro.PonerDesdeMacro(h, fila, CNombre, Limpio(m?.Nombre));
        libro.PonerDesdeMacro(h, fila, CGrupo, Limpio(m?.Grupo));
        libro.PonerDesdeMacro(h, fila, CSubgrupo, Limpio(m?.Subgrupo));
        libro.PonerDesdeMacro(h, fila, CUnidad, m is null ? null : m.EnToneladas ? "t/m³" : m.EnKilos ? "kg/m²" : Limpio(m.Unidad));
        libro.PonerDesdeMacro(h, fila, CMinimo, Numero(m?.Minimo));
        libro.PonerDesdeMacro(h, fila, CMaximo, Numero(m?.Maximo));
        libro.PonerDesdeMacro(h, fila, CPorCada, Numero(m?.PorCadaCm is > 0 ? m.PorCadaCm : null));
        libro.PonerDesdeMacro(h, fila, CNota, Limpio(m?.Nota));
    }

    /// <summary>
    /// Pone tus materiales en el libro y los del libro en tu archivo (ver «Tus materiales de un proyecto a
    /// otro» arriba), y pone al día las fórmulas de ANALISIS. Guarda el archivo si cambió. El libro queda con
    /// cambios sin guardar si se le puso algo: lo guarda quien lo tiene (la App, con lo demás).
    /// </summary>
    public static UnionDeMateriales Unir(LibroCalculo libro, ArchivoDeMateriales archivo)
    {
        if (!EsLibroDeCargas(libro))
        {
            return new UnionDeMateriales(Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>(), 0);
        }

        var renglones = RenglonesTuyos(libro);
        var delLibro = renglones.Where(r => r.Material is not null).ToDictionary(r => MaterialDeBase.Clave(r.Material!.Nombre), r => r.Material!);
        var vacios = new Queue<int>(renglones.Where(r => r.Material is null).Select(r => r.Fila));
        var alLibro = new List<string>();
        var alArchivo = new List<string>();
        var distintos = new List<string>();
        var sinLugar = new List<string>();

        foreach (var m in archivo.Materiales)
        {
            if (delLibro.TryGetValue(MaterialDeBase.Clave(m.Nombre), out var ya))
            {
                if (!ya.MismosValores(m))
                {
                    distintos.Add(ya.Nombre);
                }

                continue;
            }

            if (!vacios.TryDequeue(out var fila))
            {
                sinLugar.Add(m.Nombre);
                continue;
            }

            Escribir(libro, fila, m);
            alLibro.Add(m.Nombre);
        }

        foreach (var m in delLibro.Values)
        {
            if (m.Completo && !archivo.Tiene(m.Nombre) && !archivo.Borrado(m.Nombre))
            {
                archivo.Poner(m);
                alArchivo.Add(m.Nombre);
            }
        }

        if (alArchivo.Count > 0)
        {
            archivo.Guardar();
        }

        return new UnionDeMateriales(alLibro, alArchivo, distintos, sinLugar, PonerAlDiaFormulas(libro));
    }

    /// <summary>
    /// Después de que el usuario escribió en un renglón de TUS MATERIALES (desde CadLink): lo que quedó se
    /// guarda en tu archivo. «Antes» es el material que tenía el renglón: si se borró o se le cambió el nombre,
    /// el de antes sale de tu archivo (y se anota como borrado). Devuelve lo que se dice, o null si no pasó nada.
    /// </summary>
    public static string? AlEscribir(LibroCalculo libro, int fila, MaterialDeBase? antes, ArchivoDeMateriales archivo)
    {
        if (!EsLibroDeCargas(libro) || !EsRenglonTuyo(libro, fila))
        {
            return null;
        }

        var ahora = Leer(libro, fila);
        string? texto = null;
        var cambio = false;

        if (antes is not null && (ahora is null || MaterialDeBase.Clave(ahora.Nombre) != MaterialDeBase.Clave(antes.Nombre)))
        {
            // Otro renglón con el mismo nombre (repetido): ese sigue siendo tuyo.
            if (!Tuyos(libro).Any(m => MaterialDeBase.Clave(m.Nombre) == MaterialDeBase.Clave(antes.Nombre)))
            {
                cambio |= archivo.Quitar(antes.Nombre);
                texto = $"«{antes.Nombre}» salió de tu base de materiales: ya no se pone en tus libros de cargas nuevos.";
            }
        }

        if (ahora is { Completo: true })
        {
            // Lo de antes en tu archivo, distinto en algo (también el grupo o la nota): se cambia.
            if (archivo.Buscar(ahora.Nombre) != ahora)
            {
                archivo.Poner(ahora);
                cambio = true;
                texto = $"«{ahora.Nombre}» quedó en tu base de materiales: sale en tus libros de cargas siguientes.";
            }
        }

        if (cambio && !archivo.Guardar())
        {
            texto = $"No se pudo guardar tu base de materiales en {archivo.Ruta}: {archivo.Error}";
        }

        return texto;
    }

    // ------------------------------------------------------------------ las fórmulas de ANALISIS

    // Las de siempre (las que escribe la macro ResetBloque): solo buscan en MATERIALES.
    private static readonly Regex ViejaH = new(@"^=IF\(LEN\(B(\d+)\)=0,"""",IFERROR\(VLOOKUP\(B\1,MATERIALES!\$B\$5:\$E\$84,2,FALSE\),""ESPESOR""\)\)$",
        RegexOptions.CultureInvariant);

    private static readonly Regex ViejaD = new(
        @"^=IF\(OR\(LEN\(B(\d+)\)=0,H\1=""CARGA FIJA"",H\1=""TINACO""\),"""",IFERROR\(VLOOKUP\(B\1,MATERIALES!\$B\$5:\$E\$84,3,FALSE\),""""\)\)$",
        RegexOptions.CultureInvariant);

    private static readonly Regex ViejaF = new(
        @"^=IF\(LEN\(B(\d+)\)=0,0,IF\(ISNUMBER\(E\1\),E\1,IF\(H\1=""TINACO"",IF\(N\(K\1\)>0,N\(I\1\)\*N\(J\1\)/K\1,0\)," +
        @"IF\(H\1=""CARGA FIJA"",N\(IFERROR\(VLOOKUP\(B\1,MATERIALES!\$B\$5:\$E\$84,4,FALSE\),0\)\),N\(C\1\)\*N\(D\1\)\)\)\)\)$",
        RegexOptions.CultureInvariant);

    /// <summary>La de Tipo (H) con la base: MATERIALES, luego tus materiales, luego la NTC; si no está, ESPESOR.</summary>
    public static string FormulaDeTipo(int r) =>
        $"IF(LEN(B{r})=0,\"\",IFERROR(VLOOKUP(B{r},MATERIALES!$B$5:$E$84,2,FALSE),IFERROR(VLOOKUP(B{r},BaseTuya,9,FALSE)," +
        $"IFERROR(VLOOKUP(B{r},BaseNTC,9,FALSE),\"ESPESOR\"))))";

    /// <summary>La de Peso vol. (D) con la base.</summary>
    public static string FormulaDePeso(int r) =>
        $"IF(OR(LEN(B{r})=0,H{r}=\"CARGA FIJA\",H{r}=\"TINACO\"),\"\",IFERROR(VLOOKUP(B{r},MATERIALES!$B$5:$E$84,3,FALSE)," +
        $"IFERROR(VLOOKUP(B{r},BaseTuya,10,FALSE),IFERROR(VLOOKUP(B{r},BaseNTC,10,FALSE),\"\"))))";

    /// <summary>La de Carga (F) con la base.</summary>
    public static string FormulaDeCarga(int r) =>
        $"IF(LEN(B{r})=0,0,IF(ISNUMBER(E{r}),E{r},IF(H{r}=\"TINACO\",IF(N(K{r})>0,N(I{r})*N(J{r})/K{r},0)," +
        $"IF(H{r}=\"CARGA FIJA\",N(IFERROR(VLOOKUP(B{r},MATERIALES!$B$5:$E$84,4,FALSE),IFERROR(VLOOKUP(B{r},BaseTuya,11,FALSE)," +
        $"IFERROR(VLOOKUP(B{r},BaseNTC,11,FALSE),0)))),N(C{r})*N(D{r})))))";

    /// <summary>
    /// Las fórmulas de Peso vol., Carga y Tipo de ANALISIS que son las de antes (las que escriben las macros al
    /// limpiar un bloque) pasan a las de la base. Las demás (y lo escrito a mano) se quedan. Devuelve cuántas cambió.
    /// </summary>
    public static int PonerAlDiaFormulas(LibroCalculo libro)
    {
        if (!EsLibroDeCargas(libro) || libro.Hoja(Analisis) is not { } h)
        {
            return 0;
        }

        var cambiadas = 0;

        foreach (var (f, c) in libro.CeldasConAlgo(h).Where(x => x.Columna is 4 or 6 or 8).ToList())
        {
            if (libro.TextoDeFormula(h, f, c) is not { } t)
            {
                continue;
            }

            var (vieja, nueva) = c switch
            {
                4 => (ViejaD, (Func<int, string>)FormulaDePeso),
                6 => (ViejaF, FormulaDeCarga),
                _ => (ViejaH, FormulaDeTipo),
            };

            if (vieja.Match(t) is { Success: true } m && m.Groups[1].Value == f.ToString(CultureInfo.InvariantCulture)
                && libro.PonerFormulaDesdeMacro(h, f, c, nueva(f)) is null)
            {
                cambiadas++;
            }
        }

        return cambiadas;
    }

    /// <summary>Lo que llama MacrosDelLibro al terminar una macro: si es el libro de cargas, sus fórmulas al día.</summary>
    internal static void AlTerminarMacro(LibroCalculo libro)
    {
        if (libro.Hoja(Hoja) is not null)
        {
            PonerAlDiaFormulas(libro);
        }
    }
}

/// <summary>
/// Tus materiales, de un proyecto a otro: LocalApplicationData\CadLink\materiales-cargas.json. Lo que tiene:
/// los materiales (nombre, unidad, mínimo, máximo, por cada x cm, grupo, subgrupo y nota) y los nombres que
/// borraste desde CadLink (para que un libro que todavía los tiene no los vuelva a meter).
/// </summary>
public sealed class ArchivoDeMateriales
{
    public const string NombreDeArchivo = "materiales-cargas.json";

    private readonly List<MaterialDeBase> _materiales = new();
    private readonly SortedSet<string> _borrados = new(StringComparer.Ordinal);

    private ArchivoDeMateriales(string ruta) => Ruta = ruta;

    /// <summary>%LOCALAPPDATA%\CadLink\materiales-cargas.json, la carpeta de preferencias.json.</summary>
    public static string RutaPorOmision() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CadLink", NombreDeArchivo);

    public string Ruta { get; }

    public IReadOnlyList<MaterialDeBase> Materiales => _materiales;

    /// <summary>Los nombres borrados (en mayúsculas: la clave).</summary>
    public IReadOnlyCollection<string> Borrados => _borrados;

    /// <summary>Lo que salió mal al leer o guardar (null si nada).</summary>
    public string? Error { get; private set; }

    public bool Tiene(string nombre) => Buscar(nombre) is not null;

    public MaterialDeBase? Buscar(string nombre) => _materiales.FirstOrDefault(m => MaterialDeBase.Clave(m.Nombre) == MaterialDeBase.Clave(nombre));

    public bool Borrado(string nombre) => _borrados.Contains(MaterialDeBase.Clave(nombre));

    /// <summary>Agrega o cambia (por su nombre) y deja de estar borrado.</summary>
    public void Poner(MaterialDeBase m)
    {
        var i = _materiales.FindIndex(x => MaterialDeBase.Clave(x.Nombre) == MaterialDeBase.Clave(m.Nombre));

        if (i >= 0)
        {
            _materiales[i] = m;
        }
        else
        {
            _materiales.Add(m);
        }

        _borrados.Remove(MaterialDeBase.Clave(m.Nombre));
    }

    /// <summary>Lo quita y lo anota como borrado. True si cambió algo.</summary>
    public bool Quitar(string nombre)
    {
        var quitados = _materiales.RemoveAll(x => MaterialDeBase.Clave(x.Nombre) == MaterialDeBase.Clave(nombre));
        return _borrados.Add(MaterialDeBase.Clave(nombre)) || quitados > 0;
    }

    private static readonly JsonSerializerOptions Opciones = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private sealed class Contenido
    {
        [JsonPropertyName("version")]
        public int Version { get; set; } = 1;

        [JsonPropertyName("nota")]
        public string? Nota { get; set; }

        [JsonPropertyName("materiales")]
        public List<Renglon>? Materiales { get; set; }

        [JsonPropertyName("borrados")]
        public List<string>? Borrados { get; set; }
    }

    private sealed class Renglon
    {
        [JsonPropertyName("nombre")]
        public string? Nombre { get; set; }

        [JsonPropertyName("unidad")]
        public string? Unidad { get; set; }

        [JsonPropertyName("minimo")]
        public double? Minimo { get; set; }

        [JsonPropertyName("maximo")]
        public double? Maximo { get; set; }

        [JsonPropertyName("porCadaCm")]
        public double? PorCadaCm { get; set; }

        [JsonPropertyName("grupo")]
        public string? Grupo { get; set; }

        [JsonPropertyName("subgrupo")]
        public string? Subgrupo { get; set; }

        [JsonPropertyName("nota")]
        public string? Nota { get; set; }
    }

    /// <summary>
    /// Lee tu archivo (vacío si no hay). Si no se entiende, se aparta como «.dañado» (no se pierde) y se empieza
    /// vacío: así no se escribe encima.
    /// </summary>
    public static ArchivoDeMateriales Leer(string? ruta = null)
    {
        var a = new ArchivoDeMateriales(ruta ?? RutaPorOmision());

        try
        {
            if (!File.Exists(a.Ruta))
            {
                return a;
            }

            var c = JsonSerializer.Deserialize<Contenido>(File.ReadAllText(a.Ruta), Opciones);

            foreach (var r in c?.Materiales ?? new List<Renglon>())
            {
                if (!string.IsNullOrWhiteSpace(r.Nombre))
                {
                    a.Poner(new MaterialDeBase(r.Nombre.Trim(), r.Unidad ?? string.Empty, r.Minimo, r.Maximo, r.PorCadaCm, r.Grupo ?? string.Empty,
                        r.Subgrupo ?? string.Empty, r.Nota ?? string.Empty));
                }
            }

            foreach (var b in c?.Borrados ?? new List<string>())
            {
                if (!string.IsNullOrWhiteSpace(b) && !a.Tiene(b))
                {
                    a._borrados.Add(MaterialDeBase.Clave(b));
                }
            }
        }
        catch (JsonException ex)
        {
            a.Error = "no se entendió tu base de materiales (" + ex.Message + "); se apartó como «" + NombreDeArchivo + ".dañado» y se empezó vacía";

            try
            {
                File.Move(a.Ruta, a.Ruta + ".dañado", overwrite: true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                a.Error += " (no se pudo apartar: " + e.Message + ")";
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            a.Error = "no se pudo leer tu base de materiales: " + ex.Message;
        }

        return a;
    }

    /// <summary>Guarda (primero a un temporal, para no dejar uno a medias). False si no se pudo (ver Error).</summary>
    public bool Guardar()
    {
        try
        {
            if (Path.GetDirectoryName(Ruta) is { Length: > 0 } carpeta)
            {
                Directory.CreateDirectory(carpeta);
            }

            var c = new Contenido
            {
                Nota = "Tus materiales de la hoja BASE DE MATERIALES del libro de cargas: CadLink los pone en tus libros de cargas siguientes.",
                Materiales = _materiales.Select(m => new Renglon
                {
                    Nombre = m.Nombre,
                    Unidad = m.EnToneladas ? "t/m³" : m.EnKilos ? "kg/m²" : m.Unidad,
                    Minimo = m.Minimo,
                    Maximo = m.Maximo,
                    PorCadaCm = m.PorCadaCm is > 0 ? m.PorCadaCm : null,
                    Grupo = m.Grupo.Length > 0 ? m.Grupo : null,
                    Subgrupo = m.Subgrupo.Length > 0 ? m.Subgrupo : null,
                    Nota = m.Nota.Length > 0 ? m.Nota : null,
                }).ToList(),
                Borrados = _borrados.ToList(),
            };
            var tmp = Ruta + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(c, Opciones), new System.Text.UTF8Encoding(false));
            File.Move(tmp, Ruta, overwrite: true);
            Error = null;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or NotSupportedException)
        {
            Error = ex.Message;
            return false;
        }
    }
}
