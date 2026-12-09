using System.Text;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using CadLink.Revit.Nucleo;

namespace CadLink.Revit;

/// <summary>
/// El boton <b>Enlace en vivo</b>: lo enciende o lo apaga. Encendido, cada vez que CadLink GUARDA,
/// Revit rehace solo el armado -y los cortes que ya existan- de las secciones que cambiaron.
/// </summary>
/// <remarks>
/// Revit solo deja tocar el modelo desde su propio hilo. El aviso de que el archivo cambio llega en
/// otro hilo (FileSystemWatcher), asi que solo levanta un <see cref="ExternalEvent"/>; Revit lo
/// ejecuta en cuanto esta libre -no en medio de un comando ni con un cuadro abierto-.
/// </remarks>
[Transaction(TransactionMode.Manual)]
public sealed class ComandoEnlaceEnVivo : IExternalCommand
{
    /// <summary>El boton de la cinta, para cambiarle el texto al encender y apagar.</summary>
    internal static PushButton? Boton { get; set; }

    private static FileSystemWatcher? _vigia;
    private static ExternalEvent? _evento;
    private static Manejador? _manejador;

    public static bool Encendido => _vigia is not null;

    public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
    {
        if (Encendido)
        {
            Apagar();
            TaskDialog.Show("CadLink", "Enlace en vivo APAGADO.\n\nLos cambios de CadLink ya no llegan solos a Revit.");
            return Result.Succeeded;
        }

        try
        {
            _manejador ??= new Manejador();
            _evento ??= ExternalEvent.Create(_manejador);

            // Lo de AHORA es la base: no se rehace nada al encender, solo lo que cambie despues.
            _manejador.Base = EnlaceEnVivo.Huellas(EnlaceEnVivo.Leer());

            Directory.CreateDirectory(EnlaceEnVivo.Carpeta);
            _vigia = new FileSystemWatcher(EnlaceEnVivo.Carpeta, EnlaceEnVivo.NombreArchivo)
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size
            };
            _vigia.Changed += (_, _) => Avisar();
            _vigia.Created += (_, _) => Avisar();
            _vigia.Renamed += (_, _) => Avisar();
            _vigia.EnableRaisingEvents = true;

            if (Boton is not null)
            {
                Boton.ItemText = "Enlace\nENCENDIDO";
            }
        }
        catch (Exception e)
        {
            Apagar();
            message = "No se pudo encender el enlace en vivo: " + e.Message;
            return Result.Failed;
        }

        TaskDialog.Show("CadLink",
            "Enlace en vivo ENCENDIDO.\n\n"
            + "Cada vez que GUARDES en CadLink, Revit rehace solo el armado de las secciones que cambiaron "
            + "(en los tipos que ya armaste) y sus cortes y alzados si ya existen.\n\n"
            + "Lo que no esta armado no se arma solo. Un Ctrl+Z deshace cada actualizacion. "
            + "Vuelve a pulsar el boton para apagarlo.");

        return Result.Succeeded;
    }

    /// <summary>Del hilo del vigia: solo levanta el evento. Varios avisos seguidos dan una sola pasada.</summary>
    private static void Avisar()
    {
        try
        {
            _evento?.Raise();
        }
        catch (Exception)
        {
            // Revit cerrandose.
        }
    }

    internal static void Apagar()
    {
        try
        {
            if (_vigia is not null)
            {
                _vigia.EnableRaisingEvents = false;
                _vigia.Dispose();
            }
        }
        catch (Exception)
        {
            // Nada.
        }

        _vigia = null;

        if (Boton is not null)
        {
            Boton.ItemText = "Enlace\nen vivo";
        }
    }

    /// <summary>Lo que corre en el hilo de Revit.</summary>
    private sealed class Manejador : IExternalEventHandler
    {
        public Dictionary<string, string> Base { get; set; } = new(StringComparer.OrdinalIgnoreCase);

        public string GetName() => "CadLink - Enlace en vivo";

        public void Execute(UIApplication app)
        {
            // Que CadLink termine de escribir.
            Thread.Sleep(300);

            var archivo = EnlaceEnVivo.Leer();

            if (archivo is null)
            {
                return;
            }

            var ahora = EnlaceEnVivo.Huellas(archivo);
            var cambiadas = EnlaceEnVivo.Cambiadas(Base, ahora);

            if (cambiadas.Count == 0)
            {
                return;
            }

            var doc = app.ActiveUIDocument?.Document;

            if (doc is null || doc.IsFamilyDocument || doc.IsReadOnly)
            {
                return;
            }

            ActualizarEnVivo.Resultado res;

            try
            {
                res = ActualizarEnVivo.Aplicar(doc, archivo, cambiadas);
            }
            catch (Exception e)
            {
                TaskDialog.Show("CadLink", "Enlace en vivo: no se pudo actualizar.\n\n" + e.Message);
                return;
            }

            // Ya aplicado: la base es lo de ahora.
            Base = ahora;

            if (res.Tipos == 0)
            {
                return;
            }

            var sb = new StringBuilder();
            sb.Append("Enlace en vivo: se actualizo ").Append(string.Join(", ", res.Secciones)).AppendLine(".");
            sb.Append("Tipos rearmados: ").Append(res.Tipos).Append(", piezas: ").Append(res.Armado.Piezas)
              .Append(", cortes y alzados rehechos: ").Append(res.Cortes).AppendLine(".");

            if (res.Armado.Errores.Count > 0)
            {
                sb.AppendLine().AppendLine(Agrupador.Texto(res.Armado.Errores));
            }

            TaskDialog.Show("CadLink", sb.ToString());
        }
    }
}
