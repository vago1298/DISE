// Como Muros.cs, solo en el ETABS de prueba (la librería común de prueba, CsiApiFalso, no lo compila); el
// espacio de nombres va con los #if de Api.cs para que también se pueda compilar ahí si alguna vez se pide.
#if CSIAPIV1
namespace CSiAPIv1;
#else
namespace ETABSv1;
#endif

// ============================================================================
//  LOS APOYOS EN EL ETABS DE PRUEBA: LO QUE LLEGA A CADA NUDO Y SU ETIQUETA
//
//  Lo que leen los botones de CadLink del libro ZAPATA AISLADA - NTC 2023 (CadLinkZapatas.bas), además de
//  lo que ya tenía el ETABS de prueba (las barras de GetAllFrames, las secciones con sus notas, las áreas y
//  sus secciones de Muros.cs, y las reacciones de JointReact): de cada nudo, los objetos que llegan a él
//  (cPointObj.GetConnectivity: tipo 2 las barras y 5 las áreas, con el número del nudo en cada una, como
//  ETABS) y su etiqueta y su piso (cPointObj.GetLabelFromName). Las firmas son las de la API de ETABS
//  (nombres, orden y ByRef de los parámetros), como en Api.cs y Resultados.cs; las clases las implementan de
//  forma EXPLÍCITA.
//
//  Los nudos son los de las barras (ModeloFalsoDeFuerzas.Barras) y los de las áreas
//  (ModeloFalsoDeFuerzas.Areas); su piso, el de ModeloFalsoDeFuerzas.PisoDeNudo, y su etiqueta, la de
//  ModeloFalsoDeZapatas.Etiquetas (si no, su nombre).
// ============================================================================

public partial interface cPointObj
{
    int GetConnectivity(string Name, ref int NumberItems, ref int[] ObjectType, ref string[] ObjectName, ref int[] PointNumber);

    int GetLabelFromName(string Name, ref string Label, ref string Story);
}

/// <summary>Lo de los apoyos del modelo de prueba que no está en ModeloFalsoDeFuerzas.</summary>
public static class ModeloFalsoDeZapatas
{
    /// <summary>La etiqueta de cada nudo (GetLabelFromName); sin ella, su nombre.</summary>
    public static Dictionary<string, string> Etiquetas { get; } = new(StringComparer.Ordinal);

    /// <summary>Para probar la otra vía: GetConnectivity no existe en esta «versión» (lanza, como un método que ETABS no tiene).</summary>
    public static bool SinGetConnectivity { get; set; }

    /// <summary>Cuántas veces se pidió GetConnectivity, para la prueba.</summary>
    public static int LlamadasAGetConnectivity { get; internal set; }

    public static void Reiniciar()
    {
        Etiquetas.Clear();
        SinGetConnectivity = false;
        LlamadasAGetConnectivity = 0;
    }
}

public partial class wPointObj
{
    int cPointObj.GetConnectivity(string Name, ref int NumberItems, ref int[] ObjectType, ref string[] ObjectName, ref int[] PointNumber)
    {
        ModeloFalsoDeZapatas.LlamadasAGetConnectivity++;

        if (ModeloFalsoDeZapatas.SinGetConnectivity)
        {
            throw new MissingMethodException("cPointObj", "GetConnectivity");
        }

        var tipos = new List<int>();
        var nombres = new List<string>();
        var numeros = new List<int>();

        foreach (var b in ModeloFalsoDeFuerzas.Barras)
        {
            if (b.NudoI == Name || b.NudoJ == Name)
            {
                tipos.Add(2);
                nombres.Add(b.Nombre);
                numeros.Add(b.NudoI == Name ? 1 : 2);
            }
        }

        foreach (var (nombre, nudos) in ModeloFalsoDeFuerzas.Areas)
        {
            var k = Array.IndexOf(nudos, Name);

            if (k >= 0)
            {
                tipos.Add(5);
                nombres.Add(nombre);
                numeros.Add(k + 1);
            }
        }

        // Como ETABS: un nudo que no existe es un error.
        if (tipos.Count == 0 && !ModeloFalsoDeFuerzas.Puntos.ContainsKey(Name) && ModeloFalsoDeFuerzas.Reacciones.All(r => r.Nudo != Name))
        {
            return 1;
        }

        NumberItems = tipos.Count;
        ObjectType = tipos.ToArray();
        ObjectName = nombres.ToArray();
        PointNumber = numeros.ToArray();
        return 0;
    }

    int cPointObj.GetLabelFromName(string Name, ref string Label, ref string Story)
    {
        var existe = ModeloFalsoDeFuerzas.Puntos.ContainsKey(Name) || ModeloFalsoDeFuerzas.Barras.Any(b => b.NudoI == Name || b.NudoJ == Name)
                     || ModeloFalsoDeFuerzas.Areas.Any(a => a.Nudos.Contains(Name));

        if (!existe)
        {
            return 1;
        }

        Label = ModeloFalsoDeZapatas.Etiquetas.TryGetValue(Name, out var e) ? e : Name;
        Story = ModeloFalsoDeFuerzas.PisoDeNudo.TryGetValue(Name, out var p) ? p : string.Empty;
        return 0;
    }
}
