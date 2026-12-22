namespace CadLink.Etabs;

/// <summary>
/// Carga funciones de espectro de respuesta en ETABS o SAP2000 (las dos OAPI tienen la misma
/// llamada: <c>SapModel.Func.FuncRS.SetUser(Name, NumberItems, ref Period(), ref Value(),
/// DampRatio)</c>). Si la funcion ya existe, se reemplaza con los valores nuevos.
/// </summary>
/// <remarks>
/// Las ordenadas van en g, como en los archivos de texto del libro de sismo: en el caso de
/// carga de espectro, el factor de escala es la gravedad en las unidades del modelo (9.81 m/s²
/// en kN-m o tonf-m). No se crean ni se cambian casos de carga: solo las funciones.
/// </remarks>
public static class EspectrosCsi
{
    /// <summary>Resultado de cada funcion: nombre y si se cargo (con el mensaje si no).</summary>
    public sealed record Resultado(string Funcion, bool Ok, string Mensaje);

    public static List<Resultado> Enviar(EtabsConnection cx,
        IEnumerable<(string Nombre, double[] Periodos, double[] Ordenadas)> funciones, double amortiguamiento = 0.05)
    {
        var res = new List<Resultado>();
        var func = Com.Get(cx.SapModel, "Func");
        var rs = Com.Get(func, "FuncRS");

        foreach (var (nombre, t, a) in funciones)
        {
            if (t.Length != a.Length || t.Length < 2)
            {
                res.Add(new Resultado(nombre, false, "sin puntos suficientes"));
                continue;
            }

            try
            {
                var periodos = (double[])t.Clone();
                var valores = (double[])a.Clone();
                var args = new object?[] { nombre, periodos.Length, periodos, valores, amortiguamiento };
                var ret = Com.Call(rs, "SetUser", args, 2, 3);
                var codigo = ret is int i ? i : Convert.ToInt32(ret ?? 0, System.Globalization.CultureInfo.InvariantCulture);
                res.Add(codigo == 0
                    ? new Resultado(nombre, true, $"{periodos.Length} puntos")
                    : new Resultado(nombre, false, $"{cx.NombreDelDestino} devolvió {codigo} (¿modelo bloqueado? desbloquéalo)"));
            }
            catch (Exception ex) when (ex is EtabsException or System.Runtime.InteropServices.COMException or InvalidCastException
                                           or FormatException or System.Reflection.TargetInvocationException)
            {
                res.Add(new Resultado(nombre, false, ex.Message));
            }
        }

        return res;
    }
}
