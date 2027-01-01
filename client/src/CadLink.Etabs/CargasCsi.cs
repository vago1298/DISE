using System.Globalization;

namespace CadLink.Etabs;

// ============================================================================
//  LOS ESTADOS DE CARGA Y LAS COMBINACIONES DEL MODELO, PARA 2.1.2 DE LA MEMORIA (RONDA 26)
//
//  «En 2.1.2 pon mis estados de carga y combinaciones de ETABS o SAP en Word así como viene mi memoria de cálculo de ejemplo». Lo lee
//  el boton «Agregar vistas del modelo» con la misma conexion con que lee el modelo (ETABS o SAP2000: las dos APIs tienen estas
//  llamadas con los mismos nombres):
//    cLoadPatterns.GetNameList(ref NumberNames, ref MyName)
//    cLoadPatterns.GetLoadType(Name, ref eLoadPatternType MyType)
//    cLoadPatterns.GetSelfWTMultiplier(Name, ref SelfWTMultiplier)
//    cLoadCases.GetNameList(ref NumberNames, ref MyName, eLoadCaseType CaseType = 0)
//    cLoadCases.GetTypeOAPI(Name, ref eLoadCaseType CaseType, ref int SubType)
//    cCombo.GetNameList(ref NumberNames, ref MyName);  cCombo.GetTypeOAPI(name, ref int ComboType)
//    cCombo.GetCaseList(Name, ref NumberItems, ref eCNameType[] CNameType, ref string[] CName, ref double[] SF)
//  (las mismas firmas que ya usa FuerzasEtabs para los casos y las combinaciones). Nada de esto depende de las unidades (tipos,
//  multiplicadores y factores no tienen): no se cambian las del usuario. Lo que no responda se anota en Avisos, en español, y lo
//  demas se lee igual: un patron sin multiplicador va sin el, un caso sin tipo va sin tipo, una combinacion sin terminos va vacia.
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>Un patron de carga leido: su nombre, su eLoadPatternType (0 si no respondio) y su multiplicador de peso propio.</summary>
public sealed record PatronCsi(string Nombre, int Tipo, double? PesoPropio);

/// <summary>Un caso de analisis leido: su nombre, su eLoadCaseType (0 si no respondio) y su subtipo.</summary>
public sealed record CasoCsi(string Nombre, int Tipo, int SubTipo);

/// <summary>Un termino de una combinacion: el caso o la combinacion que suma y su factor.</summary>
public sealed record TerminoCsi(string Nombre, bool EsCombinacion, double Factor);

/// <summary>Una combinacion leida: su nombre, su tipo (eCType; −1 si no respondio) y sus terminos.</summary>
public sealed record CombinacionCsi(string Nombre, int Tipo, IReadOnlyList<TerminoCsi> Terminos);

