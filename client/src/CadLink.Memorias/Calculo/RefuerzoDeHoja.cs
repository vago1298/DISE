using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Calculo;

// ============================================================================
//  EL REFUERZO DEL MURO DENTRO DE LA HOJA (EL DIBUJO DE LAS VARILLAS Y DE LA MALLA)
//
//  La vista de la hoja dibuja, junto a los datos que lo mueven, como va armado el muro, con el estilo
//  de STRUCTURAL DESIGN (Salida/DibujoDeRefuerzo y Salida/RefuerzoHtml). Aqui se reconoce el libro, se
//  leen sus datos y se dice donde va el dibujo. Dos libros lo traen:
//
//  1) «Rev. Muros.Mampo» (muros de carga de mamposteria confinada). Se reconoce por su hoja DATOS: el
//     renglon «Refuerzo horizontal que sale en la memoria» con su lista MALLA ELECTROSOLDADA /
//     VARILLAS EN JUNTAS / AMBOS (E69). Ese dato decide que se dibuja: el muro con varillas en las
//     juntas (NTC-Mamposteria 6.5.3), con malla electrosoldada y su aplanado de mortero (6.5.4), o los
//     dos. El dibujo es el del MURO TIPICO de un nivel: el muro con las medidas por omision de DATOS
//     (espesor, castillo bc × hc con sus barras y estribos), la altura libre del nivel (DATOS POR
//     NIVEL), la junta hj, y el refuerzo de la hoja CS de ese nivel (renglones 7 y 8: la malla, sus
//     caras y su fluencia; la varilla, cuantas van por junta, cada cuantas hiladas, la altura de la
//     hilada y su fluencia), que es el que la hoja usa para todos sus muros. El largo del tablero es el
//     mayor que permite la norma entre castillos (1.5 H y 4 m, 6.2.1.1.a): un detalle tipico, no un muro
//     de la tabla. Va en DATOS debajo de E69 (con el refuerzo de la primera hoja CS, la de planta baja)
//     y en cada hoja CS debajo de sus renglones 7 y 8 (con el suyo); en la CS dice ademas que muros del
//     nivel necesitan refuerzo horizontal.
//
//     Las celdas se encuentran por sus rotulos, no por su direccion: en DATOS, el texto de la columna
//     B («Espesor de muro t», «Castillo: bc»...) y el valor en la columna del encabezado «VALOR»; en
//     la CS, los encabezados de su renglon 5 dicen en que renglon va cada dato («MALLA ▼ (fila 7) ·
//     ÁREA cm²/m (fila 8)»). Si un rotulo no esta, va el valor por omision de la norma o del libro y se
//     dice en una nota.
//
//  2) «MUROS DE CONCRETO ARMADO - NTC 2023» (los nombres mc_ del libro). Se dibuja la seccion en planta
//     con sus elementos de borde (barras, estribos encadenados y grapas, el mismo arreglo que revisa la
//     hoja: ArregloDeBorde), la malla vertical y horizontal en una o dos capas, el detalle de un borde,
//     y el alzado del muro en su entrepiso. Las varillas salen de las de la hoja (_ARMADO, mc_bx, mc_by
//     y mc_bd). Va en MURO, al final de «4. ELEMENTOS DE BORDE», el ultimo apartado de los datos del
//     armado. El libro no tiene malla electrosoldada y no se le agrega: se dibuja lo que trae.
//
//  Todo sale de lo que calcula CadLink (o de Excel, «vivos», en la hoja que se ve, con el libro
//  abierto en Excel), asi que el dibujo cambia al escribir un dato. Un dato que no se entiende no
//  tumba la vista: se dice en una nota y se dibuja con el valor por omision. Nunca sale una excepcion.
//
//  Escrito desde cero para CadLink (el estilo del dibujo es el de STRUCTURAL DESIGN: ver
//  Salida/DibujoDeRefuerzo).
// ============================================================================

/// <summary>Que refuerzo horizontal se dibuja en el muro de mamposteria (DATOS E69 de Rev. Muros).</summary>
public enum RefuerzoHorizontalDeMuro
{
    /// <summary>Malla electrosoldada recubierta de mortero (NTC-Mamposteria 6.5.4).</summary>
    Malla,

    /// <summary>Varillas en las juntas de mortero (6.5.3).</summary>
    VarillasEnJuntas,

    /// <summary>Las dos: un dibujo de cada una.</summary>
    Ambos,
}

/// <summary>
/// El muro tipico de mamposteria confinada de un nivel con su refuerzo horizontal (Rev. Muros): medidas
/// en cm, esfuerzos en kg/cm². Ver RefuerzoDeHoja.
/// </summary>
public sealed record MuroDeMamposteriaTipico
{
    /// <summary>«PLANTA BAJA», «NIVEL 1»…</summary>
    public string Nivel { get; init; } = "PLANTA BAJA";

    /// <summary>La hoja CS de donde sale el refuerzo («CS-PB»).</summary>
    public string HojaDelRefuerzo { get; init; } = string.Empty;

    /// <summary>El primer nivel: abajo va la dala de desplante.</summary>
    public bool PlantaBaja { get; init; } = true;

    /// <summary>Hay un nivel arriba: el muro sigue, cortado, sobre la dala.</summary>
    public bool HayNivelArriba { get; init; }

    /// <summary>Altura libre de la mamposteria, H.</summary>
    public double H { get; init; } = 280;

    /// <summary>Espesor del muro, t.</summary>
    public double Espesor { get; init; } = 15;

    /// <summary>Largo del tablero entre castillos (libre): el mayor que permite 6.2.1.1.a.</summary>
    public double Longitud { get; init; } = 385;

    /// <summary>Castillo: perpendicular al muro, bc, y paralela, hc.</summary>
    public double Bc { get; init; } = 15;

    public double Hc { get; init; } = 15;

    public int BarrasCastillo { get; init; } = 4;

    /// <summary>«#3».</summary>
    public string BarraCastillo { get; init; } = "#3";

    public double DbCastillo { get; init; } = 0.95;

    public string EstriboCastillo { get; init; } = "#2";

    public double DbEstribo { get; init; } = 0.64;

    public double SEstribo { get; init; } = 20;

    /// <summary>f'c de castillos y dalas.</summary>
    public double Fc { get; init; } = 200;

    public double Fy { get; init; } = 4200;

    public double FyEstribo { get; init; } = 2100;

    /// <summary>
    /// Espesor de la junta de mortero, hj. La de omisión es la del libro (DATOS E22): 1.2 cm, la que deja 10.2.4.1.2 si la junta
    /// lleva refuerzo horizontal (el usuario, ronda 7), para que quepa la #2.5 (Ø ≤ 0.75 hj, 4.2.2.2.1).
    /// </summary>
    public double Junta { get; init; } = 1.2;

    /// <summary>Altura de la hilada (pieza y junta).</summary>
    public double Hilada { get; init; } = 7;

    /// <summary>«TABIQUE».</summary>
    public string Material { get; init; } = "TABIQUE";

    /// <summary>La pieza es hueca (MATERIALES).</summary>
    public bool PiezaHueca { get; init; }

    // ---- las varillas en las juntas (6.5.3)

    /// <summary>
    /// «2.5» (el número de la varilla, sin «#»). La de omisión es la del libro, la más chica de su lista: el #2 es solo
    /// para estribos (el usuario, ronda 6), y si la hoja lo trae se dibuja con una nota NO CUMPLE.
    /// </summary>
    public string Varilla { get; init; } = "2.5";

