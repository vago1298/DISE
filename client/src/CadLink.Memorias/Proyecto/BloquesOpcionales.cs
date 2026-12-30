using System.Globalization;
using System.Text.RegularExpressions;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Proyecto;

// ============================================================================
//  LOS BLOQUES DE UNA HOJA QUE NO SE OCUPAN NO SALEN EN LA MEMORIA
//
//  El usuario: «la parte de reforzamiento se debe ocultar si no se ocupa, para que no salga en la
//  memoria de calculo y cuando se agregue al Word; esto va para todo». Varias hojas traen bloques que
//  solo aplican con una opcion: el reforzamiento con placas de la trabe (¿Refuerza? = SI), los tornillos
//  de una conexion atornillada, la soldadura de una soldada, el cruce empalmado de un contraventeo en X,
//  la estabilidad a torsion del cimiento de lindero... Con la otra opcion la hoja los sigue calculando
//  (sus revisiones dicen «-» o «N/A»), pero en la memoria son paginas que no dicen nada.
//
//  Cada bloque se busca por su TEXTO (el titulo del bloque y, si hace falta, el renglon donde ya empieza
//  otra cosa), no por su renglon: asi sigue sirviendo si el libro cambia. Si no se encuentra su titulo,
//  su final o la celda de la opcion, el bloque sale como siempre: nunca se esconde de mas.
//
//  Donde termina: en el renglon antes de «Hasta» si se da; si no, antes del siguiente titulo de su
//  columna del mismo tipo o de mas arriba (un «6. TORNILLOS…» numerado termina en el siguiente
//  numerado; un «Datos de la union atornillada…:» en el siguiente que acaba en dos puntos o en el
//  siguiente numerado; un titulo en mayusculas, en el siguiente en mayusculas o al final de la hoja).
//
//  «Columnas»: el bloque solo ocupa esas columnas (el reforzamiento esta en la mitad derecha de TRABE,
//  junto a las deflexiones): esas celdas van en blanco y no se quitan renglones enteros.
//
//  Las macros y los libros no se tocan: esto solo decide que sale en la memoria (vista previa, imagen
//  de Excel y Word). En la hoja como app y en Excel todo sigue a la vista.
// ============================================================================

/// <summary>
/// Un bloque de una hoja que solo sale en la memoria si se cumple su condicion.
/// </summary>
/// <param name="Libro">El libro de la empresa (para la documentacion; el bloque se reconoce por su hoja y su titulo).</param>
/// <param name="Hoja">La hoja; con «*» al final, todas las que empiezan asi («PLACA GUSSET*»).</param>
/// <param name="Desde">El texto con que empieza el renglon del titulo del bloque.</param>
/// <param name="SoloSi">«C53=ATORNILLADA», «C101&lt;&gt;NINGUNA», «'HOJA'!C5=SI» o con un nombre del libro: el bloque sale solo si se cumple.</param>
/// <param name="Hasta">El texto con que empieza el primer renglon que ya no es del bloque (null = el siguiente titulo).</param>
/// <param name="Columnas">«T:AL»: el bloque solo ocupa esas columnas (null = todo el renglon).</param>
public sealed record BloqueOpcional(string Libro, string Hoja, string Desde, string SoloSi, string? Hasta = null, string? Columnas = null);

