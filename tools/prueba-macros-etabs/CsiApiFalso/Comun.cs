namespace CSiAPIv1;

// ============================================================================
//  LO QUE LA LIBRERIA COMUN DE PRUEBA TIENE DE MAS: SAP2000 (ver CSiAPIv1.csproj)
//
//  La libreria comun de CSI sirve a todos sus programas, asi que su Helper entrega SAP2000 si se le
//  pide con el ProgID de SAP2000 («CSI.SAP2000.API.SapObject»). Aqui esta esa sesion: el mismo modelo
//  de prueba que la de ETABS (las mismas tablas y unidades del Simulador), con el nombre, la version y
//  el archivo (.SDB) de SAP2000, para que la prueba vea que CadLink le hablo a SAP2000 con esta libreria.
//  Se anota cada ProgID que se le pide a GetObject (Pedidos).
// ============================================================================

/// <summary>SAP2000 en la libreria comun de prueba.</summary>
public static class SimuladorComun
{
    public const string ProgIdSap2000 = "CSI.SAP2000.API.SapObject";

    /// <summary>SAP2000 abierto (por omision, cerrado).</summary>
    public static bool Sap2000Abierto { get; set; }

    /// <summary>El modelo que tiene abierto el SAP2000 del usuario.</summary>
    public static string ModeloDeSap2000 { get; set; } = @"C:\Modelos\Nave de prueba.SDB";

    /// <summary>Los ProgID que se le pidieron a GetObject del Helper, en orden.</summary>
    public static List<string> Pedidos { get; } = new();

    internal static bool Atiende(string typeName) => typeName == ProgIdSap2000 && Sap2000Abierto;

    internal static cOAPI Sesion() =>
        new wOAPI(new wSapModel(ModeloDeSap2000) { NombreDelPrograma = "SAP2000 (prueba)", VersionDelPrograma = "26.0.0" });

    public static void Reiniciar()
    {
        Sap2000Abierto = false;
        ModeloDeSap2000 = @"C:\Modelos\Nave de prueba.SDB";
        Pedidos.Clear();
    }
}
