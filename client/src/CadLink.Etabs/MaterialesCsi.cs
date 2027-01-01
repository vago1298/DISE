namespace CadLink.Etabs;

// ============================================================================
//  EL TIPO DE CADA MATERIAL DEL MODELO (RONDA 25)
//
//  Las vistas del modelo de la memoria (2.1.1 y 2.2.1) pintan cada pieza de lo que es: concreto, mamposteria, acero o madera. El
//  lector ya trae el NOMBRE del material de cada seccion y de cada propiedad de area (ElementoEtabs.Material, el MatProp de las
//  llamadas de las secciones); aqui se pregunta su TIPO, una vez por material: PropMaterial.GetTypeOAPI(Name, ref MatType, ref
//  SymType) en ETABS y SAP2000 (eMatType: 1 acero, 2 concreto, 3 sin diseño, 4 aluminio, 5 laminado en frio, 6 varilla, 7 presfuerzo,
//  8 mamposteria); si la version no lo tiene, GetMaterial(Name, ref MatType, ref Color, ref Notes, ref GUID).
//
//  Es aparte de EtabsReader.Leer a proposito: no cambia lo que lee el plano ni sus avisos. Un material que no responde se deja sin
//  tipo (la vista lo decide por su nombre, Vista3D/ModeloParaVistas.De): nada de esto tumba la lectura.
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>Los tipos de los materiales del modelo (ver el encabezado del archivo).</summary>
public static class MaterialesCsi
{
    /// <summary>El eMatType de cada material que respondio (por su nombre); los que no, no estan.</summary>
    public static Dictionary<string, int> Tipos(EtabsConnection cx, IEnumerable<string> nombres)
    {
        ArgumentNullException.ThrowIfNull(cx);
        ArgumentNullException.ThrowIfNull(nombres);
        var res = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        object? prop;

        try
        {
            prop = Com.TryGet(cx.SapModel, "PropMaterial");
        }
        catch (Exception ex) when (ex is MissingMethodException or InvalidOperationException or System.Runtime.InteropServices.COMException
                                       or System.Reflection.TargetInvocationException or EtabsException)
        {
            return res;
        }

        if (prop is null)
        {
            return res;
        }

        foreach (var nombre in nombres.Where(n => !string.IsNullOrWhiteSpace(n)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (Tipo(prop, nombre) is { } t)
            {
                res[nombre] = t;
            }
        }

        return res;
    }

    private static int? Tipo(object prop, string nombre)
    {
        try
        {
            object?[] a = { nombre, 0, 0 };

            if (Com.CallRet(prop, "GetTypeOAPI", a, 1, 2) == 0)
            {
                return Convert.ToInt32(a[1], System.Globalization.CultureInfo.InvariantCulture);
            }
        }
        catch (Exception ex) when (ex is MissingMethodException or InvalidOperationException or System.Runtime.InteropServices.COMException
                                       or System.Reflection.TargetInvocationException or InvalidCastException or FormatException or OverflowException)
        {
            // Se intenta con GetMaterial.
        }

        try
        {
            object?[] a = { nombre, 0, 0, string.Empty, string.Empty };

            if (Com.CallRet(prop, "GetMaterial", a, 1, 2, 3, 4) == 0)
            {
                return Convert.ToInt32(a[1], System.Globalization.CultureInfo.InvariantCulture);
            }
        }
        catch (Exception ex) when (ex is MissingMethodException or InvalidOperationException or System.Runtime.InteropServices.COMException
                                       or System.Reflection.TargetInvocationException or InvalidCastException or FormatException or OverflowException)
        {
            // Sin tipo: la vista lo decide por el nombre.
        }

        return null;
    }
}