public static class BloquesOpcionales
{
    public static readonly IReadOnlyList<BloqueOpcional> Registrados = new[]
    {
        // TRABES: el reforzamiento con placas de acero de una trabe existente, a la derecha de las deflexiones.
        new BloqueOpcional("TRABES DE CONCRETO - NTC 2023 - CORREGIDO.xlsm", "TRABE", "REFORZAMIENTO CON PLACAS DE ACERO", "X136=SI", Columnas: "T:AL"),

        // Cimiento de piedra: la estabilidad a torsion es del de lindero (9.4.2 y 9.4.3).
        new BloqueOpcional("CIMIENTO DE PIEDRA - NTC 2023.xlsx", "CIMIENTO DE PIEDRA", "7. CIMIENTO DE LINDERO", "C16=LINDERO"),

        // Conexion a cortante: atornillada o soldada (C53), y el despatinado (C40).
        new BloqueOpcional("Conexiones de Acero.xlsm", "CONEXION CORTANTE", "Profundidad del despatinado", "C40=SI", Hasta: "5. PLACA Y UNIÓN"),
        new BloqueOpcional("Conexiones de Acero.xlsm", "CONEXION CORTANTE", "Datos de la unión atornillada", "C53=ATORNILLADA"),
        new BloqueOpcional("Conexiones de Acero.xlsm", "CONEXION CORTANTE", "Datos de la unión soldada", "C53=SOLDADA", Hasta: "Posición del borde superior de la placa"),
        new BloqueOpcional("Conexiones de Acero.xlsm", "CONEXION CORTANTE", "Revisión: Distancia a ≤ 9 cm", "C53=ATORNILLADA", Hasta: "6. TORNILLOS"),
        new BloqueOpcional("Conexiones de Acero.xlsm", "CONEXION CORTANTE", "6. TORNILLOS (UNIÓN ATORNILLADA)", "C53=ATORNILLADA"),
        new BloqueOpcional("Conexiones de Acero.xlsm", "CONEXION CORTANTE", "6B. SOLDADURA PLACA–ALMA DE LA VIGA SOPORTADA", "C53=SOLDADA"),
        new BloqueOpcional("Conexiones de Acero.xlsm", "CONEXION CORTANTE", "Módulo plástico neto en la línea de tornillos", "C53=ATORNILLADA", Hasta: "Revisión: La placa no es más delgada"),
        new BloqueOpcional("Conexiones de Acero.xlsm", "CONEXION CORTANTE", "Flexión del extremo despatinado", "C40=SI"),

        // Conexion RBS: el alma atornillada (C121).
        new BloqueOpcional("Conexiones de Acero.xlsm", "CONEXION RBS", "Alma atornillada", "C121=ATORNILLADA"),

        // Placa extrema: el atiesador de la placa (C19).
        new BloqueOpcional("Conexiones de Acero.xlsm", "CONEXION PLACA EXTREMO", "10. ATIESADOR DE LA PLACA", "C19=SI"),

        // Atiesadores: los intermedios (C42) y los de apoyo o bajo carga concentrada (C114).
        new BloqueOpcional("Conexiones de Acero.xlsm", "ATIESADORES", "4. ATIESADORES TRANSVERSALES INTERMEDIOS", "C42=SI"),
        new BloqueOpcional("Conexiones de Acero.xlsm", "ATIESADORES", "6. ATIESADORES DE APOYO", "C114=SI"),

        // Momento viga-viga soldada: la continuidad sobre trabe (C10), el cruce directo (C11) y los patines a penetracion (C69).
        new BloqueOpcional("Conexiones de Acero.xlsm", "MOMENTO VIGA-VIGA SOLDADA", "3. TRABE QUE RECIBE (CONTINUIDAD)", "C10=SI"),
        new BloqueOpcional("Conexiones de Acero.xlsm", "MOMENTO VIGA-VIGA SOLDADA", "Patines a penetración completa (EMPALME)", "C69=SI"),
        new BloqueOpcional("Conexiones de Acero.xlsm", "MOMENTO VIGA-VIGA SOLDADA", "Patín inferior en CONTINUIDAD", "C10=SI"),
        new BloqueOpcional("Conexiones de Acero.xlsm", "MOMENTO VIGA-VIGA SOLDADA", "CONTINUIDAD: placa de cortante soldada", "C10=SI"),
        new BloqueOpcional("Conexiones de Acero.xlsm", "MOMENTO VIGA-VIGA SOLDADA", "8. CRUCE DIRECTO SIN PLACAS", "C11=SI"),

        // Union viga-columna: los limites de la conexion precalificada y las relaciones ancho/grueso son del diseño
        // por capacidad sismico (C9), las placas de patin van atornilladas o soldadas (C68) y la placa de corte (C241).
        new BloqueOpcional("Conexiones de Acero.xlsm", "UNION VIGA-COLUMNA", "6. LÍMITES DE LA CONEXIÓN PRECALIFICADA", "C9=SI"),
        new BloqueOpcional("Conexiones de Acero.xlsm", "UNION VIGA-COLUMNA", "7. RELACIONES ANCHO/GRUESO", "C9=SI"),
        new BloqueOpcional("Conexiones de Acero.xlsm", "UNION VIGA-COLUMNA", "Placas atornilladas (2 líneas", "C68=SI"),
        new BloqueOpcional("Conexiones de Acero.xlsm", "UNION VIGA-COLUMNA", "Placas soldadas (filete", "C68=NO"),
        new BloqueOpcional("Conexiones de Acero.xlsm", "UNION VIGA-COLUMNA", "9. TORNILLOS PLACA–PATÍN DE LA VIGA", "C68=SI"),
        new BloqueOpcional("Conexiones de Acero.xlsm", "UNION VIGA-COLUMNA", "10. SOLDADURA PLACA–PATÍN DE LA VIGA", "C68=NO"),
        new BloqueOpcional("Conexiones de Acero.xlsm", "UNION VIGA-COLUMNA", "Placa de corte atornillada", "C241=ATORNILLADA"),
        new BloqueOpcional("Conexiones de Acero.xlsm", "UNION VIGA-COLUMNA", "Placa de corte soldada al alma", "C241=SOLDADA"),
        new BloqueOpcional("Conexiones de Acero.xlsm", "UNION VIGA-COLUMNA", "Filetes placa de corte–alma de la viga", "C241=SOLDADA"),

        // Contraventeo en X: el cruce empalmado (C10), los separadores de angulos dobles (C22) y la viga intermedia de dos niveles (C8).
        new BloqueOpcional("Conexiones de Acero.xlsm", "CONTRAVENTEO X", "7. CRUCE EMPALMADO", "C10=EMPALMADA"),
        new BloqueOpcional("Conexiones de Acero.xlsm", "CONTRAVENTEO X", "9. SEPARADORES DE ÁNGULOS DOBLES", "C22=LD"),
        new BloqueOpcional("Conexiones de Acero.xlsm", "CONTRAVENTEO X", "10. VIGA INTERMEDIA", "C8=2 NIVELES"),

        // Placas gusset: diagonal soldada o atornillada (C17 «¿Conexión soldada?»).
        new BloqueOpcional("Conexiones de Acero.xlsm", "PLACA GUSSET*", "2. CONEXIÓN SOLDADA DE LA DIAGONAL", "C17=SI"),
        new BloqueOpcional("Conexiones de Acero.xlsm", "PLACA GUSSET*", "3. CONEXIÓN ATORNILLADA DE LA DIAGONAL", "C17=NO"),
        new BloqueOpcional("Conexiones de Acero.xlsm", "PLACA GUSSET*", "9. SOLDADURA DIAGONAL–PLACA", "C17=SI"),
        new BloqueOpcional("Conexiones de Acero.xlsm", "PLACA GUSSET*", "10. TORNILLOS DIAGONAL–PLACA", "C17=NO"),

        // Placa base: el mecanismo para el cortante (C144: FRICCION, LLAVE o ANCLAS).
        new BloqueOpcional("Conexiones de Acero.xlsm", "PLACA BASE", "Coeficiente de fricción", "C144=FRICCION", Hasta: "Llave de cortante"),
        new BloqueOpcional("Conexiones de Acero.xlsm", "PLACA BASE", "Llave de cortante", "C144=LLAVE"),
        new BloqueOpcional("Conexiones de Acero.xlsm", "PLACA BASE", "Cortante en las anclas", "C144=ANCLAS", Hasta: "Menor resistencia en cortante de las anclas"),

        // Vibraciones: las actividades ritmicas, si hay (C101).
        new BloqueOpcional("Conexiones de Acero.xlsm", "VIBRACIONES", "7. ACTIVIDADES RÍTMICAS", "C101<>NINGUNA"),
    };

