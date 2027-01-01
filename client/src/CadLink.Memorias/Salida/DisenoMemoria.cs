namespace CadLink.Memorias.Salida;

// ============================================================================
//  EL DISEÑO DE LA MEMORIA MODELO, MEDIDO EN EL WORD DE LA EMPRESA
//
//  Todas las medidas salen de «MEMORIA DE CÁLCULO CASA THANIA RAMOS.docx». El Word
//  (GeneradorWord) y la vista previa (GeneradorHtml) las toman de aqui, para que salgan igual:
//
//   - PORTADA DE CAPITULO: la barra azul vertical a la izquierda (0.43 x 7.30 in, relleno
//     0070C0, borde 000099 de 2.25 pt), ocho renglones en blanco, el titulo (Titulo 1) y la
//     lista de sus secciones en azul 002060, negritas, escalonada con sangrias a la derecha.
//   - HOJA DE TITULO DE SECCION: tres barras rojas (3.88 x 0.06 in, FF0000) escalonadas: la
//     de arriba, el rotulo del capitulo («1.CONSIDERACIONES DE PROYECTO»), la de en medio, el
//     titulo centrado (Titulo 2) y la de abajo. El contenido empieza en la hoja siguiente.
//   - HOJA DE TITULO DE SUBSECCION: igual, con la seccion arriba (Titulo 2 si es la primera
//     subseccion y la seccion no trae nada propio, como 2.1 + 2.1.1; si no, en negritas, como
//     2.1 + 2.1.2) y la subseccion centrada (Titulo 3).
// ============================================================================

/// <summary>Una barra: desplazamiento horizontal desde la columna y vertical desde su parrafo, en EMU.</summary>
public readonly record struct Barra(long X, long Y);

/// <summary>Formato de un renglon de la lista de la portada del capitulo (medidas en twips).</summary>
public readonly record struct RenglonIndice(string Jc, int Izquierda, int Derecha, int PrimeraLinea, int Colgante, int MediosPuntos);

public static class DisenoMemoria
{
    public const long BarraAncho = 3552190;
    public const long BarraAlto = 57150;
    public const string BarraColor = "FF0000";

    public const long LateralAncho = 397510;
    public const long LateralAlto = 6677025;
    public const long LateralY = 233449;
    public const string LateralRelleno = "0070C0";
    public const string LateralBorde = "000099";
    public const long LateralBordeEmu = 28575;

    /// <summary>
    /// La barra azul de las hojas del indice y del indice de figuras (ronda 26), la del encabezado de ese apartado en la memoria modelo
    /// («Shape 1427920» de header2): 31.3 × 581.5 pt, a 4.7 pt de la orilla izquierda del texto; el texto la rodea (wrapSquare, con
    /// 9 pt de separacion), por eso el indice empieza a IndiceTextoPt del margen. Se repite en cada hoja del apartado.
    /// </summary>
    public const long IndiceLateralX = 59690;

    public const long IndiceLateralAlto = 7385050;

    public const double IndiceTextoPt = 45;

    /// <summary>Renglones en blanco antes del titulo del capitulo.</summary>
    public const int BlancosCapitulo = 8;

    /// <summary>Renglones en blanco antes de la primera barra de una hoja de titulo.</summary>
    public const int BlancosSeccion = 6;

    public const int BlancosSubseccion = 7;

    /// <summary>
    /// Lo que se bajaba el bloque de una hoja de titulo con un renglon alto, en twips. Ya no se
    /// usa en el Word: ahi cada hoja de titulo es un apartado con alineacion vertical centrada
    /// (GeneradorWord.SeccionCuerpo). Se deja para comprobar que no vuelva.
    /// </summary>
    public const int EspacioHojaTitulo = 3900;

    /// <summary>Las tres barras de la hoja de titulo de una seccion (1.1 INTRODUCCIÓN).</summary>
    public static readonly Barra[] BarrasSeccion = { new(314325, 158750), new(1352550, 175895), new(2171700, 200025) };

    /// <summary>Las de una subseccion que va con su seccion (2.1 DATOS DE ENTRADA + 2.1.1).</summary>
    public static readonly Barra[] BarrasSubseccionPegada = { new(342265, 266700), new(1289215, 200025), new(2159437, 149984) };

