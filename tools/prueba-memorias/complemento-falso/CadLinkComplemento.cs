namespace CadLink.Pruebas.Falso;

// ============================================================================
//  EL COMPLEMENTO DE UBICACION FALSO DE LA SECCION [29] (ver ComplementoFalso.csproj)
//
//  Cumple el contrato (Nombre, Nota, Abrir, RespuestaEnRoca, PeriodoDeRetornoFijo, Cerrar) con numeros fijos:
//  los de Oaxaca de la especificacion (a0r 220.5875, c 614.9086, Tr 345.2091, v 22.94, d 43.87; con Tr fijo
//  128.5794, 353.1678, v 13.56, d 22.72), dentro de una caja alrededor de Mexico; fuera, null. Su contraseña de
//  prueba es «clave de prueba». Anota en registro-de-prueba.txt de la carpeta que le pasa CadLink cada vez que
//  se abre (bien o mal, sin la contraseña) y cuando se cierra, para que la prueba lo revise.
//
//  Escrito desde cero para CadLink.
// ============================================================================

public sealed class CadLinkComplemento
{
    private string? _carpeta;
    private double[]? _datos;

    public string Nombre => "Complemento de prueba";

    public string Nota => "Calculado en este equipo con el complemento de prueba";

    public string? Abrir(string carpeta, string contrasena)
    {
        _carpeta = carpeta;

        if (contrasena != "clave de prueba")
        {
            Anotar("abrir mal");
            return "Contraseña incorrecta";
        }

        Anotar("abrir bien");
        _datos = new[] { 220.5875127530962, 614.9085885820382, 345.2090884352447, 22.938285509525915, 43.86562932556652 };
        return null;
    }

    private static bool Dentro(double lon, double lat) => lon >= -118 && lon <= -86 && lat >= 14 && lat <= 33;

    public double[]? RespuestaEnRoca(double lon, double lat)
    {
        Anotar("respuesta");
        return _datos is null || !Dentro(lon, lat) ? null : (double[])_datos.Clone();
    }

    public double[]? PeriodoDeRetornoFijo(double lon, double lat, double tr) =>
        _datos is null || !Dentro(lon, lat) ? null : new[] { 128.5794, 353.1678, tr, 13.56, 22.72 };

    public void Cerrar()
    {
        if (_datos is not null)
        {
            Array.Clear(_datos);
        }

        _datos = null;
        Anotar("cerrar");
    }

    private void Anotar(string que)
    {
        if (_carpeta is not null)
        {
            File.AppendAllText(Path.Combine(_carpeta, "registro-de-prueba.txt"), que + "\n");
        }
    }
}