    private static readonly Regex Numerado = new(@"^\d+[A-Z]?\.\s", RegexOptions.CultureInvariant);

    /// <summary>
    /// Las zonas de la hoja que no salen en la memoria con los datos de ahora: los bloques de la lista cuya
    /// condicion no se cumple. «valor» da lo que dice una celda (hoja, renglon, columna): los valores de
    /// Excel en vivo si el libro esta abierto, o los del libro.
    /// </summary>
    public static List<RangoCeldas> QueNoSalen(LibroConFormato libro, HojaConFormato hoja, Func<string, int, int, object?> valor)
    {
        ArgumentNullException.ThrowIfNull(libro);
        ArgumentNullException.ThrowIfNull(hoja);
        ArgumentNullException.ThrowIfNull(valor);
        var res = new List<RangoCeldas>();
        var nombre = hoja.Nombre.Trim();

        foreach (var b in Registrados)
        {
            var esa = b.Hoja.EndsWith('*')
                ? nombre.StartsWith(b.Hoja[..^1].Trim(), StringComparison.OrdinalIgnoreCase)
                : string.Equals(nombre, b.Hoja.Trim(), StringComparison.OrdinalIgnoreCase);

            if (!esa || Cumple(libro, hoja, b.SoloSi, valor) is not false || Zona(hoja, b) is not { } zona)
            {
                continue;
            }

            res.Add(zona);
        }

        return res;
    }