    /// <summary>Las de una subseccion sola (2.1 + 2.1.2 ESTADOS DE CARGA Y COMBINACIONES).</summary>
    public static readonly Barra[] BarrasSubseccion = { new(225631, 236839), new(831215, 169627), new(2203005, 226654) };

    /// <summary>Sangria del rotulo del capitulo en la hoja de titulo de una seccion.</summary>
    public const int RotuloIzquierda = 1713;
    public const int RotuloColgante = 1004;

    /// <summary>Sangria de la seccion (Titulo 2) arriba de su primera subseccion.</summary>
    public const int SeccionPegadaPrimeraLinea = 1260;

    /// <summary>Sangria de la seccion en negritas arriba de una subseccion que no es la primera.</summary>
    public const int SeccionArribaPrimeraLinea = 851;

    /// <summary>Sangria izquierda del texto normal de las secciones (como el de la introduccion).</summary>
    public const int TextoIzquierda = 709;

    /// <summary>Sangria de los renglones «4.1. Estructura del Grupo B».</summary>
    public const int SangriaIzquierda = 708;

    /// <summary>
    /// La lista de la portada de capitulo, alineada como en la memoria de la empresa: todas las
    /// secciones a la misma sangria y todas las subsecciones a otra, mas adentro; si una no cabe,
    /// el segundo renglon queda un poco antes que el primero (sangria francesa), y las
    /// subsecciones van justificadas. El titulo del capitulo va con su sangria de primera linea.
    /// Medidas en twips desde donde empieza el texto (a la derecha de la barra azul).
    /// </summary>
    public const int CapituloPrimeraLinea = 709;

    public static RenglonIndice Renglon(string? clave, int nivel, int numeroDeSeccion) =>
        nivel <= 2
            ? new RenglonIndice("left", 1134, 0, 0, 0, 36)
            : new RenglonIndice("both", 1701, 0, 189, 0, 32);

    /// <summary>Donde empieza el texto junto a la barra azul (su ancho mas su separacion), en puntos.</summary>
    public const double TextoJuntoALaBarraPt = 40;

    // ---------------------------------------------------------------- la portada del capitulo en una sola hoja (ronda 23)

    /// <summary>El alto de un renglon de Arial a interlineado sencillo, por punto de letra (el de Word: ascendente + descendente + espacio).</summary>
    public const double RenglonArial = 1.15;

    /// <summary>Lo que se deja libre abajo de la portada del capitulo, pt: que el ultimo renglon nunca se vaya a otra hoja.</summary>
    public const double HolguraPortadaPt = 24;

    /// <summary>
    /// Como va la portada de un capitulo para que quepa en una sola hoja: los renglones en blanco antes del titulo, el tamaño de la
    /// letra de las secciones y de las subsecciones (medios puntos, como w:sz), cuantos renglones ocupa cada una y lo que mide todo
    /// (lo calculado y lo que hay, pt).
    /// </summary>
    public sealed record PortadaAcomodada(int Blancos, int MediosPuntosSeccion, int MediosPuntosSubseccion, IReadOnlyList<int> Renglones,
        double AltoPt, double DisponiblePt)
    {
        /// <summary>El tamaño de la letra de un renglon de la lista (medios puntos).</summary>
        public int MediosPuntos(int nivel) => nivel <= 2 ? MediosPuntosSeccion : MediosPuntosSubseccion;

        public bool Cabe => AltoPt <= DisponiblePt;
    }

