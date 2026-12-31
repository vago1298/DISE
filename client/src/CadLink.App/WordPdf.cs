using System.Runtime.InteropServices;

namespace CadLink.App;

/// <summary>
/// El PDF de la memoria, hecho por Word a partir del Word que arma CadLink.
/// </summary>
/// <remarks>
/// <para>
/// Lo hace Word (si esta instalado) para que el PDF sea exactamente el Word de la memoria: su
/// formato, encabezados, pies, numeros de pagina y el indice con sus paginas. Antes de
/// exportar se actualizan todos los campos (el indice, el de figuras y el nombre del proyecto
/// del encabezado, REF NOM), que es lo que Word pregunta al abrir el documento; asi el PDF no
/// sale con el indice vacio.
/// </para>
/// <para>
/// Word se abre escondido en su propio hilo STA (los programas de Office esperan llamadas desde
/// un hilo asi) y se cierra al terminar; si el usuario ya tenia Word abierto con otros
/// documentos, esos no se tocan.
/// </para>
/// </remarks>
public static class WordPdf
{
    /// <summary>Hay Word en la PC.</summary>
    public static bool HayWord => Type.GetTypeFromProgID("Word.Application") is not null;

    /// <summary>Convierte el .docx en PDF. Devuelve null si salio bien, o el motivo.</summary>
    public static Task<string?> ConvertirAsync(string docx, string pdf)
    {
        var tcs = new TaskCompletionSource<string?>();
        var hilo = new Thread(() =>
        {
            try
            {
                tcs.SetResult(Convertir(docx, pdf));
            }
            catch (Exception ex)
            {
                tcs.SetResult("Word no pudo hacer el PDF: " + ex.Message);
            }
        })
        {
            IsBackground = true,
            Name = "CadLink: PDF con Word",
        };
        hilo.SetApartmentState(ApartmentState.STA);
        hilo.Start();
        return tcs.Task;
    }

    private static string? Convertir(string docx, string pdf)
    {
        var tipo = Type.GetTypeFromProgID("Word.Application");

        if (tipo is null)
        {
            return "No hay Word instalado.";
        }

        object? appWord = null;
        object? docWord = null;

        try
        {
            appWord = Activator.CreateInstance(tipo);

            if (appWord is null)
            {
                return "No se pudo abrir Word.";
            }

            dynamic word = appWord;
            word.Visible = false;

            // 0 = wdAlertsNone: sin preguntas («¿actualizar los campos?», «¿guardar?»).
            word.DisplayAlerts = 0;

            // FileName, ConfirmConversions, ReadOnly, AddToRecentFiles.
            docWord = (object)word.Documents.Open(docx, false, true, false);
            dynamic doc = docWord;

            // Los campos de todo el documento (cuerpo, encabezados, pies, cuadros de texto);
            // despues de paginar, el indice y el de figuras con sus numeros de pagina; y otra vez
            // los campos, que ya ven las paginas finales.
            ActualizarCampos(doc);
            doc.Repaginate();

            for (var i = 1; i <= (int)doc.TablesOfContents.Count; i++)
            {
                doc.TablesOfContents.Item(i).Update();
            }

            for (var i = 1; i <= (int)doc.TablesOfFigures.Count; i++)
            {
                doc.TablesOfFigures.Item(i).Update();
            }

            ActualizarCampos(doc);

            if (File.Exists(pdf))
            {
                File.Delete(pdf);
            }

            // OutputFileName, ExportFormat (17 = PDF), OpenAfterExport, OptimizeFor (0 = para
            // imprimir), Range (0 = todo), From, To, Item (0 = el contenido), IncludeDocProps,
            // KeepIRM, CreateBookmarks (1 = marcadores de los titulos), DocStructureTags,
            // BitmapMissingFonts, UseISO19005_1. Las imagenes: «para imprimir» no las baja como «para
            // pantalla», y el Word de CadLink lleva «no comprimir imagenes» (doNotAutoCompressPictures en
            // settings.xml), asi que Word no las recomprime a 220 ppp; los calculos de Excel que van como
            // dibujo (EMF) pasan al PDF como texto y trazos.
            doc.ExportAsFixedFormat(pdf, 17, false, 0, 0, 1, 1, 0, true, true, 1, true, true, false);
            return File.Exists(pdf) ? null : "Word no entregó el PDF.";
        }
        catch (COMException ex)
        {
            return "Word no pudo hacer el PDF: " + ex.Message;
        }
        catch (Microsoft.CSharp.RuntimeBinder.RuntimeBinderException ex)
        {
            return "Word no pudo hacer el PDF: " + ex.Message;
        }
        catch (IOException ex)
        {
            return "No se pudo escribir el PDF (¿está abierto en otro programa?): " + ex.Message;
        }
        catch (UnauthorizedAccessException ex)
        {
            return "No se pudo escribir el PDF: " + ex.Message;
        }
        finally
        {
            try
            {
                // 0 = wdDoNotSaveChanges: el Word de la memoria no se toca.
                if (docWord is not null)
                {
                    ((dynamic)docWord).Close(0);
                }

                // Solo se cierra Word si no tiene otros documentos abiertos (los del usuario).
                if (appWord is not null && (int)((dynamic)appWord).Documents.Count == 0)
                {
                    ((dynamic)appWord).Quit(0);
                }
            }
            catch (COMException)
            {
            }
            catch (Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
            {
            }

            if (docWord is not null)
            {
                Marshal.FinalReleaseComObject(docWord);
            }

            if (appWord is not null)
            {
                Marshal.FinalReleaseComObject(appWord);
            }
        }
    }

    private static void ActualizarCampos(dynamic doc)
    {
        foreach (object parte in doc.StoryRanges)
        {
            object? r = parte;

            while (r is not null)
            {
                dynamic rango = r;

                try
                {
                    rango.Fields.Update();
                }
                catch (COMException)
                {
                    // Una parte sin campos o que no se deja actualizar no detiene a las demas.
                }

                r = (object?)rango.NextStoryRange;
            }
        }
    }
}