    public double DbVarilla { get; init; } = 0.79;

    public int VarillasPorJunta { get; init; } = 1;

    /// <summary>Cada cuantas hiladas va una junta con varillas.</summary>
    public int Hiladas { get; init; } = 3;

    /// <summary>
    /// fyh de las varillas en las juntas. La de omisión es la del libro (CS BD7, una lista de las dos que pidió el usuario en la
    /// ronda 7): 4 200, de la varilla corrugada de grado 42; la otra es 6 000, la del alambre laminado en frío (el máximo de 6.5.3.1.3).
    /// </summary>
    public double FyVarillas { get; init; } = 4200;

    /// <summary>La separacion sh = hiladas × altura de la hilada.</summary>
    public double SeparacionVarillas => Hiladas * Hilada;

    // ---- la malla electrosoldada (6.5.4)

    /// <summary>«6X6-8/8».</summary>
    public string Malla { get; init; } = "6X6-8/8";

    /// <summary>Diametro del alambre, cm.</summary>
    public double DbAlambre { get; init; } = 0.411;

    /// <summary>Separacion de los alambres (6 pulgadas en las 6x6), cm.</summary>
    public double SeparacionMalla { get; init; } = 15.24;

    /// <summary>Area por cara y por metro, cm²/m.</summary>
    public double AreaMalla { get; init; } = 0.87;

    /// <summary>Caras con malla (1 o 2).</summary>
    public int Caras { get; init; } = 1;

    public double FyMalla { get; init; } = 5000;

    /// <summary>Los calibres de los alambres de las dos direcciones son iguales (6.5.4.1.2).</summary>
    public bool MallaPareja { get; init; } = true;

    /// <summary>El aplanado que cubre la malla: el minimo de 6.5.4.1.5, cm.</summary>
    public double Aplanado { get; init; } = 1.5;
}

/// <summary>Una varilla de la seccion del muro de concreto armado (cm, desde la esquina de abajo a la izquierda).</summary>
/// <param name="X">A lo largo del muro.</param>
/// <param name="Y">A traves del espesor.</param>
/// <param name="Db">Diametro.</param>
/// <param name="DeBorde">Es de un elemento de borde (si no, de la malla vertical).</param>
public sealed record VarillaDeMuro(double X, double Y, double Db, bool DeBorde);

/// <summary>El muro de concreto armado del libro «MUROS DE CONCRETO ARMADO» (cm, kg/cm²). Ver RefuerzoDeHoja.</summary>
public sealed record MuroDeConcretoArmado
{
    public double Lw { get; init; } = 400;

    public double Espesor { get; init; } = 25;

    /// <summary>Altura libre del entrepiso, H.</summary>
    public double H { get; init; } = 270;

    /// <summary>Hay mas muro arriba del entrepiso (Hm mayor que H): sigue, cortado.</summary>
    public bool SigueArriba { get; init; } = true;

    /// <summary>Recubrimiento libre a la barra mas exterior.</summary>
    public double Recubrimiento { get; init; } = 3;

    public double Fc { get; init; } = 250;

    public double Fy { get; init; } = 4200;

    public string Vertical { get; init; } = "#4";

    public double DbVertical { get; init; } = 1.27;

    public double Sv { get; init; } = 20;

    public string Horizontal { get; init; } = "#4";

    public double DbHorizontal { get; init; } = 1.27;

    public double Sh { get; init; } = 20;

    /// <summary>Capas de la malla (1 o 2).</summary>
    public int Capas { get; init; } = 2;

    /// <summary>Las horizontales terminan con doblez estandar.</summary>
    public bool Gancho { get; init; } = true;

    /// <summary>Grapas en las verticales del alma, y su separacion vertical.</summary>
    public bool GrapasAlma { get; init; }

    public double SGrapas { get; init; } = 30;

    public bool Bordes { get; init; } = true;

    /// <summary>Longitud de cada elemento de borde desde la orilla, Lb.</summary>
    public double Lb { get; init; } = 50;

    public string BarraBorde { get; init; } = "#6";

    public double DbBorde { get; init; } = 1.905;

    /// <summary>Barras del borde a lo largo del muro (columnas) y en el espesor (filas).</summary>
    public int Nx { get; init; } = 4;

    public int Ny { get; init; } = 2;

    public string Estribo { get; init; } = "#4";

    public double DbEstribo { get; init; } = 1.27;

    /// <summary>Separacion de los estribos del borde (0: sin estribos).</summary>
    public double Se { get; init; } = 7.5;

    /// <summary>Estribos cerrados encadenados a lo largo, y grapas que cruzan el espesor y a lo largo.</summary>
    public int Encadenados { get; init; } = 2;

    public int GrapasEspesor { get; init; }

    public int GrapasLargo { get; init; }

    /// <summary>«MEDIA».</summary>
    public string Ductilidad { get; init; } = "MEDIA";

    /// <summary>Las varillas de la seccion (las de la hoja).</summary>
    public IReadOnlyList<VarillaDeMuro> Varillas { get; init; } = Array.Empty<VarillaDeMuro>();

    /// <summary>Del centro de las barras del borde a la cara: rec + de + db/2.</summary>
    public double CentroBorde => Recubrimiento + (Se > 0 ? DbEstribo : 0) + (DbBorde / 2);

    /// <summary>Barras en cada elemento de borde, 2nx + 2(ny − 2).</summary>
    public int BarrasPorBorde => Bordes ? (2 * Nx) + (2 * Math.Max(0, Ny - 2)) : 0;
}

/// <summary>
/// El dibujo del refuerzo del muro en la vista de la hoja: va en el apartado de su ancla. Lleva el muro de
/// mamposteria (Rev. Muros) o el de concreto armado (MUROS DE CONCRETO ARMADO), o el armado de la trabe de la
/// hoja TRABE (TrabeDeHoja): el mismo recuadro, asi la vista de la hoja no necesita otro enganche.
/// </summary>
public sealed class RefuerzoMuroApp
{
    /// <summary>El renglon del ancla: el dibujo va despues de el, en su apartado.</summary>
    public int Fila { get; init; }

    public int Columna { get; init; }

    /// <summary>«Refuerzo del muro».</summary>
    public string Titulo { get; init; } = "Refuerzo del muro";

    /// <summary>«Muro típico de planta baja · malla electrosoldada (DATOS E69)».</summary>
    public string Subtitulo { get; init; } = string.Empty;

    /// <summary>El muro de mamposteria tipico, o null.</summary>
    public MuroDeMamposteriaTipico? Mamposteria { get; init; }

    /// <summary>El muro de concreto armado, o null.</summary>
    public MuroDeConcretoArmado? Concreto { get; init; }

    /// <summary>La trabe de concreto de la hoja TRABE (su alzado y sus cortes), o null.</summary>
    public TrabeDeConcreto? Trabe { get; init; }

    /// <summary>Que refuerzo horizontal se dibuja en el de mamposteria.</summary>
    public RefuerzoHorizontalDeMuro Opcion { get; init; } = RefuerzoHorizontalDeMuro.Malla;

    /// <summary>De donde sale la opcion («DATOS E69»).</summary>
    public string CeldaDeLaOpcion { get; init; } = string.Empty;

    /// <summary>
    /// En DATOS, el renglon y la columna de la opcion (E69), para escribirla desde el recuadro: la vista de la hoja
    /// muestra ese renglon como nota (tiene varios textos), sin su lista. Null en las hojas CS (la opcion se elige en
    /// DATOS) y en el muro de concreto.
    /// </summary>
    public (int Fila, int Columna)? CeldaOpcionEnLaHoja { get; init; }