    /// <summary>
    /// «corrige la vista del capítulo 2 en Word, solo debe ser una hoja y no 2, así como CadLink» (ronda 23). En el Word cada renglon
    /// de la portada llevaba el espacio de despues del formato (8 pt) y la lista del capitulo 2 (2.1 a 2.3.7) pasaba a otra hoja; en la
    /// vista previa, con los renglones pegados, cabia. Ahora los dos van igual: sin espacio entre renglones, a interlineado sencillo, y
    /// se mide lo que ocupa (con los renglones que se parten, a lo ancho que hay junto a la barra azul) contra el alto util de la hoja
    /// («altoUtilPt», menos HolguraPortadaPt). Si no cabe, primero se quitan renglones en blanco (hasta 2), luego se achica la letra de
    /// la lista de dos en dos medios puntos (de 18 y 16 pt hasta 8 y 6 pt) y al final se quitan los que quedan.
    /// </summary>
    public static PortadaAcomodada AcomodarPortada(string titulo, IReadOnlyList<(int Nivel, string Texto)> contenido, double anchoUtilPt, double altoUtilPt)
    {
        ArgumentNullException.ThrowIfNull(contenido);
        var disponible = altoUtilPt - HolguraPortadaPt;
        var pasos = new List<(int Blancos, int Seccion, int Subseccion)>();

        for (var b = BlancosCapitulo; b >= 2; b--)
        {
            pasos.Add((b, 36, 32));
        }

        for (var d = 2; 32 - d >= 12; d += 2)
        {
            pasos.Add((2, 36 - d, 32 - d));
        }

        pasos.Add((1, 16, 12));
        pasos.Add((0, 16, 12));
        PortadaAcomodada? ultima = null;

        foreach (var (blancos, sec, sub) in pasos)
        {
            ultima = MedirPortada(titulo, contenido, anchoUtilPt, disponible, blancos, sec, sub);

            if (ultima.Cabe)
            {
                return ultima;
            }
        }

        return ultima!;
    }

    /// <summary>Lo que mide la portada con esos renglones en blanco y esas letras (ver AcomodarPortada).</summary>
    public static PortadaAcomodada MedirPortada(string titulo, IReadOnlyList<(int Nivel, string Texto)> contenido, double anchoUtilPt, double disponiblePt,
        int blancos, int mediosPuntosSeccion, int mediosPuntosSubseccion)
    {
        ArgumentNullException.ThrowIfNull(contenido);
        const double normal = 12 * RenglonArial;
        var textoPt = anchoUtilPt - TextoJuntoALaBarraPt;

        // El renglon de la barra, los blancos, el titulo (12 pt antes, 22 pt, en mayusculas, con su sangria), el renglon de despues y,
        // al final, el del salto de pagina.
        var alto = normal + (blancos * normal) + 12 + (Renglones(titulo.ToUpperInvariant(), 22, true, textoPt - PtTw(CapituloPrimeraLinea)) * 22 * RenglonArial)
                   + normal + normal;
        var renglones = new List<int>(contenido.Count);
        var seccion = 0;

        foreach (var (nivel, texto) in contenido)
        {
            var r = Renglon(null, nivel, nivel <= 2 ? seccion++ : seccion);
            var pt = (nivel <= 2 ? mediosPuntosSeccion : mediosPuntosSubseccion) / 2.0;
            var n = Renglones(texto + ".", pt, true, textoPt - PtTw(r.Izquierda) - PtTw(r.Derecha) - PtTw(r.PrimeraLinea));
            renglones.Add(n);
            alto += n * pt * RenglonArial;
        }

        return new PortadaAcomodada(blancos, mediosPuntosSeccion, mediosPuntosSubseccion, renglones, alto, disponiblePt);
    }

    /// <summary>En cuantos renglones se parte un texto de Arial de «pt» puntos a «anchoPt» (con 3 % de holgura, por las letras que no son de la tabla).</summary>
    private static int Renglones(string texto, double pt, bool negrita, double anchoPt)
    {
        var ancho = Math.Max(pt * 4, anchoPt) * 0.97;
        var n = 1;
        var renglon = string.Empty;

        foreach (var p in texto.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var con = renglon.Length == 0 ? p : renglon + " " + p;

            if (renglon.Length > 0 && EmfDeEscena.AnchoEnArial(con, pt, negrita) > ancho)
            {
                n++;
                renglon = p;
            }
            else
            {
                renglon = con;
            }
        }

        return n;
    }

    public static Barra[] Barras(int nivel, bool pegada) =>
        nivel <= 2 ? BarrasSeccion : pegada ? BarrasSubseccionPegada : BarrasSubseccion;

    /// <summary>EMU a puntos (para la vista previa).</summary>
    public static double Pt(long emu) => emu / 12700.0;

    /// <summary>Twips a puntos.</summary>
    public static double PtTw(int twips) => twips / 20.0;
}
