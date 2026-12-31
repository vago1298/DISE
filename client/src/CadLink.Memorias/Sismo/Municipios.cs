using System.Text.Json;

namespace CadLink.Memorias.Sismo;

// ============================================================================
//  LOS MUNICIPIOS DE PRODISIS 4: ESCOGER EL SITIO POR ESTADO Y MUNICIPIO
//
//  «Puedes agregar los municipios de todo México así como tiene PRODISIS, que primero pones el estado y luego filtra por
//  municipios de ese estado» (el usuario, ronda 17).
//
//  PRODISIS (ventana frmUbicacion, pestaña de municipios) llena el combo de estados con peligro::estados (32), al escoger
//  uno pone en el de municipios peligro::municST[estado], y al aceptar toma las coordenadas de peligro::xxsM y
//  peligro::yysM (interpolaAceleracion::leeCoordenadas: el indice es la suma de los municipios de los estados anteriores
//  mas el del municipio). Esas listas estan escritas dentro de PRODISIS.exe; aqui van tal cual, en
//  Sismo/prodisis-municipios.json: 32 estados y 2 463 municipios con su longitud y su latitud (4 decimales, como en
//  PRODISIS). Ejemplo: Oaxaca, Oaxaca De Juárez → lon −96.7242, lat 17.0646.
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>Los estados y municipios de PRODISIS 4 con sus coordenadas (ver el encabezado del archivo).</summary>
public static class Municipios
{
    private const string Recurso = "CadLink.Memorias.Sismo.prodisis-municipios.json";

    private static readonly Lazy<string> Leido = new(() =>
    {
        using var s = typeof(Municipios).Assembly.GetManifestResourceStream(Recurso)
                      ?? throw new InvalidOperationException("Falta el recurso " + Recurso + " en CadLink.Memorias (Sismo/prodisis-municipios.json en el .csproj).");
        using var r = new StreamReader(s);
        return r.ReadToEnd();
    }, LazyThreadSafetyMode.ExecutionAndPublication);

    private static readonly Lazy<IReadOnlyList<(string Estado, IReadOnlyList<(string Municipio, double Lon, double Lat)> Municipios)>> Lista = new(() =>
    {
        using var d = JsonDocument.Parse(Leido.Value);
        return d.RootElement.GetProperty("estados").EnumerateArray()
            .Select(e => (e[0].GetString()!, (IReadOnlyList<(string, double, double)>)e[1].EnumerateArray()
                .Select(m => (m[0].GetString()!, m[1].GetDouble(), m[2].GetDouble())).ToList()))
            .ToList();
    }, LazyThreadSafetyMode.ExecutionAndPublication);

    /// <summary>El JSON para la pagina: {"fuente": ..., "estados": [[estado, [[municipio, lon, lat], ...]], ...]}.</summary>
    public static string Json => Leido.Value;

    /// <summary>Los 32 estados, en el orden de PRODISIS, con sus municipios.</summary>
    public static IReadOnlyList<(string Estado, IReadOnlyList<(string Municipio, double Lon, double Lat)> Municipios)> Estados => Lista.Value;

    /// <summary>Las coordenadas de un municipio de un estado (como los escribe PRODISIS, sin distinguir mayusculas), o null.</summary>
    public static (double Lon, double Lat)? Coordenadas(string estado, string municipio)
    {
        foreach (var (nombre, lista) in Estados)
        {
            if (!string.Equals(nombre, estado.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            foreach (var (mun, lon, lat) in lista)
            {
                if (string.Equals(mun, municipio.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    return (lon, lat);
                }
            }
        }

        return null;
    }
}