/// <summary>Lo definido en el modelo abierto (ver el encabezado del archivo).</summary>
public sealed class CargasCsi
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public List<PatronCsi> Patrones { get; } = new();

    public List<CasoCsi> Casos { get; } = new();

    public List<CombinacionCsi> Combinaciones { get; } = new();

    /// <summary>Lo que no se pudo leer, en español.</summary>
    public List<string> Avisos { get; } = new();

    /// <summary>Lee los patrones, los casos y las combinaciones del modelo de la conexion.</summary>
    public static CargasCsi Leer(EtabsConnection cx)
    {
        ArgumentNullException.ThrowIfNull(cx);
        return Leer(cx.SapModel, cx.NombreDelDestino);
    }

    /// <summary>Lo mismo, del SapModel de ETABS o SAP2000 («programa» para los avisos).</summary>
    public static CargasCsi Leer(object sapModel, string programa = "ETABS")
    {
        ArgumentNullException.ThrowIfNull(sapModel);
        var r = new CargasCsi();
        r.LeerPatrones(sapModel, programa);
        r.LeerCasos(sapModel, programa);
        r.LeerCombinaciones(sapModel, programa);
        return r;
    }

    private void LeerPatrones(object sap, string programa)
    {
        var lp = Objeto(sap, "LoadPatterns", programa);

        if (lp is null)
        {
            return;
        }

        var nombres = Nombres(lp, "LoadPatterns", programa);
        var sinTipo = new List<string>();
        var sinPeso = new List<string>();

        foreach (var n in nombres)
        {
            var tipo = Llamar(lp, "GetLoadType", n) is { Codigo: 0 } t ? Entero(Valor(t, "MyType")) : (int?)null;
            var peso = Llamar(lp, "GetSelfWTMultiplier", n) is { Codigo: 0 } p ? Numero(Valor(p, "SelfWTMultiplier")) : null;

            if (tipo is null)
            {
                sinTipo.Add(n);
            }

            if (peso is null)
            {
                sinPeso.Add(n);
            }

            Patrones.Add(new PatronCsi(n, tipo ?? 0, peso));
        }

        if (sinTipo.Count > 0)
        {
            Avisos.Add($"{programa} no dio el tipo de {Lista(sinTipo)} (LoadPatterns.GetLoadType).");
        }

        if (sinPeso.Count > 0)
        {
            Avisos.Add($"{programa} no dio el multiplicador de peso propio de {Lista(sinPeso)} (LoadPatterns.GetSelfWTMultiplier).");
        }
    }

    private void LeerCasos(object sap, string programa)
    {
        var lc = Objeto(sap, "LoadCases", programa);

        if (lc is null)
        {
            return;
        }

        var sinTipo = new List<string>();

        foreach (var n in Nombres(lc, "LoadCases", programa))
        {
            if (Llamar(lc, "GetTypeOAPI", n) is { Codigo: 0 } t && Entero(Valor(t, "CaseType")) is { } tipo)
            {
                Casos.Add(new CasoCsi(n, tipo, Entero(Valor(t, "SubType")) ?? 0));
            }
            else
            {
                sinTipo.Add(n);
                Casos.Add(new CasoCsi(n, 0, 0));
            }
        }

        if (sinTipo.Count > 0)
        {
            Avisos.Add($"{programa} no dio el tipo de los casos {Lista(sinTipo)} (LoadCases.GetTypeOAPI).");
        }
    }

    private void LeerCombinaciones(object sap, string programa)
    {
        var rc = Objeto(sap, "RespCombo", programa);

        if (rc is null)
        {
            return;
        }

        foreach (var n in Nombres(rc, "RespCombo", programa))
        {
            var tipo = Llamar(rc, "GetTypeOAPI", n, "name") is { Codigo: 0 } t ? Entero(Valor(t, "ComboType")) ?? -1 : -1;
            var terminos = new List<TerminoCsi>();

            if (Llamar(rc, "GetCaseList", n) is { Codigo: 0 } cl)
            {
                var tipos = Enteros(Valor(cl, "CNameType"));
                var nombres = Com.AsStrings(Valor(cl, "CName"));
                var factores = Com.AsDoubles(Valor(cl, "SF"));

                for (var i = 0; i < nombres.Length; i++)
                {
                    terminos.Add(new TerminoCsi(nombres[i] ?? string.Empty, i < tipos.Length && tipos[i] == 1, i < factores.Length ? factores[i] : 0));
                }
            }
            else
            {
                Avisos.Add($"{programa} no dio los términos de la combinación «{n}» (RespCombo.GetCaseList).");
            }

            Combinaciones.Add(new CombinacionCsi(n, tipo, terminos));
        }
    }

    // ------------------------------------------------------------------ el enlace tardio

    private object? Objeto(object sap, string propiedad, string programa)
    {
        try
        {
            if (Com.TryGet(sap, propiedad) is { } o)
            {
                return o;
            }
        }
        catch (Exception ex) when (EsFallo(ex))
        {
            Avisos.Add($"{programa} no respondió al pedir {propiedad}: {ex.Message}");
            return null;
        }

        Avisos.Add($"El modelo de {programa} no expone {propiedad}: no se leyó.");
        return null;
    }

    private string[] Nombres(object o, string que, string programa)
    {
        var r = Llamar(o, "GetNameList", null);

        if (r is not { Codigo: 0 })
        {
            Avisos.Add($"{programa} no dio la lista de {que} ({que}.GetNameList).");
            return Array.Empty<string>();
        }

        return Com.AsStrings(Valor(r, "MyName")).Where(x => !string.IsNullOrEmpty(x)).ToArray();
    }

    private RespuestaOapi? Llamar(object o, string metodo, string? nombre, string parametro = "Name")
    {
        try
        {
            return nombre is null ? Com.CallConNombres(o, metodo) : Com.CallConNombres(o, metodo, (parametro, 0, nombre));
        }
        catch (Exception ex) when (EsFallo(ex))
        {
            Avisos.Add($"Falló {metodo}{(nombre is null ? string.Empty : $" de «{nombre}»")}: {ex.Message}");
            return null;
        }
    }

    private static object? Valor(RespuestaOapi r, string nombre) => r.Salidas.TryGetValue(nombre, out var v) ? v : null;

    private static int? Entero(object? v)
    {
        try
        {
            return v is null ? null : Convert.ToInt32(v, Inv);
        }
        catch (Exception ex) when (ex is InvalidCastException or FormatException or OverflowException)
        {
            return null;
        }
    }

    private static double? Numero(object? v)
    {
        try
        {
            return v is null ? null : Convert.ToDouble(v, Inv);
        }
        catch (Exception ex) when (ex is InvalidCastException or FormatException or OverflowException)
        {
            return null;
        }
    }

    private static int[] Enteros(object? v) => v switch
    {
        int[] e => e,
        System.Array a => a.Cast<object?>().Select(x => x is null ? 0 : Convert.ToInt32(x, Inv)).ToArray(),
        _ => Array.Empty<int>(),
    };

    private static string Lista(List<string> n) =>
        n.Count <= 4 ? "«" + string.Join("», «", n) + "»" : "«" + string.Join("», «", n.Take(4)) + $"» y {(n.Count - 4).ToString(Inv)} más";

    private static bool EsFallo(Exception ex) =>
        ex is System.Runtime.InteropServices.COMException or MissingMemberException or System.Reflection.TargetException
            or System.Reflection.TargetInvocationException or InvalidCastException or ArgumentException or FormatException or OverflowException
            or InvalidOperationException or EtabsException;
}