    /// <summary>
    /// ¿Se cumple «C53=ATORNILLADA» (o «&lt;&gt;»)? Null si no se entiende o la celda no existe: entonces el bloque
    /// sale. Sin distinguir mayusculas ni los espacios de las orillas.
    /// </summary>
    public static bool? Cumple(LibroConFormato libro, HojaConFormato hoja, string condicion, Func<string, int, int, object?> valor)
    {
        var distinto = condicion.Contains("<>", StringComparison.Ordinal);
        var partes = condicion.Split(distinto ? "<>" : "=", 2);

        if (partes.Length != 2)
        {
            return null;
        }

        var izq = partes[0].Trim();
        var esperado = partes[1].Trim().Trim('"');
        string nombreHoja;
        var f = 0;
        var c = 0;

        if (libro.Nombres.TryGetValue(izq, out var definido))
        {
            nombreHoja = definido.Hoja;
            f = definido.Rango.Fila1;
            c = definido.Rango.Columna1;
        }
        else
        {
            var excl = izq.LastIndexOf('!');
            nombreHoja = excl > 0 ? izq[..excl].Trim().Trim('\'') : hoja.Nombre;

            if (!LibroConFormato.Referencia(izq[(excl + 1)..].Replace("$", string.Empty), out f, out c))
            {
                return null;
            }
        }

        if (libro.Hoja(nombreHoja) is not { } h)
        {
            return null;
        }

        var v = valor(h.Nombre, f, c);
        var actual = v is null ? string.Empty : Convert.ToString(v, CultureInfo.InvariantCulture)?.Trim() ?? string.Empty;
        var igual = string.Equals(actual, esperado, StringComparison.OrdinalIgnoreCase);
        return distinto ? !igual : igual;
    }

    /// <summary>Las celdas del bloque en la hoja, o null si no se encuentra su titulo, su final o sus columnas.</summary>
    public static RangoCeldas? Zona(HojaConFormato hoja, BloqueOpcional b)
    {
        ArgumentNullException.ThrowIfNull(hoja);
        ArgumentNullException.ThrowIfNull(b);

        // Los textos de la hoja (no formulas), por columna y renglon.
        var textos = hoja.Celdas.Where(kv => !kv.Value.EsFormula && kv.Value.Valor is string { Length: > 0 })
            .Select(kv => (kv.Key.Fila, kv.Key.Columna, Texto: ((string)kv.Value.Valor!).Trim()))
            .OrderBy(x => x.Fila).ThenBy(x => x.Columna).ToList();
        var titulo = textos.FirstOrDefault(x => x.Texto.StartsWith(b.Desde, StringComparison.OrdinalIgnoreCase));

        if (titulo.Texto is null)
        {
            return null;
        }

        var (f0, c0) = (titulo.Fila, titulo.Columna);
        var abajo = textos.Where(x => x.Columna == c0 && x.Fila > f0).ToList();
        var ultima = hoja.Celdas.Keys.Where(k => k.Fila >= f0).Select(k => k.Fila).DefaultIfEmpty(f0).Max();
        int fin;

        if (b.Hasta is { Length: > 0 } hasta)
        {
            var sig = abajo.FirstOrDefault(x => x.Texto.StartsWith(hasta, StringComparison.OrdinalIgnoreCase));

            if (sig.Texto is null)
            {
                return null;
            }

            fin = sig.Fila - 1;
        }
        else
        {
            var t = titulo.Texto;
            Func<string, bool> esTitulo = Numerado.IsMatch(t)
                ? x => Numerado.IsMatch(x)
                : t.EndsWith(':')
                    ? x => Numerado.IsMatch(x) || x.EndsWith(':')
                    : x => EnMayusculas(x);
            var sig = abajo.FirstOrDefault(x => esTitulo(x.Texto));
            fin = sig.Texto is null ? ultima : sig.Fila - 1;
        }

        if (fin < f0)
        {
            return null;
        }

        if (b.Columnas is not { Length: > 0 } cols)
        {
            return new RangoCeldas(f0, 1, fin, 16384);
        }

        var dos = cols.Split(':');
        var ca = 0;
        var cb = 0;

        if (dos.Length != 2 || !LibroConFormato.Referencia(dos[0].Trim() + "1", out _, out ca) || !LibroConFormato.Referencia(dos[1].Trim() + "1", out _, out cb))
        {
            return null;
        }

        return new RangoCeldas(f0, Math.Min(ca, cb), fin, Math.Max(ca, cb));
    }

    /// <summary>Un titulo en mayusculas («REVISION POR TORSION (5.8 y 6.3.5.5)»): ocho letras o mas y casi todas mayusculas, sin «=».</summary>
    private static bool EnMayusculas(string t)
    {
        if (t.Contains('=', StringComparison.Ordinal))
        {
            return false;
        }

        var letras = t.Where(char.IsLetter).ToList();
        return letras.Count >= 8 && letras.Count(char.IsUpper) >= 0.8 * letras.Count;
    }
}