    /// <summary>Las opciones de esa celda, como las dice la lista del libro (un boton por cada una).</summary>
    public IReadOnlyList<string> OpcionesDeLaCelda { get; init; } = Array.Empty<string>();

    /// <summary>Los muros del nivel que necesitan refuerzo horizontal (en la hoja CS), o null fuera de ella.</summary>
    public IReadOnlyList<string>? MurosQueLoNecesitan { get; init; }

    /// <summary>Cuantos muros tiene el nivel (en la hoja CS).</summary>
    public int MurosDelNivel { get; init; }

    /// <summary>Lo que no se pudo leer y se dibujo con el valor por omision, en español.</summary>
    public IReadOnlyList<string> Notas { get; init; } = Array.Empty<string>();

    /// <summary>Si no se puede dibujar (lo que falta), o null.</summary>
    public string? Aviso { get; init; }

    /// <summary>Lo que cambia el dibujo: si es la misma, la pagina ya lo tiene (no lleva el tema: el dibujo es papel).</summary>
    public string Huella { get; init; } = string.Empty;

    /// <summary>
    /// Lo que lleva la firma de la app (AppDeHoja.Firma): el renglon del ancla y, en DATOS, la opcion. Otro dato solo
    /// cambia el dibujo (va con los valores); otra opcion en E69 rehace la pagina, para que la nota de ese renglon diga
    /// la nueva.
    /// </summary>
    public string Firma => Fila.ToString(CultureInfo.InvariantCulture) + (CeldaOpcionEnLaHoja is null ? string.Empty : ":" + Opcion);
}

