using System.Text.Json;

namespace CadLink.Revit.Nucleo;

/// <summary>
/// EL ENLACE EN VIVO, CadLink → Revit: al guardar, CadLink escribe TODAS sus secciones en un archivo
/// fijo de la carpeta del usuario; el complemento de Revit, con el enlace encendido, lo vigila y rehace
/// el armado y los cortes SOLO de las secciones que cambiaron. Por archivo y no por red: no abre
/// puertos, no lo bloquea un firewall y funciona aunque Revit se abra despues que CadLink.
/// </summary>
public static class EnlaceEnVivo
{
    /// <summary>La carpeta que se vigila.</summary>
    public static string Carpeta => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CadLink", "enlace");

    public const string NombreArchivo = "en-vivo" + ArchivoArmado.Extension;

    public static string Ruta => Path.Combine(Carpeta, NombreArchivo);

    /// <summary>
    /// Lo escribe ENTERO de una vez: a un temporal y despues se cambia por el de antes. Asi Revit nunca
    /// lee un archivo a medias.
    /// </summary>
    public static void Escribir(ArchivoArmadoJson archivo, string? ruta = null)
    {
        ruta ??= Ruta;
        Directory.CreateDirectory(Path.GetDirectoryName(ruta)!);
        var temporal = ruta + ".tmp";
        File.WriteAllText(temporal, ArchivoArmado.ATexto(archivo));
        File.Move(temporal, ruta, true);
    }

    /// <summary>Lo lee; si CadLink lo esta escribiendo, reintenta unas veces. Null si no se pudo.</summary>
    public static ArchivoArmadoJson? Leer(string? ruta = null)
    {
        ruta ??= Ruta;

        for (var i = 0; i < 6; i++)
        {
            try
            {
                return File.Exists(ruta) ? ArchivoArmado.DeTexto(File.ReadAllText(ruta)) : null;
            }
            catch (IOException)
            {
                Thread.Sleep(150);
            }
            catch (InvalidDataException)
            {
                Thread.Sleep(150);
            }
        }

        return null;
    }

    /// <summary>La huella de cada seccion: su contenido entero, por su ID.</summary>
    public static Dictionary<string, string> Huellas(ArchivoArmadoJson? archivo)
    {
        var res = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var a in archivo?.Armados ?? new List<ArmadoJson>())
        {
            if (a.Id.Trim().Length > 0)
            {
                res[a.Id.Trim()] = JsonSerializer.Serialize(a);
            }
        }

        return res;
    }

    /// <summary>Las secciones que cambiaron o son nuevas. Las que se quitaron en CadLink no se tocan en Revit.</summary>
    public static HashSet<string> Cambiadas(IReadOnlyDictionary<string, string> antes, IReadOnlyDictionary<string, string> ahora)
    {
        var res = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (id, huella) in ahora)
        {
            if (!antes.TryGetValue(id, out var vieja) || vieja != huella)
            {
                res.Add(id);
            }
        }

        return res;
    }
}
