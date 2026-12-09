// RECORTES DE Autodesk.Revit.UI y Autodesk.Revit.Attributes: SOLO lo que usa el enlace en vivo
// (ComandoEnlaceEnVivo.cs). NO son la Revit API: firmas tomadas de su documentacion, SIN COMPROBAR
// contra la DLL.
//   IExternalCommand.Execute(ExternalCommandData, ref string, ElementSet) -> Result
//   ExternalEvent.Create(IExternalEventHandler) y ExternalEvent.Raise()
//   IExternalEventHandler.Execute(UIApplication) y GetName()
//   UIApplication.ActiveUIDocument, UIDocument.Document
//   PushButton.ItemText (de RibbonItem), TaskDialog.Show(string, string)

namespace Autodesk.Revit.Attributes
{
    public enum TransactionMode { Manual, ReadOnly }

    [AttributeUsage(AttributeTargets.Class)]
    public sealed class TransactionAttribute : Attribute
    {
        public TransactionAttribute(TransactionMode modo) { }
    }
}

namespace Autodesk.Revit.DB
{
    public sealed class ElementSet { }
}

namespace Autodesk.Revit.UI
{
    using Autodesk.Revit.DB;

    public enum Result { Cancelled = 1, Succeeded = 0, Failed = -1 }

    public sealed class UIDocument
    {
        public Document Document => new();
    }

    public sealed class UIApplication
    {
        public UIDocument? ActiveUIDocument => new();
    }

    public sealed class ExternalCommandData
    {
        public UIApplication Application => new();
    }

    public interface IExternalCommand
    {
        Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements);
    }

    public interface IExternalEventHandler
    {
        void Execute(UIApplication app);

        string GetName();
    }

    public enum ExternalEventRequest { Accepted, Pending, Denied, TimedOut }

    public sealed class ExternalEvent
    {
        public static ExternalEvent Create(IExternalEventHandler handler) => new();

        public ExternalEventRequest Raise() => ExternalEventRequest.Accepted;
    }

    public class RibbonItem
    {
        public string ItemText { get; set; } = string.Empty;
    }

    public sealed class PushButton : RibbonItem { }

    public static class TaskDialog
    {
        public static TaskDialogResult Show(string titulo, string texto) => TaskDialogResult.Ok;
    }

    public enum TaskDialogResult { None, Ok, Cancel }
}
