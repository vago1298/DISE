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

    public static Barra[] Barras(int nivel, bool pegada) =>
        nivel <= 2 ? BarrasSeccion : pegada ? BarrasSubseccionPegada : BarrasSubseccion;

    /// <summary>EMU a puntos (para la vista previa).</summary>
    public static double Pt(long emu) => emu / 12700.0;

    /// <summary>Twips a puntos.</summary>
    public static double PtTw(int twips) => twips / 20.0;
}