/// <summary>Reconoce el libro, lee el muro y su refuerzo, y pone el dibujo en su apartado (ver el encabezado).</summary>
internal static class RefuerzoDeHoja
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    // Hasta donde se buscan los rotulos de DATOS.
    private const int RenglonesDeDatos = 120;

    // Los encabezados de las hojas CS van arriba de su tabla de muros (que empieza en el renglon 10, abajo
    // de «EJE X»): solo se leen esos renglones, sin calcular los muros. La tabla llega al renglon 411.
    private const int RenglonesDeEncabezado = 9;
    private const int ColumnasDeEncabezado = 90;
    private const int UltimoRenglonDeMuros = 450;

    /// <summary>La separacion maxima entre castillos de 6.2.1.1.a (ademas de 1.5 H), cm.</summary>
    public const double SeparacionMaximaDeCastillos = 400;

    /// <summary>
    /// El dibujo de la hoja (null si la hoja no lo lleva). Nunca lanza: lo que no se entiende va como nota
    /// o, si no hay con que dibujar, como aviso.
    /// </summary>
    public static RefuerzoMuroApp? Leer(LibroCalculo calc, LibroConFormato formato, HojaConFormato hf,
        IReadOnlyDictionary<(int Fila, int Columna), object?>? vivos)
    {
        try
        {
            return Mamposteria(calc, formato, hf, vivos) ?? Concreto(calc, formato, hf, vivos) ?? TrabeDeHoja.Leer(calc, hf, vivos);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or ArithmeticException or FormatException
                                       or IndexOutOfRangeException or KeyNotFoundException or NullReferenceException)
        {
            // Lo que no se previo (una formula que el calculo no resuelve): sin dibujo y sin tumbar la vista.
            return null;
        }
    }

    /// <summary>
    /// Pone el dibujo en el apartado de su ancla, como el diagrama 3D: el ultimo que empieza en su renglon
    /// o antes, en su panel, y dentro de el antes de lo que sigue abajo del ancla.
    /// </summary>
    public static void Poner(List<BloqueApp> bloques, RefuerzoMuroApp? parte, (int Desde, int Hasta)? hueco, int primeraFila)
    {
        if (parte is null)
        {
            return;
        }

        if (bloques.Count == 0)
        {
            bloques.Add(new BloqueApp { Fila = primeraFila });
        }

        // Un ancla dentro del encabezado de varios renglones de una tabla (CS de Rev. Muros: la malla y sus
        // caras van arriba de su columna, en el encabezado de EJE X): el dibujo va con esa tabla, justo antes
        // de ella, junto a las listas que lo mueven.
        foreach (var b in bloques)
        {
            var k = b.Partes.FindIndex(p => p is TablaApp { Niveles: { } n, EncabezadoRepetido: false } && n.Fila1 <= parte.Fila && parte.Fila <= n.Fila2);

            if (k >= 0)
            {
                b.Partes.Insert(k, parte);
                return;
            }
        }

        var panel = hueco is { } h && parte.Columna > (h.Desde + h.Hasta) / 2 ? 1 : 0;
        var destino = bloques.LastOrDefault(x => x.Panel == panel && x.Fila <= parte.Fila)
                      ?? bloques.LastOrDefault(x => x.Fila <= parte.Fila)
                      ?? bloques[0];
        var i = destino.Partes.FindIndex(p => p switch
        {
            RenglonApp r => r.Fila > parte.Fila,
            TablaApp t => t.Fila1 > parte.Fila,
            GraficaApp g => g.Definicion.Celdas.Fila1 > parte.Fila,
            DibujoApp d => d.Figura.Celdas.Fila1 > parte.Fila,
            _ => false,
        });
        destino.Partes.Insert(i < 0 ? destino.Partes.Count : i, parte);
    }

    // ================================================================ Rev. Muros (mamposteria)

    private static RefuerzoMuroApp? Mamposteria(LibroCalculo calc, LibroConFormato formato, HojaConFormato hf,
        IReadOnlyDictionary<(int Fila, int Columna), object?>? vivos)
    {
        var nombreDatos = formato.Hojas.Select(h => h.Nombre).FirstOrDefault(n => Normal(n) == "DATOS");

        if (nombreDatos is null || calc.Hoja(nombreDatos) is null || formato.Hoja(nombreDatos) is not { } hd)
        {
            return null;
        }

        object? V(string hoja, int f, int c) =>
            vivos is not null && hoja == hf.Nombre && vivos.TryGetValue((f, c), out var v) ? v : calc.Valor(hoja, f, c);

        // Los rotulos de DATOS son textos fijos: se buscan en lo que guardo el libro, sin calcular nada.
        var rotulos = new Rotulos(hd);
        var columnaValor = rotulos.ColumnaValor;

        // El renglon de la opcion: «Refuerzo horizontal que sale en la memoria», con su lista.
        if (rotulos.Fila("REFUERZO HORIZONTAL") is not int fo
            || calc.Opciones(nombreDatos, fo, columnaValor) is not { } opciones
            || !opciones.Any(o => Normal(o) == "MALLA ELECTROSOLDADA") || !opciones.Any(o => Normal(o).StartsWith("VARILLAS", StringComparison.Ordinal)))
        {
            return null;
        }

        // ¿Que hoja es? DATOS, o una hoja CS (por sus encabezados).
        var enDatos = hf.Nombre == nombreDatos;
        var cs = enDatos ? null : HojaCs(calc, hf.Nombre);

        if (!enDatos && cs is null)
        {
            return null;
        }

        var notas = new List<string>();
        var opcionTexto = Normal(Texto(V(nombreDatos, fo, columnaValor)));
        var opcion = opcionTexto switch
        {
            "VARILLAS EN JUNTAS" => RefuerzoHorizontalDeMuro.VarillasEnJuntas,
            "AMBOS" => RefuerzoHorizontalDeMuro.Ambos,
            _ => RefuerzoHorizontalDeMuro.Malla,
        };
        var celdaOpcion = $"{nombreDatos} {LibroConFormato.NombreColumna(columnaValor)}{fo}";

        if (opcionTexto is not ("VARILLAS EN JUNTAS" or "AMBOS" or "MALLA ELECTROSOLDADA" or ""))
        {
            // Como la macro del libro (CadLinkMemoria.AplicarFormatoMemoria): lo que no es una opcion es malla.
            notas.Add($"{celdaOpcion} dice «{Texto(V(nombreDatos, fo, columnaValor))}»: se dibuja la malla electrosoldada, como lo hace la macro del libro.");
        }

        // En DATOS el refuerzo sale de la primera hoja CS del libro (la de planta baja).
        if (cs is null)
        {
            foreach (var n in formato.Hojas.Select(h => h.Nombre))
            {
                if (calc.Hoja(n) is not null && Normal(Texto(calc.Valor(n, 1, 1))).Contains("CORTANTE SISMICO", StringComparison.Ordinal)
                    && HojaCs(calc, n) is { } primera)
                {
                    cs = primera;
                    break;
                }
            }
        }

        double DeDatos(string rotulo, double omision, string que, double minimo = 1e-9)
        {
            if (rotulos.Fila(rotulo) is not int f)
            {
                notas.Add($"No encontré «{que}» en {nombreDatos}: va {Cifra(omision)}.");
                return omision;
            }

            if (Numero(V(nombreDatos, f, columnaValor)) is double x && x >= minimo)
            {
                return x;
            }

            notas.Add($"{que} ({nombreDatos} {LibroConFormato.NombreColumna(columnaValor)}{f}) no es un número válido: va {Cifra(omision)}.");
            return omision;
        }

        string Varilla(string rotulo, string omision)
        {
            if (rotulos.Fila(rotulo) is not int f)
            {
                return omision;
            }

            var t = Texto(V(nombreDatos, f, columnaValor)).Trim().TrimStart('#').Trim();
            return t.Length == 0 ? omision : t;
        }

        var varillas = TablaDeVarillas(hd);
        var mallas = TablaDeMallas(hd);

        double Diametro(string numero, double omisionCm, string que)
        {
            var clave = Normal(numero).TrimStart('#').Trim();

            if (varillas.TryGetValue(clave, out var d))
            {
                return d;
            }

            if (double.TryParse(clave, NumberStyles.Float, Inv, out var octavos) && octavos > 0 && octavos <= 16)
            {
                // El numero de la varilla son octavos de pulgada.
                notas.Add($"{que} #{numero} no está en la tabla de varillas de {nombreDatos}: va de {Cifra(Math.Round(octavos * 25.4 / 8, 1))} mm.");
                return Math.Round(octavos * 2.54 / 8, 3);
            }

            notas.Add($"{que} «{numero}» no es un número de varilla: va de {Cifra(omisionCm * 10)} mm.");
            return omisionCm;
        }

        var t = DeDatos("ESPESOR DE MURO T", 15, "Espesor de muro t");
        var bc = DeDatos("CASTILLO: BC", 15, "Castillo: bc");
        var hc = DeDatos("CASTILLO: HC", 15, "Castillo: hc");
        var nBarras = (int)Math.Round(DeDatos("CASTILLO: NUMERO DE BARRAS LONGITUDINALES", 4, "Castillo: número de barras", 1));
        var barra = Varilla("CASTILLO: NUMERO DE BARRA LONGITUDINAL", "3");
        var estribo = Varilla("CASTILLO: NUMERO DE ESTRIBO", "2");
        var sEst = DeDatos("CASTILLO: SEPARACION DE ESTRIBOS", 20, "Castillo: separación de estribos");
        var hj = DeDatos("HJ ESPESOR DE JUNTA", 1.2, "hj, espesor de la junta");
        var fc = DeDatos("F'C CONCRETO DE CASTILLOS", 200, "f'c de castillos y dalas");
        var fy = DeDatos("FY BARRAS CORRUGADAS", 4200, "fy de las barras");
        var fyEst = DeDatos("FY ESTRIBOS", 2100, "fy de los estribos");
        var niveles = (int)Math.Round(DeDatos("NUMERO DE NIVELES", 1, "Número de niveles", 1));

        // El nivel y su altura libre (la tabla «DATOS POR NIVEL»).
        var nivel = cs?.Nivel ?? "PLANTA BAJA";
        var indice = IndiceDeNivel(nivel);
        double h;

        if (rotulos.FilaExacta(Normal(nivel)) is int fn && rotulos.ColumnaH is int ch && Numero(V(nombreDatos, fn, ch)) is double alto && alto > 0)
        {
            h = alto;
        }
        else
        {
            h = 280;
            notas.Add($"No encontré la altura de «{nivel}» en «DATOS POR NIVEL» de {nombreDatos}: va {Cifra(h)} cm.");
        }

        if (cs is null)
        {
            notas.Add("No encontré una hoja CS con el refuerzo (sus renglones 7 y 8): el dibujo va con el refuerzo por omisión.");
        }

        // Lo de la hoja CS: cada dato en la columna y el renglon que dice su encabezado.
        object? DeCs(LibroCs.Dato? d, int k) => cs is not null && d is { } x && k < x.Filas.Count ? V(cs.Hoja, x.Filas[k], x.Columna) : null;

        string? Celda(LibroCs.Dato? d, int k) => cs is not null && d is { } x && k < x.Filas.Count
            ? $"{cs.Hoja} {LibroConFormato.NombreColumna(x.Columna)}{x.Filas[k]}"
            : null;

        double NumCs(LibroCs.Dato? d, int k, double omision, string que, double minimo = 1e-9)
        {
            if (cs is null)
            {
                return omision;
            }

            if (Numero(DeCs(d, k)) is double x && x >= minimo)
            {
                return x;
            }

            notas.Add(Celda(d, k) is { } c
                ? $"{que} ({c}) no es un número válido: va {Cifra(omision)}."
                : $"No encontré «{que}» en {cs.Hoja}: va {Cifra(omision)}.");
            return omision;
        }

        var porOmision = new MuroDeMamposteriaTipico();
        var malla = Texto(DeCs(cs?.Malla, 0)).Trim();

        if (malla.Length == 0)
        {
            malla = porOmision.Malla;

            if (Celda(cs?.Malla, 0) is { } c)
            {
                notas.Add($"La malla ({c}) está vacía: se dibuja la {malla}.");
            }
        }

        var (alambre, separacion, area, pareja) = DatosDeMalla(malla, mallas, notas, nombreDatos);
        var varilla = Texto(DeCs(cs?.Varilla, 0)).Trim().TrimStart('#').Trim();

        if (varilla.Length == 0)
        {
            varilla = porOmision.Varilla;

            if (Celda(cs?.Varilla, 0) is { } c)
            {
                notas.Add($"La varilla de las juntas ({c}) está vacía: se dibuja la #{varilla}.");
            }
        }

        var material = MaterialTipico(calc, formato);
        var m = porOmision with
        {
            Nivel = nivel,
            HojaDelRefuerzo = cs?.Hoja ?? string.Empty,
            PlantaBaja = indice <= 0,
            HayNivelArriba = indice + 1 < niveles,
            H = h,
            Espesor = t,
            Longitud = Math.Max(60, Math.Min(1.5 * h, SeparacionMaximaDeCastillos) - hc),
            Bc = bc,
            Hc = hc,
            BarrasCastillo = Math.Clamp(nBarras, 1, 12),
            BarraCastillo = "#" + barra,
            DbCastillo = Diametro(barra, 0.95, "La barra del castillo"),
            EstriboCastillo = "#" + estribo,
            DbEstribo = Diametro(estribo, 0.64, "El estribo del castillo"),
            SEstribo = sEst,
            Fc = fc,
            Fy = fy,
            FyEstribo = fyEst,
            Junta = hj,
            Hilada = NumCs(cs?.PorJunta, 1, 7, "Altura de hilada"),
            Material = material.Nombre,
            PiezaHueca = material.Hueca,
            Varilla = varilla,
            DbVarilla = Diametro(varilla, porOmision.DbVarilla, "La varilla de las juntas"),
            VarillasPorJunta = (int)Math.Clamp(Math.Round(NumCs(cs?.PorJunta, 0, 1, "Varillas por junta", 1)), 1, 4),
            Hiladas = (int)Math.Clamp(Math.Round(NumCs(cs?.Varilla, 1, 3, "Separación en hiladas", 1)), 1, 40),
            FyVarillas = NumCs(cs?.FyVarillas, 0, 4200, "fyh de las varillas"),
            Malla = malla.ToUpperInvariant(),
            DbAlambre = alambre,
            SeparacionMalla = separacion,
            AreaMalla = Numero(DeCs(cs?.Malla, 1)) is double ah && ah > 0 ? ah : area,
            Caras = (int)Math.Clamp(Math.Round(NumCs(cs?.Caras, 0, 1, "Caras con malla", 1)), 1, 2),
            FyMalla = NumCs(cs?.FyMalla, 0, 5000, "fyh de la malla"),
            MallaPareja = pareja,
        };

        if (m.Hilada <= m.Junta)
        {
            notas.Add($"La altura de la hilada ({Cifra(m.Hilada)} cm) no es mayor que la junta ({Cifra(m.Junta)} cm): se dibuja de {Cifra(m.Junta + 6)} cm.");
            m = m with { Hilada = m.Junta + 6 };
        }

        // En la hoja CS: cuantos muros tiene el nivel y cuales necesitan refuerzo horizontal (los que sin
        // refuerzo no pasan: Vu > VmR, «DECISIÓN SIN REFUERZO» = NO PASA).
        List<string>? necesitan = null;
        var total = 0;

        if (!enDatos && cs?.ColumnaDecision is int cd)
        {
            necesitan = new List<string>();
            var valores = calc.Valores(cs.Hoja, new RangoCeldas(cs.PrimerMuro, 1, UltimoRenglonDeMuros, cd));

            object? W(int f, int c) => vivos is not null && vivos.TryGetValue((f, c), out var v) ? v : valores.GetValueOrDefault((f, c));

            for (var f = cs.PrimerMuro; f <= UltimoRenglonDeMuros; f++)
            {
                var id = Texto(W(f, 1)).Trim();

                if (id.Length == 0 || Numero(W(f, 2)) is not double l || l <= 0)
                {
                    continue;
                }

                total++;

                if (Normal(Texto(W(f, cd))) == "NO PASA")
                {
                    necesitan.Add(id);
                }
            }
        }

        var que = opcion switch
        {
            RefuerzoHorizontalDeMuro.VarillasEnJuntas => "varillas en las juntas",
            RefuerzoHorizontalDeMuro.Ambos => "malla electrosoldada y varillas en las juntas",
            _ => "malla electrosoldada",
        };
        // La hoja va en la huella: DATOS lleva ademas los botones de la opcion (y la cache de RefuerzoHtml es por huella).
        var huella = new StringBuilder("mamp|").Append(hf.Nombre).Append('|').Append(opcion).Append('|')
            .Append(enDatos ? $"{fo},{columnaValor}:{string.Join(",", opciones)}" : string.Empty).Append('|').Append(Firma(m)).Append('|')
            .Append(string.Join(",", necesitan ?? new List<string>())).Append('|').Append(total.ToString(Inv)).Append('|').Append(string.Join("|", notas));

        return new RefuerzoMuroApp
        {
            Fila = enDatos ? fo : cs!.UltimoRenglonDelRefuerzo,
            Columna = enDatos ? columnaValor : 1,
            Titulo = "Refuerzo del muro",
            Subtitulo = $"Muro típico de {nivel.ToLowerInvariant()} · {que} ({celdaOpcion})",
            Mamposteria = m,
            Opcion = opcion,
            CeldaDeLaOpcion = celdaOpcion,
            CeldaOpcionEnLaHoja = enDatos ? (fo, columnaValor) : null,
            OpcionesDeLaCelda = enDatos ? opciones : Array.Empty<string>(),
            MurosQueLoNecesitan = necesitan,
            MurosDelNivel = total,
            Notas = notas,
            Huella = huella.ToString(),
        };
    }

    /// <summary>Lo que dibuja el muro, en texto y con punto decimal (para la huella).</summary>
    private static string Firma(MuroDeMamposteriaTipico m) => string.Join(";", new object[]
    {
        m.Nivel, m.HojaDelRefuerzo, m.PlantaBaja, m.HayNivelArriba, m.H, m.Espesor, m.Longitud, m.Bc, m.Hc, m.BarrasCastillo, m.BarraCastillo,
        m.DbCastillo, m.EstriboCastillo, m.DbEstribo, m.SEstribo, m.Fc, m.Fy, m.FyEstribo, m.Junta, m.Hilada, m.Material, m.PiezaHueca,
        m.Varilla, m.DbVarilla, m.VarillasPorJunta, m.Hiladas, m.FyVarillas, m.Malla, m.DbAlambre, m.SeparacionMalla, m.AreaMalla, m.Caras,
        m.FyMalla, m.MallaPareja, m.Aplanado,
    }.Select(x => x is double d ? d.ToString("R", Inv) : Convert.ToString(x, Inv)));

    /// <summary>Los datos del refuerzo de una hoja CS de Rev. Muros: donde esta cada uno (lo dicen sus encabezados).</summary>
    private sealed record LibroCs(string Hoja, string Nivel, LibroCs.Dato? Malla, LibroCs.Dato? Caras, LibroCs.Dato? FyMalla,
        LibroCs.Dato? Varilla, LibroCs.Dato? PorJunta, LibroCs.Dato? FyVarillas, int? ColumnaDecision, int PrimerMuro)
    {
        /// <summary>Un dato del refuerzo: su columna y los renglones de sus valores («(fila 7)», «(fila 8)»).</summary>
        public sealed record Dato(int Columna, IReadOnlyList<int> Filas);

        /// <summary>El ultimo renglon con datos del refuerzo: el dibujo va despues de el.</summary>
        public int UltimoRenglonDelRefuerzo =>
            new[] { Malla, Caras, FyMalla, Varilla, PorJunta, FyVarillas }.Where(d => d is not null).SelectMany(d => d!.Filas).DefaultIfEmpty(8).Max();
    }

    private static readonly Regex FilaDelDato = new(@"\(FILA\s+(\d+)\)", RegexOptions.CultureInvariant);

    /// <summary>
    /// La hoja es una CS de Rev. Muros si sus encabezados dicen en que renglon van la malla y la varilla
    /// («MALLA ▼ (fila 7)…», «VARILLA # ▼ (fila 7)…»). Solo se leen los renglones de arriba de la tabla
    /// de muros (los textos fijos y la formula del area de la malla).
    /// </summary>
    private static LibroCs? HojaCs(LibroCalculo calc, string hoja)
    {
        if (calc.Hoja(hoja) is null)
        {
            return null;
        }

        var valores = calc.Valores(hoja, new RangoCeldas(1, 1, RenglonesDeEncabezado, ColumnasDeEncabezado));
        LibroCs.Dato? malla = null, caras = null, fyMalla = null, varilla = null, porJunta = null, fyVarillas = null;
        int? decision = null;
        var primerMuro = RenglonesDeEncabezado + 1;
        string? nivel = null;
        var primeras = new List<int>();
        var segundas = new List<int>();

        foreach (var (celda, x) in valores.OrderBy(kv => kv.Key.Columna).ThenBy(kv => kv.Key.Fila))
        {
            if (x is not string s)
            {
                continue;
            }

            var (f, c) = celda;
            var n = Normal(s);

            if (n.StartsWith("DECISION SIN REFUERZO", StringComparison.Ordinal))
            {
                decision = c;
                continue;
            }

            if (c == 1 && nivel is null && Regex.IsMatch(n, @"^(PLANTA BAJA|NIVEL \d+)$"))
            {
                nivel = s.Trim();
                continue;
            }

            // La tabla de muros empieza abajo del primer «EJE X» de la columna A.
            if (c == 1 && n.StartsWith("EJE ", StringComparison.Ordinal))
            {
                primerMuro = Math.Min(primerMuro, f + 1);
                continue;
            }

            // El encabezado dice en que renglones van sus datos: «(fila 7)», «(fila 8)». Alguna hoja lo
            // perdio en un encabezado («MALLA cm²/m» en CS-1N): ahi van los renglones de los demas.
            var filas = FilaDelDato.Matches(n).Select(m => int.Parse(m.Groups[1].Value, Inv)).ToList();

            if (filas.Count > 0)
            {
                primeras.Add(filas[0]);
            }

            if (filas.Count > 1)
            {
                segundas.Add(filas[1]);
            }

            var d = new LibroCs.Dato(c, filas);

            if (n.StartsWith("MALLA", StringComparison.Ordinal) && f >= 5)
            {
                malla ??= d;
            }
            else if (n.StartsWith("CARAS", StringComparison.Ordinal))
            {
                caras ??= d;
            }
            else if (n.StartsWith("VARILLAS POR JUNTA", StringComparison.Ordinal))
            {
                porJunta ??= d;
            }
            else if (n.StartsWith("VARILLA #", StringComparison.Ordinal))
            {
                varilla ??= d;
            }
            else if (n.StartsWith("FLUENCIA", StringComparison.Ordinal) && filas.Count > 0)
            {
                // La que va despues de la varilla es la suya; la que va despues de la malla (antes de la varilla), la de la malla.
                if (varilla is { } v && c > v.Columna)
                {
                    fyVarillas ??= d;
                }
                else if (malla is { } m && c > m.Columna)
                {
                    fyMalla ??= d;
                }
            }
        }

        if (malla is null || varilla is null)
        {
            return null;
        }

        // Los renglones que dicen casi todos los encabezados (en Rev. Muros, 7 y 8).
        var primera = primeras.Count > 0 ? primeras.GroupBy(x => x).MaxBy(g => g.Count())!.Key : 7;
        var segunda = segundas.Count > 0 ? segundas.GroupBy(x => x).MaxBy(g => g.Count())!.Key : primera + 1;

        LibroCs.Dato? ConFilas(LibroCs.Dato? d, int cuantas) => d is not { } x ? null
            : x.Filas.Count >= cuantas ? x : new LibroCs.Dato(x.Columna, new[] { primera, segunda }.Take(cuantas).ToList());

        return new LibroCs(hoja, nivel ?? "PLANTA BAJA", ConFilas(malla, 2), ConFilas(caras, 1), ConFilas(fyMalla, 1), ConFilas(varilla, 2), ConFilas(porJunta, 2),
            ConFilas(fyVarillas, 1), decision, primerMuro);
    }

    /// <summary>
    /// Los rotulos de la hoja DATOS, de lo que guardo el libro (textos fijos): el de la columna B de cada
    /// renglon, la columna de los valores (la del encabezado «VALOR») y las tablas de varillas, mallas y
    /// niveles.
    /// </summary>
    private sealed class Rotulos
    {
        private readonly List<(string Texto, int Fila)> _b = new();

        public Rotulos(HojaConFormato hoja)
        {
            Hoja = hoja;

            foreach (var ((f, c), cel) in hoja.Celdas)
            {
                if (cel.EsFormula || cel.Valor is not string s || f > RenglonesDeDatos)
                {
                    continue;
                }

                var n = Normal(s);

                if (c == 2)
                {
                    _b.Add((n, f));
                }
                else if (n == "VALOR")
                {
                    ColumnaValor = c;
                }
                else if (n.StartsWith("H ENTREPISO", StringComparison.Ordinal))
                {
                    ColumnaH = c;
                }
            }

            _b.Sort((a, b) => a.Fila.CompareTo(b.Fila));
        }

        public HojaConFormato Hoja { get; }

        public int ColumnaValor { get; } = 5;

        /// <summary>La columna de «H entrepiso (cm)» de «DATOS POR NIVEL».</summary>
        public int? ColumnaH { get; }

        /// <summary>El primer renglon cuyo rotulo (normalizado) empieza asi.</summary>
        public int? Fila(string prefijo) => _b.Where(x => x.Texto.StartsWith(prefijo, StringComparison.Ordinal)).Select(x => (int?)x.Fila).FirstOrDefault();

        /// <summary>El primer renglon cuyo rotulo es exactamente ese.</summary>
        public int? FilaExacta(string texto) => _b.Where(x => x.Texto == texto).Select(x => (int?)x.Fila).FirstOrDefault();
    }

    /// <summary>La tabla de varillas de DATOS («VARILLA #», «Ø (mm)»): numero → diametro, cm.</summary>
    private static Dictionary<string, double> TablaDeVarillas(HojaConFormato hoja)
    {
        var res = new Dictionary<string, double>(StringComparer.Ordinal);
        var (fila, col) = hoja.Celdas.Where(kv => !kv.Value.EsFormula && kv.Value.Valor is string s && Normal(s) == "VARILLA #")
            .Select(kv => kv.Key).OrderBy(k => k.Fila).FirstOrDefault();

        if (fila == 0)
        {
            return res;
        }

        for (var f = fila + 1; f <= fila + 20; f++)
        {
            var numero = hoja.Celdas.GetValueOrDefault((f, col)).Valor;

            if (numero is null || Numero(hoja.Celdas.GetValueOrDefault((f, col + 1)).Valor) is not double mm || mm <= 0)
            {
                break;
            }

            res[Normal(Texto(numero)).TrimStart('#').Trim()] = mm / 10;
        }

        return res;
    }

    /// <summary>La tabla de mallas de DATOS («MALLA 6x6», «As (cm²/m)», «Ø alambre (mm)»): nombre → (As, Ø en cm).</summary>
    private static Dictionary<string, (double Area, double Diametro)> TablaDeMallas(HojaConFormato hoja)
    {
        var res = new Dictionary<string, (double, double)>(StringComparer.Ordinal);
        var (fila, col) = hoja.Celdas
            .Where(kv => !kv.Value.EsFormula && kv.Value.Valor is string s && Normal(s).StartsWith("MALLA", StringComparison.Ordinal)
                         && hoja.Celdas.GetValueOrDefault((kv.Key.Fila, kv.Key.Columna + 2)).Valor is string d && Normal(d).Contains("ALAMBRE", StringComparison.Ordinal))
            .Select(kv => kv.Key).OrderBy(k => k.Fila).FirstOrDefault();

        if (fila == 0)
        {
            return res;
        }

        for (var f = fila + 1; f <= fila + 20; f++)
        {
            var nombre = Normal(Texto(hoja.Celdas.GetValueOrDefault((f, col)).Valor));

            if (!NombreDeMalla.IsMatch(nombre) || Numero(hoja.Celdas.GetValueOrDefault((f, col + 2)).Valor) is not double mm || mm <= 0)
            {
                break;
            }

            res[nombre] = (Numero(hoja.Celdas.GetValueOrDefault((f, col + 1)).Valor) ?? 0, mm / 10);
        }

        return res;
    }

    // «6X6-8/8», «4X4-10/10»: la separacion en pulgadas y los calibres de las dos direcciones.
    private static readonly Regex NombreDeMalla = new(@"^(\d+)X(\d+)-(\d+)/(\d+)$", RegexOptions.CultureInvariant);

    // El alambre de las mallas de catalogo por su calibre (los de CadLink.Revit.Nucleo/MallaDeMuro y DATOS), cm.
    private static readonly Dictionary<string, double> Calibres = new(StringComparer.Ordinal)
    {
        ["10"] = 0.343, ["8"] = 0.411, ["6"] = 0.488, ["4"] = 0.572, ["3"] = 0.620, ["2"] = 0.667,
    };

    private static (double Alambre, double Separacion, double Area, bool Pareja) DatosDeMalla(string nombre,
        Dictionary<string, (double Area, double Diametro)> tabla, List<string> notas, string hojaDatos)
    {
        var n = Normal(nombre);
        var m = NombreDeMalla.Match(n);
        var separacion = 15.24;
        var pareja = true;

        if (m.Success)
        {
            // 6x6: 6 pulgadas entre alambres, 15.24 cm; 4x4: 10.16 cm.
            separacion = Math.Clamp(double.Parse(m.Groups[1].Value, Inv), 2, 12) * 2.54;
            pareja = m.Groups[1].Value == m.Groups[2].Value && m.Groups[3].Value == m.Groups[4].Value;
        }
        else
        {
            notas.Add($"No entiendo el nombre de la malla «{nombre}» (se esperaba como «6X6-8/8»): va con alambres a 15.24 cm.");
        }

        if (tabla.TryGetValue(n, out var t))
        {
            return (t.Diametro, separacion, t.Area, pareja);
        }

        if (m.Success && Calibres.TryGetValue(m.Groups[3].Value, out var d))
        {
            notas.Add($"La malla «{nombre}» no está en la tabla de mallas de {hojaDatos}: va con el alambre de catálogo (Ø {Cifra(d * 10)} mm).");
            return (d, separacion, 0, pareja);
        }

        notas.Add($"La malla «{nombre}» no está en la tabla de mallas de {hojaDatos}: va con alambre de 4.11 mm.");
        return (0.411, separacion, 0, pareja);
    }

    /// <summary>El material por omision de los muros (el primero de MATERIALES, como la hoja CS) y si su pieza es hueca.</summary>
    private static (string Nombre, bool Hueca) MaterialTipico(LibroCalculo calc, LibroConFormato formato)
    {
        var nombre = formato.Hojas.Select(h => h.Nombre).FirstOrDefault(n => Normal(n) == "MATERIALES");

        if (nombre is null || calc.Hoja(nombre) is null)
        {
            return ("TABIQUE", false);
        }

        // El encabezado «NOMBRE (se usa en ENTRADA)» y «CLASIFICACIÓN»; el primer material es el primer renglon con numero en A.
        var valores = calc.Valores(nombre, new RangoCeldas(1, 1, 12, 12));
        var (fila, col) = valores.Where(kv => kv.Value is string s && Normal(s).StartsWith("NOMBRE", StringComparison.Ordinal))
            .Select(kv => kv.Key).OrderBy(k => k.Fila).FirstOrDefault();

        if (fila == 0)
        {
            return ("TABIQUE", false);
        }

        var clasificacion = valores.Where(kv => kv.Key.Fila == fila && kv.Value is string s && Normal(s) == "CLASIFICACION").Select(kv => kv.Key.Columna).FirstOrDefault();

        for (var f = fila + 1; f <= fila + 12; f++)
        {
            if (Numero(calc.Valor(nombre, f, 1)) is not double)
            {
                continue;
            }

            var material = Texto(calc.Valor(nombre, f, col)).Trim();

            if (material.Length > 0)
            {
                return (material.ToUpperInvariant(), clasificacion > 0 && Normal(Texto(calc.Valor(nombre, f, clasificacion))) == "HUECA");
            }
        }

        return ("TABIQUE", false);
    }

    private static int IndiceDeNivel(string nivel)
    {
        var m = Regex.Match(Normal(nivel), @"^NIVEL (\d+)$");
        return m.Success ? int.Parse(m.Groups[1].Value, Inv) : 0;
    }

    // ================================================================ MUROS DE CONCRETO ARMADO

    private static RefuerzoMuroApp? Concreto(LibroCalculo calc, LibroConFormato formato, HojaConFormato hf,
        IReadOnlyDictionary<(int Fila, int Columna), object?>? vivos)
    {
        if (!formato.Nombres.TryGetValue("mc_Lw", out var nLw) || !MismaHoja(nLw.Hoja, hf.Nombre)
            || !formato.Nombres.ContainsKey("mc_bx") || !formato.Nombres.ContainsKey("mc_by") || !formato.Nombres.ContainsKey("mc_bd"))
        {
            return null;
        }

        var notas = new List<string>();

        object? Valor(string nombre)
        {
            if (!formato.Nombres.TryGetValue(nombre, out var r))
            {
                return null;
            }

            var (f, c) = (r.Rango.Fila1, r.Rango.Columna1);
            return vivos is not null && MismaHoja(r.Hoja, hf.Nombre) && vivos.TryGetValue((f, c), out var v) ? v : calc.Valor(r.Hoja, f, c);
        }

        double DelMuro(string nombre, double omision, string que, double minimo = 0)
        {
            if (Numero(Valor(nombre)) is double x && x >= minimo)
            {
                return x;
            }

            if (formato.Nombres.ContainsKey(nombre))
            {
                notas.Add($"{que} no es un número válido: va {Cifra(omision)}.");
            }

            return omision;
        }

        bool Si(string nombre, bool omision) => Normal(Texto(Valor(nombre))) switch
        {
            "SI" or "S" or "1" => true,
            "NO" or "N" or "0" => false,
            _ => omision,
        };

        string Var(string nombre, string omision)
        {
            var t = Texto(Valor(nombre)).Trim();
            return t.Length == 0 ? omision : (t.StartsWith('#') ? t : "#" + t);
        }

        double Db(string numero, string nombreDb)
        {
            if (Numero(Valor(nombreDb)) is double d && d > 0)
            {
                return d;
            }

            return double.TryParse(numero.TrimStart('#'), NumberStyles.Float, Inv, out var o) && o > 0 ? o * 2.54 / 8 : 1.27;
        }

        var lw = DelMuro("mc_Lw", 400, "La longitud del muro Lw", 1);
        var t = DelMuro("mc_t", 25, "El espesor t", 1);
        var hm = DelMuro("mc_Hm", 15, "La altura total Hm", 0);
        var h = DelMuro("mc_H", 2.7, "La altura libre H", 0.1) * 100;
        var vv = Var("mc_vv", "#4");
        var vh = Var("mc_vh", "#4");
        var vb = Var("mc_vb", "#6");
        var ve = Var("mc_ve", "#4");
        var bordes = Si("mc_be", true);
        var lb = DelMuro("mc_Lb", 50, "La longitud del borde Lb", 1);

        if (bordes && 2 * lb > lw)
        {
            notas.Add($"Los dos elementos de borde (2 × {Cm(lb)} cm) no caben en el muro de {Cm(lw)} cm: se dibuja sin ellos.");
            bordes = false;
        }

        var muro = new MuroDeConcretoArmado
        {
            Lw = lw,
            Espesor = t,
            H = h,
            SigueArriba = hm * 100 > h + 1,
            Recubrimiento = DelMuro("mc_rec", 3, "El recubrimiento", 0),
            Fc = DelMuro("mc_fc", 250, "f'c", 1),
            Fy = DelMuro("mc_fy", 4200, "fy", 1),
            Vertical = vv,
            DbVertical = Db(vv, "mc_dbv"),
            Sv = DelMuro("mc_sv", 20, "La separación de las verticales", 1),
            Horizontal = vh,
            DbHorizontal = Db(vh, "mc_dbh"),
            Sh = DelMuro("mc_sh", 20, "La separación de las horizontales", 1),
            Capas = (int)Math.Clamp(Math.Round(DelMuro("mc_capas", 2, "Las capas", 1)), 1, 2),
            Gancho = Si("mc_gancho", true),
            GrapasAlma = Si("mc_grapas", false),
            SGrapas = DelMuro("mc_sgr", 30, "La separación de las grapas del alma", 1),
            Bordes = bordes,
            Lb = lb,
            BarraBorde = vb,
            DbBorde = Db(vb, "mc_dbl"),
            Nx = (int)Math.Clamp(Math.Round(DelMuro("mc_nx", 4, "Las columnas del borde", 1)), 2, 10),
            Ny = (int)Math.Clamp(Math.Round(DelMuro("mc_ny", 2, "Las filas del borde", 1)), 2, 6),
            Estribo = ve,
            DbEstribo = Db(ve, "mc_dbe"),
            Se = DelMuro("mc_se", 7.5, "La separación de los estribos", 0),
            Encadenados = (int)Math.Clamp(Math.Round(DelMuro("mc_ke", 1, "Los estribos encadenados", 1)), 1, 9),
            GrapasEspesor = (int)Math.Clamp(Math.Round(DelMuro("mc_gc", 0, "Las grapas en el espesor", 0)), 0, 8),
            GrapasLargo = (int)Math.Clamp(Math.Round(DelMuro("mc_gl", 0, "Las grapas a lo largo", 0)), 0, 8),
            Ductilidad = Texto(Valor("mc_duc")).Trim().ToUpperInvariant(),
        };

        // Las varillas de la hoja (_ARMADO): x, y y diametro de cada una (sin diametro no cuenta).
        var varillas = new List<VarillaDeMuro>();

        if (formato.Nombres.TryGetValue("mc_bx", out var rx) && formato.Nombres.TryGetValue("mc_by", out var ry) && formato.Nombres.TryGetValue("mc_bd", out var rd))
        {
            var vx = calc.Valores(rx.Hoja, rx.Rango);
            var vy = calc.Valores(ry.Hoja, ry.Rango);
            var vd = calc.Valores(rd.Hoja, rd.Rango);

            for (var k = 0; k < rx.Rango.Filas && k < 2000; k++)
            {
                var (x, y, d) = (Numero(vx.GetValueOrDefault((rx.Rango.Fila1 + k, rx.Rango.Columna1))),
                    Numero(vy.GetValueOrDefault((ry.Rango.Fila1 + k, ry.Rango.Columna1))),
                    Numero(vd.GetValueOrDefault((rd.Rango.Fila1 + k, rd.Rango.Columna1))));

                if (x is not double bx || y is not double by || d is not double db || db <= 0)
                {
                    continue;
                }

                // Como la columna «Origen» de _ARMADO: de borde si es del diametro del borde y cae en uno.
                var deBorde = muro.Bordes && Math.Abs(db - muro.DbBorde) < 1e-6 && (bx < muro.Lb || bx > muro.Lw - muro.Lb);
                varillas.Add(new VarillaDeMuro(bx, by, db, deBorde));
            }
        }

        if (varillas.Count == 0)
        {
            notas.Add("La hoja no trae varillas (_ARMADO): se dibuja el concreto sin barras.");
        }

        muro = muro with
        {
            Varillas = varillas,
        };

        // Va al final de «4. ELEMENTOS DE BORDE»: despues de Ast/Ag (el ultimo dato del armado).
        var (filaAncla, columnaAncla) = (nLw.Rango.Fila1, nLw.Rango.Columna1);

        foreach (var nombre in new[] { "mc_rAst", "mc_Ast", "mc_gl", "mc_Lb" })
        {
            if (formato.Nombres.TryGetValue(nombre, out var r) && MismaHoja(r.Hoja, hf.Nombre))
            {
                (filaAncla, columnaAncla) = (r.Rango.Fila1, r.Rango.Columna1);
                break;
            }
        }

        var sub = $"Muro de {Cm(lw)} × {Cm(t)} cm · {(muro.Bordes ? $"elementos de borde de {Cm(lb)} cm" : "sin elementos de borde")} · malla de {muro.Capas} {(muro.Capas == 1 ? "capa" : "capas")}";
        var huella = "conc|" + muro + "|" + string.Join(";", varillas.Select(x => $"{x.X:R},{x.Y:R},{x.Db:R},{x.DeBorde}")) + "|" + string.Join("|", notas);

        return new RefuerzoMuroApp
        {
            Fila = filaAncla,
            Columna = columnaAncla,
            Titulo = "Refuerzo del muro de concreto armado",
            Subtitulo = sub,
            Concreto = muro,
            Notas = notas,
            Huella = huella,
        };
    }

    // ================================================================ ayudas

    private static bool MismaHoja(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    /// <summary>Sin acentos, en mayusculas y con un solo espacio entre palabras.</summary>
    internal static string Normal(string? s)
    {
        if (string.IsNullOrWhiteSpace(s))
        {
            return string.Empty;
        }

        var d = s.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(d.Length);

        foreach (var ch in d)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(char.IsWhiteSpace(ch) ? ' ' : char.ToUpperInvariant(ch));
            }
        }

        return Regex.Replace(sb.ToString(), @"\s+", " ").Trim();
    }

    private static string Texto(object? v) => v switch
    {
        null => string.Empty,
        string s => s,
        double d => d.ToString("0.############", Inv),
        bool b => b ? "VERDADERO" : "FALSO",
        _ => v.ToString() ?? string.Empty,
    };

    private static double? Numero(object? v) => v switch
    {
        double d when double.IsFinite(d) => d,
        string s when double.TryParse(s.Trim().Replace(',', '.'), NumberStyles.Float, Inv, out var d) && double.IsFinite(d) => d,
        _ => null,
    };

    private static string Cm(double v) => Math.Round(v, 2).ToString("0.##", Inv);

    /// <summary>Una cifra para una nota: hasta tres decimales, con punto.</summary>
    private static string Cifra(double v) => Math.Round(v, 3).ToString("0.###", Inv);
}
