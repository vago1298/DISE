namespace ETABSv1;

// ============================================================================
//  LOS CLAROS DE LAS VIGAS DE ACERO EN EL ETABS DE PRUEBA: LOS APOYOS DE LOS NUDOS Y LOS DATOS DE UNA
//  SECCIÓN I CON EL NOMBRE DE LA API
//
//  Lo que agrega CadLinkAcero.bas para medir el claro de cada viga (de apoyo a apoyo) y leer las notas de
//  una sección I:
//    - PointObj.GetRestraint: las seis restricciones de un nudo (U1, U2, U3, R1, R2, R3). Un nudo con alguna
//      es un apoyo: el claro de una viga partida en tramos acaba ahí. Los nudos apoyados los pone la prueba
//      en ModeloFalsoDeClaros.Apoyos; los demás, libres.
//    - PropFrame.GetISection: los datos de una sección I (material, medidas, notas). Así se llama en la API
//      de ETABS (desde ETABS 2015) y en la de SAP2000; GetI (Resultados.cs) es el nombre viejo, que ya no
//      está en la de verdad. Da lo mismo que GetI y cuenta las llamadas, para que la prueba vea que el
//      módulo usa el nombre de la API.
//  Las firmas son las de la API de ETABS (nombres, orden y ByRef de los parámetros); las clases las
//  implementan de forma EXPLÍCITA, como en Api.cs y Resultados.cs.
//
//  Como Acero.cs y Muros.cs, es parte del ETABS de prueba (ETABSv1) y no de la librería común de prueba
//  (CsiApiFalso, que compila solo Api.cs y Resultados.cs). No escribe el prefijo del espacio de nombres
//  en ningún lado.
// ============================================================================

public partial interface cPointObj
{
    int GetRestraint(string Name, ref bool[] Value);
}

public partial interface cPropFrame
{
    int GetISection(string Name, ref string FileName, ref string MatProp, ref double T3, ref double T2, ref double Tf, ref double Tw, ref double T2b,
        ref double Tfb, ref int Color, ref string Notes, ref string GUID);
}

/// <summary>Los apoyos del modelo de prueba y cuántas veces se pidió cada cosa.</summary>
public static class ModeloFalsoDeClaros
{
    /// <summary>Los nudos con alguna restricción (un apoyo), por su nombre; con sus seis restricciones.</summary>
    public static Dictionary<string, bool[]> Apoyos { get; } = new(StringComparer.Ordinal);

    public static int LlamadasDeGetRestraint { get; internal set; }

    public static int LlamadasDeGetISection { get; internal set; }

    public static void Reiniciar()
    {
        Apoyos.Clear();
        LlamadasDeGetRestraint = 0;
        LlamadasDeGetISection = 0;
    }
}

public partial class wPointObj
{
    int cPointObj.GetRestraint(string Name, ref bool[] Value)
    {
        ModeloFalsoDeClaros.LlamadasDeGetRestraint++;
        var existe = ModeloFalsoDeFuerzas.Puntos.ContainsKey(Name) || ModeloFalsoDeFuerzas.Barras.Any(b => b.NudoI == Name || b.NudoJ == Name);

        if (!existe)
        {
            return 1;
        }

        Value = (ModeloFalsoDeClaros.Apoyos.TryGetValue(Name, out var r) ? r : new bool[6]).ToArray();
        return 0;
    }
}

public partial class wPropFrame
{
    int cPropFrame.GetISection(string Name, ref string FileName, ref string MatProp, ref double T3, ref double T2, ref double Tf, ref double Tw, ref double T2b,
        ref double Tfb, ref int Color, ref string Notes, ref string GUID)
    {
        ModeloFalsoDeClaros.LlamadasDeGetISection++;
        var s = ModeloFalsoDeFuerzas.Secciones.FirstOrDefault(x => x.Nombre == Name && x.Tipo == eFramePropType.I);

        if (s is null)
        {
            return 1;
        }

        var l = ModeloFalsoDeFuerzas.L;
        MatProp = s.Material;
        (T3, T2, T2b) = (s.T3 * l, s.T2 * l, s.T2 * l);
        (Tf, Tw, Tfb) = (1.1 * l, 0.6 * l, 1.1 * l);
        Notes = s.Notas;
        return 0;
    }
}
