using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using CadLink.Revit.Nucleo;

namespace CadLink.Revit;

// ============================================================================
//  LOS BOTONES DEL PANEL «LARGUEROS»
//
//  Tornillos en angulos: se eligen los angulos -clips de larguero, mensulas, angulos de
//  conexion- y en cada ala se ponen tornillos o anclas del diametro que se pida. Contraflambeo:
//  se eligen los largueros de una cubierta o de un muro y entre cada dos vecinos se ponen
//  redondos lisos.
//
//  Ninguno necesita archivo de CadLink ni familias cargadas: las piezas se miden de lo que
//  Revit dibujo, y lo que se pone son formas (DirectShape) que salen igual en cualquier plantilla.
//
//  Los controles del cuadro van con 'var': este archivo usa Autodesk.Revit.UI, que tambien tiene
//  ComboBox y TextBox, y escribir el tipo daria CS0104 (ver VentanaDetalle).
// ============================================================================

/// <summary>
/// El boton <b>Tornillos en angulos</b>: pide el diametro y pone tornillos o anclas en las alas de
/// los angulos elegidos, segun lo que toque cada ala.
/// </summary>
[Transaction(TransactionMode.Manual)]
public sealed class ComandoTornillosAngulos : IExternalCommand
{
    public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
    {
        var uidoc = commandData?.Application?.ActiveUIDocument;
        var doc = uidoc?.Document;

        if (uidoc is null || doc is null || doc.IsFamilyDocument)
        {
            message = "Abre un proyecto de Revit antes de poner tornillos.";
            return Result.Failed;
        }

        // Un angulo puede estar modelado como viga (Structural Framing), como placa o pieza de
        // Steel Connections, o como modelo generico: se aceptan todas y se mide cada una.
        var piezas = DetallesEnRevit.Piezas(uidoc,
            "Elige los ANGULOS que llevan tornillos (clips de larguero, mensulas, angulos de conexion) y pulsa Terminar.",
            BuiltInCategory.OST_StructuralFraming, BuiltInCategory.OST_GenericModel,
            BuiltInCategory.OST_StructConnections, BuiltInCategory.OST_StructConnectionPlates,
            BuiltInCategory.OST_StructuralColumns);

        if (piezas.Count == 0)
        {
            return Result.Cancelled;
        }

        var angulos = Detallador.MedirAngulos(piezas);
        var medidos = angulos.Where(a => a.Medido is not null).Select(a => a.Medido!).ToList();

        if (medidos.Count == 0)
        {
            TaskDialog.Show("CadLink",
                "Ninguna de las piezas elegidas es un angulo: sus caras no forman una L.\n\n"
                + "El boton mide cada pieza de su geometria, asi que sirve con cualquier familia de angulo "
                + "o con un angulo modelado como forma; una placa, una canal o una te no llevan tornillos aqui.");
            return Result.Cancelled;
        }

        // Lo que se propone: el mayor diametro hasta 1/2" que cabe en el ala mas angosta, con su
        // distancia al borde y sin que la tuerca choque con el ala de al lado.
        var sugerido = Tornilleria.Sugerido(medidos.SelectMany(a => new[]
        {
            (a.AlaA.Ancho, a.AlaB.Espesor),
            (a.AlaB.Ancho, a.AlaA.Espesor)
        }));
        var diametros = Tornilleria.Diametros;
        var o = new OpcionesTornillos { DiametroM = sugerido };
        var tamanos = medidos.Select(a => a.Rotulo).Distinct().ToList();
        var saltan = angulos.Count - medidos.Count;

        var ventana = new VentanaDetalle("CadLink - Tornillos en ángulos",
            $"Ángulos elegidos: {medidos.Count} ({string.Join(", ", tamanos.Take(3))}{(tamanos.Count > 3 ? "…" : string.Empty)})."
            + (saltan > 0 ? $" {saltan} pieza(s) no son ángulos y se saltan." : string.Empty) + "\n\n"
            + "En cada ala los tornillos van en el gramil usual (1 3/4\" en un ala de 3\"), a lo largo del ángulo, "
            + "con la distancia mínima al borde en cada punta.\n\n"
            + "CadLink mira qué toca cada ala. Si es acero o madera, pone un tornillo pasante con cabeza, "
            + "rondana y tuerca, del largo comercial que pide lo que aprieta. Si es concreto o mampostería, "
            + "pone un ancla con su rondana y su tuerca del lado del ángulo, metida en el muro lo que pide su diámetro.\n\n"
            + $"Se propone {Tornilleria.Nombre(sugerido)}: el mayor hasta 1/2\" que cabe en el ala más angosta. "
            + "Dos ángulos espalda con espalda llevan un solo tornillo que atraviesa los dos. "
            + "Volver a ponerlos en el mismo ángulo los cambia.");

        var lista = ventana.Lista("(A) Diámetro de los tornillos y las anclas:", diametros.Select(Tornilleria.ConMilimetros));
        lista.SelectedIndex = diametros
            .Select((d, i) => (d, i))
            .OrderBy(x => Math.Abs(x.d - sugerido))
            .First().i;
        var escrito = ventana.Numero("(A) O escribe el diámetro en mm (0 = el de la lista):", 0);
        var norma = ventana.Lista("Tornillos:", new[] { "A307, ordinarios", "A325, de alta resistencia" });
        var alas = ventana.Lista("En qué alas:", new[]
        {
            "En las dos: tornillo donde el ala toca acero y ancla donde toca concreto",
            "Solo tornillos, en las alas que tocan acero o madera",
            "Solo anclas, en las alas que tocan concreto o mampostería"
        });
        var porAla = ventana.Numero("(B) Tornillos por ala (0 = los que quepan a la separación):", 0);
        var sep = ventana.Numero("(C) Separación entre tornillos, en cm:", o.SeparacionM * 100);
        var empotre = ventana.Numero("(D) Anclas: lo que se meten en el concreto, en cm (0 = lo usual del diámetro):", 0);
        ventana.Guia("Guía", 255, 215, CroquisDeGuia.TornillosAngulo);

        if (!ventana.Mostrar(commandData!.Application?.MainWindowHandle, "Poner tornillos"))
        {
            return Result.Cancelled;
        }

        var mm = VentanaDetalle.Leer(escrito, 0);
        o.DiametroM = mm > 0 ? mm / 1000 : diametros[Math.Max(0, lista.SelectedIndex)];
        o.Norma = norma.SelectedIndex == 1 ? "A325" : "A307";
        o.Alas = alas.SelectedIndex switch
        {
            1 => AlasConTornillos.SoloAcero,
            2 => AlasConTornillos.SoloConcreto,
            _ => AlasConTornillos.Ambas
        };
        o.PorAla = (int)Math.Round(VentanaDetalle.Leer(porAla, 0));
        o.SeparacionM = VentanaDetalle.Leer(sep, o.SeparacionM * 100) / 100;
        o.EmpotreM = VentanaDetalle.Leer(empotre, 0) / 100;

        if (o.DiametroM < 0.005 || o.DiametroM > 0.05)
        {
            TaskDialog.Show("CadLink", "El diámetro tiene que medir entre 5 y 50 mm.");
            return Result.Cancelled;
        }

        if (o.SeparacionM <= 0)
        {
            TaskDialog.Show("CadLink", "La separación entre tornillos tiene que medir más de cero.");
            return Result.Cancelled;
        }

        var r = Detallador.TornillosEnAngulos(doc, angulos, o);

        TaskDialog.Show("CadLink", DetallesEnRevit.Informe(r,
            "ángulo(s) con tornillos" + (r.Detalle.Length > 0 ? $": {r.Detalle}" : string.Empty), null));

        return Result.Succeeded;
    }
}

