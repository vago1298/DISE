using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using CadLink.Revit.Nucleo;

namespace CadLink.Revit;

// ============================================================================
//  EL BOTON «TENSORES A COLUMNAS» DEL PANEL «CONTRAVENTEO»
//
//  Se eligen los tensores ya modelados -redondo liso o varilla roscada, como contraventeo de
//  muro o de cubierta- y en cada punta se pone su conexion a la columna o viga a la que llega. No
//  necesita archivo de CadLink: los tensores y las columnas se miden de lo que Revit dibujo.
//
//  Los controles del cuadro van con 'var', por el mismo CS0104 que en ComandoLargueros.cs.
// ============================================================================

/// <summary>
/// El boton <b>Tensores a columnas</b>: en cada punta de los tensores elegidos, la placa soldada
/// a la columna -o el paso por su alma- con rondana biselada, tuerca y contratuerca.
/// </summary>
[Transaction(TransactionMode.Manual)]
public sealed class ComandoTensores : IExternalCommand
{
    public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
    {
        var uidoc = commandData?.Application?.ActiveUIDocument;
        var doc = uidoc?.Document;

        if (uidoc is null || doc is null || doc.IsFamilyDocument)
        {
            message = "Abre un proyecto de Revit antes de conectar tensores.";
            return Result.Failed;
        }

        var piezas = DetallesEnRevit.Piezas(uidoc,
            "Elige los TENSORES (redondo liso o varilla roscada) que se conectan a sus columnas y pulsa Terminar.",
            BuiltInCategory.OST_StructuralFraming, BuiltInCategory.OST_GenericModel);

        if (piezas.Count == 0)
        {
            return Result.Cancelled;
        }

        var tensores = Detallador.MedirTensores(piezas);
        var medidos = tensores.Where(x => x.Medido is not null).Select(x => x.Medido!).ToList();

        if (medidos.Count == 0)
        {
            TaskDialog.Show("CadLink",
                "Ninguna de las piezas elegidas es un tensor: tiene que ser una varilla recta, redonda y llena, "
                + "mucho mas larga que gruesa.\n\nSe miden de su geometria, asi que sirve cualquier familia de "
                + "redondo; un angulo o una solera de contraventeo no llevan esta conexion.");
            return Result.Cancelled;
        }

        var o = new OpcionesTensor();
        var diametros = medidos.Select(x => Tornilleria.Nombre(x.DiametroM)).Distinct().ToList();
        var saltan = tensores.Count - medidos.Count;

        var ventana = new VentanaDetalle("CadLink - Tensores a columnas",
            $"Tensores elegidos: {medidos.Count} (Ø {string.Join(", ", diametros.Take(4))})."
            + (saltan > 0 ? $" {saltan} pieza(s) no son tensores y se saltan." : string.Empty) + "\n\n"
            + "En cada punta se sigue el eje del tensor hasta la columna de acero que atraviesa (o, si no hay, "
            + "la viga). Ahí la varilla roscada lleva, del otro lado de la placa, una rondana biselada que asienta "
            + "la tuerca a escuadra con el tensor, la tuerca y la contratuerca.\n\n"
            + "Placa soldada: una placa con barreno, a escuadra con la columna, soldada a su cara por las dos "
            + "caras de la placa, a la distancia justa para que la tuerca no choque con la columna. Por el alma: "
            + "el tensor atraviesa el alma de la columna, como en las naves de marcos.\n\n"
            + "Volver a conectar un tensor cambia su conexión.");

        var conexion = ventana.Lista("Conexión en cada punta:", new[]
        {
            "A una placa soldada a la columna, con rondana biselada, tuerca y contratuerca",
            "Por el alma de la columna, con rondana biselada, tuerca y contratuerca"
        });
        var espesor = ventana.Numero("(A) Placa soldada: espesor, en mm:", o.PlacaEspesorM * 1000);
        var filete = ventana.Numero("(B) Placa soldada: filete por cada cara, en mm:", o.SoldaduraM * 1000);
        var ajustar = ventana.Casilla("Ajustar el largo de cada tensor para que termine en su contratuerca", true,
            "Suelta las puntas del tensor de Revit (sin unión) y las alarga o acorta para que termine donde termina "
            + "su rosca. Apagado, el tensor se queda como está y su punta roscada va como pieza aparte.");
        ventana.Guia("Guía: placa soldada", 255, 170, CroquisDeGuia.TensorPlaca);
        ventana.Guia("Guía: por el alma", 255, 140, CroquisDeGuia.TensorAlma);

        if (!ventana.Mostrar(commandData!.Application?.MainWindowHandle, "Conectar tensores"))
        {
            return Result.Cancelled;
        }

        o.Conexion = conexion.SelectedIndex == 1 ? ConexionTensor.PorElAlma : ConexionTensor.PlacaSoldada;
        o.PlacaEspesorM = VentanaDetalle.Leer(espesor, o.PlacaEspesorM * 1000) / 1000;
        o.SoldaduraM = VentanaDetalle.Leer(filete, o.SoldaduraM * 1000) / 1000;
        o.AjustarLargo = ajustar.IsChecked == true;

        if (o.Conexion == ConexionTensor.PlacaSoldada && (o.PlacaEspesorM <= 0 || o.SoldaduraM <= 0))
        {
            TaskDialog.Show("CadLink", "La placa y su filete tienen que medir más de cero.");
            return Result.Cancelled;
        }

        var r = Detallador.TensoresAColumnas(doc, tensores, o);

        TaskDialog.Show("CadLink", DetallesEnRevit.Informe(r,
            "tensor(es) conectado(s)" + (r.Detalle.Length > 0 ? $": {r.Detalle}" : string.Empty), null));

        return Result.Succeeded;
    }
}
