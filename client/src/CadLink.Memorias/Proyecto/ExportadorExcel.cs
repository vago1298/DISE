namespace CadLink.Memorias.Proyecto;

// ============================================================================
//  EXPORTAR LAS HOJAS DE CALCULO A EXCEL
//
//  Las hojas de la memoria SON libros de Excel: exportarlas es copiarlas tal cual, con sus
//  formulas, sus macros y sus datos, a la carpeta que se elija. Se copian todos los libros
//  que usa la memoria (tambien el reporte de MDOC Viento), esten o no marcados para salir.
//
//  Se copia con FileShare.ReadWrite: funciona aunque el libro este abierto en Excel. Lo que
//  no se haya guardado en Excel no va en la copia, y la ventana lo avisa antes.
// ============================================================================

public static class ExportadorExcel
{
    /// <summary>Copia los libros de la memoria a «destino». Devuelve las rutas escritas y las que faltaron.</summary>
    public static (List<string> Copiados, List<string> Faltantes) Copiar(ProyectoMemoria p, string carpetaMemoria, string destino)
    {
        Directory.CreateDirectory(destino);
        var copiados = new List<string>();
        var faltantes = new List<string>();
        var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var s in p.Secciones)
        {
            if (s.Fuente is not { } f || string.IsNullOrWhiteSpace(f.Archivo))
            {
                continue;
            }

            var origen = ArchivoMemoria.Absoluta(carpetaMemoria, f.Archivo);

            if (!vistos.Add(origen))
            {
                continue;
            }

            if (!File.Exists(origen))
            {
                faltantes.Add(f.Archivo);
                continue;
            }

            var salida = Path.Combine(destino, Path.GetFileName(origen));

            if (string.Equals(Path.GetFullPath(salida), Path.GetFullPath(origen), StringComparison.OrdinalIgnoreCase))
            {
                copiados.Add(salida);
                continue;
            }

            using (var de = new FileStream(origen, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var a = new FileStream(salida, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                de.CopyTo(a);
            }

            copiados.Add(salida);
        }

        return (copiados, faltantes);
    }

    /// <summary>
    /// Copia una plantilla de hoja de calculo a la carpeta «hojas» de la memoria sin pisar una
    /// que ya este (si ya hay una con ese nombre, se numera: «TRABES (2).xlsm»). Devuelve la
    /// ruta relativa para guardarla en el proyecto.
    /// </summary>
    public static string CopiarPlantilla(string plantilla, string carpetaMemoria)
    {
        var carpeta = Path.Combine(carpetaMemoria, ArchivoMemoria.CarpetaHojas);
        Directory.CreateDirectory(carpeta);

        var nombre = Path.GetFileNameWithoutExtension(plantilla);
        var ext = Path.GetExtension(plantilla);
        var destino = Path.Combine(carpeta, nombre + ext);
        var n = 2;

        while (File.Exists(destino))
        {
            destino = Path.Combine(carpeta, $"{nombre} ({n++}){ext}");
        }

        File.Copy(plantilla, destino);

        // Las plantillas se instalan de solo lectura en algunas PCs; la copia del proyecto se edita.
        File.SetAttributes(destino, File.GetAttributes(destino) & ~FileAttributes.ReadOnly);
        return ArchivoMemoria.Relativa(carpetaMemoria, destino);
    }
}
