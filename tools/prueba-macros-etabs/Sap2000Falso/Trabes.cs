namespace SAP2000v1;

// ============================================================================
//  LAS TRABES DE CONCRETO EN EL SAP2000 DE PRUEBA (ver SAP2000v1.csproj)
//
//  Lo que piden con SAP2000 «DISEÑAR TODAS LAS TRABES» y «DISEÑAR TRABE» de CadLink (CadLinkTrabes.bas) además
//  de lo de las vigas de acero (Acero.cs): las medidas y las notas de una sección rectangular
//  (PropFrame.GetRectangle, la firma de la API de SAP2000, la misma que en ETABS). Las secciones son las de
//  ModeloSapDeAcero (en cm); salen en las unidades actuales.
// ============================================================================

public partial interface cPropFrame
{
    int GetRectangle(string Name, ref string FileName, ref string MatProp, ref double T3, ref double T2, ref int Color, ref string Notes, ref string GUID);
}

public partial class wPropFrame
{
    int cPropFrame.GetRectangle(string Name, ref string FileName, ref string MatProp, ref double T3, ref double T2, ref int Color, ref string Notes, ref string GUID)
    {
        var s = ModeloSapDeAcero.Secciones.FirstOrDefault(x => x.Nombre == Name);

        if (s is null || s.Tipo != eFramePropType.Rectangular)
        {
            return 1;
        }

        (FileName, MatProp, T3, T2, Color, Notes, GUID) = (string.Empty, s.Material, s.T3 * ModeloSapDeAcero.L, s.T2 * ModeloSapDeAcero.L, 0, s.Notas, string.Empty);
        return 0;
    }
}
