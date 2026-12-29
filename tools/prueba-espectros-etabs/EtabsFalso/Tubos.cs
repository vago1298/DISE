namespace ETABSv1;

// ============================================================================
//  LOS TUBOS RECTANGULARES Y CUADRADOS (OR, HSS) EN EL ETABS DE PRUEBA
//
//  Lo que lee la macro «LEER VIGAS DE ETABS (LO MÁS CRÍTICO)» del libro VIGA HSS - NTC 2023 (su módulo
//  ETABS_VigasOR, LeerVigasOR_ETABS): si una sección es un tubo y sus medidas (PropFrame.GetTube: el
//  peralte T3, el ancho T2, el espesor de los patines Tf y el de las almas Tw), para encontrar su perfil
//  en la hoja IMCA5. La firma es la de la API de ETABS (nombres, orden y ByRef de los parámetros), como
//  en Api.cs, Resultados.cs y Acero.cs, y la clase la implementa de forma EXPLÍCITA. Como en ETABS, un
//  nombre que no es de un tubo regresa 1, y las medidas salen en las unidades actuales.
//
//  El tipo de la sección es el de ETABS para los tubos (eFramePropType.Box = 6); la enumeración de
//  Resultados.cs no lo nombra, y no se toca por esto. Es parte del ETABS de prueba (ETABSv1) y no de la
//  librería común de prueba (CsiApiFalso, que compila solo Api.cs y Resultados.cs): no escribe el
//  prefijo del espacio de nombres en ningún lado.
// ============================================================================

public partial interface cPropFrame
{
    int GetTube(string Name, ref string FileName, ref string MatProp, ref double T3, ref double T2, ref double Tf, ref double Tw, ref int Color,
        ref string Notes, ref string GUID);
}

/// <summary>Los espesores de los tubos del modelo de prueba; sus medidas exteriores (T3 y T2) son las de su sección.</summary>
public static class ModeloFalsoDeTubos
{
    /// <summary>El tipo de sección de ETABS de un tubo rectangular o cuadrado (Box).</summary>
    public const eFramePropType Tubo = (eFramePropType)6;

    /// <summary>El espesor de los patines y el de las almas de cada tubo, en cm.</summary>
    public static Dictionary<string, (double Tf, double Tw)> Espesores { get; } = new(StringComparer.Ordinal);

    /// <summary>Cuántas veces se pidió GetTube (para la prueba).</summary>
    public static int Llamadas { get; internal set; }

    public static void Reiniciar()
    {
        Espesores.Clear();
        Llamadas = 0;
    }
}

public partial class wPropFrame
{
    int cPropFrame.GetTube(string Name, ref string FileName, ref string MatProp, ref double T3, ref double T2, ref double Tf, ref double Tw, ref int Color,
        ref string Notes, ref string GUID)
    {
        ModeloFalsoDeTubos.Llamadas++;
        var s = ModeloFalsoDeFuerzas.Secciones.FirstOrDefault(x => x.Nombre == Name && x.Tipo == ModeloFalsoDeTubos.Tubo);

        if (s is null || !ModeloFalsoDeTubos.Espesores.TryGetValue(Name, out var e))
        {
            return 1;
        }

        var l = ModeloFalsoDeFuerzas.L;
        MatProp = s.Material;
        (T3, T2, Tf, Tw) = (s.T3 * l, s.T2 * l, e.Tf * l, e.Tw * l);
        Notes = s.Notas;
        return 0;
    }
}