/// <summary>
/// El boton <b>Contraflambeo</b>: pone redondos lisos entre los largueros elegidos, atravesando
/// sus almas, con rondana y tuerca en las dos caras de cada alma.
/// </summary>
[Transaction(TransactionMode.Manual)]
public sealed class ComandoContraflambeo : IExternalCommand
{
    public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
    {
        var uidoc = commandData?.Application?.ActiveUIDocument;
        var doc = uidoc?.Document;

        if (uidoc is null || doc is null || doc.IsFamilyDocument)
        {
            message = "Abre un proyecto de Revit antes de poner contraflambeo.";
            return Result.Failed;
        }

        var piezas = DetallesEnRevit.Piezas(uidoc,
            "Elige los LARGUEROS (montenes, polines, IR o PTR) entre los que va el contraflambeo y pulsa Terminar. "
            + "Elige todos los de la cubierta: si es a dos aguas, tambien se amarran los de la cumbrera.",
            BuiltInCategory.OST_StructuralFraming, BuiltInCategory.OST_GenericModel);

        if (piezas.Count == 0)
        {
            return Result.Cancelled;
        }

        var largueros = Detallador.MedirLargueros(piezas);
        var medidos = largueros.Count(l => l.Medido is not null);

        if (medidos < 2)
        {
            TaskDialog.Show("CadLink",
                "Hacen falta por lo menos dos largueros: el contraflambeo va entre ellos.\n\n"
                + (largueros.Count > medidos
                    ? $"{largueros.Count - medidos} pieza(s) elegida(s) no tienen un alma que atravesar: tiene que ser un perfil recto (C, Z, I o PTR)."
                    : "Elige los largueros vecinos y vuelve a pulsar el boton."));
            return Result.Cancelled;
        }

        var o = new OpcionesContraflambeo();
        var diametros = Tornilleria.Diametros;

        var ventana = new VentanaDetalle("CadLink - Contraflambeo",
            $"Largueros elegidos: {medidos}. Entre cada dos vecinos -paralelos, uno junto al otro- se pone "
            + "un redondo liso que atraviesa sus almas, con rondana y tuerca en las dos caras de cada alma. "
            + "En un PTR el redondo se suelda a su cara.\n\n"
            + "Uno por claro: cada redondo va de larguero a larguero. En los largueros de en medio, el que "
            + "llega y el que sale van en dos barrenos, uno arriba del otro a tres diámetros, para que cada "
            + "uno tenga sus tuercas; en planta se ven en línea.\n\n"
            + "Cada larguero se mide de su geometría: el alma, el peralte y lo que hay libre entre los patines, "
            + "donde cabe la rondana. Volver a ponerlo entre los mismos largueros lo cambia.");

        var lista = ventana.Lista("(A) Redondo liso:", diametros.Select(Tornilleria.ConMilimetros));
        lista.SelectedIndex = diametros
            .Select((d, i) => (d, i))
            .OrderBy(x => Math.Abs(x.d - o.DiametroM))
            .First().i;
        var lineas = ventana.Lista("(B) Líneas en cada claro:", new[]
        {
            "Automático: 1 a la mitad hasta 6 m, 2 a los tercios hasta 9 m, 3 a los cuartos",
            "1, a la mitad del claro",
            "2, a los tercios",
            "3, a los cuartos"
        });
        var altura = ventana.Lista("(C) Altura en el alma:", new[]
        {
            "A la mitad del peralte",
            "Cerca del patín de arriba (a 1/4 del peralte)",
            "Cerca del patín de abajo (a 1/4 del peralte)"
        });
        var arreglo = ventana.Lista("Redondos:", new[]
        {
            "Uno por claro, de larguero a larguero, roscado en sus puntas",
            "Corrido: uno solo por línea, que atraviesa todos los largueros"
        });
        ventana.Guia("Guía: en planta", 255, 150, CroquisDeGuia.ContraflambeoPlanta);
        ventana.Guia("Guía: en corte", 255, 140, CroquisDeGuia.ContraflambeoCorte);

        if (!ventana.Mostrar(commandData!.Application?.MainWindowHandle, "Poner contraflambeo"))
        {
            return Result.Cancelled;
        }

        o.DiametroM = diametros[Math.Max(0, lista.SelectedIndex)];
        o.Lineas = lineas.SelectedIndex switch
        {
            1 => LineasDeContraflambeo.Una,
            2 => LineasDeContraflambeo.Dos,
            3 => LineasDeContraflambeo.Tres,
            _ => LineasDeContraflambeo.Automatico
        };
        o.Altura = altura.SelectedIndex switch
        {
            1 => AlturaEnElAlma.CercaDeArriba,
            2 => AlturaEnElAlma.CercaDeAbajo,
            _ => AlturaEnElAlma.Mitad
        };
        o.Arreglo = arreglo.SelectedIndex == 1 ? ArregloDeContraflambeo.Corrido : ArregloDeContraflambeo.PorClaro;

        var r = Detallador.ContraflambeoEntreLargueros(doc, largueros, o);

        TaskDialog.Show("CadLink", DetallesEnRevit.Informe(r,
            "larguero(s) con contraflambeo" + (r.Detalle.Length > 0 ? $": {r.Detalle}" : string.Empty), null));

        return Result.Succeeded;
    }
}
