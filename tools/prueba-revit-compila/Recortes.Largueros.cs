// Recortes de los botones del panel LARGUEROS: tornillos en angulos y contraflambeo. Lo de
// siempre: esto NO es la Revit API, son declaraciones para compilar Detallador.Largueros.cs aqui.
// Ver Recortes.cs.
//
// Escrito de la documentacion de la Revit API 2026 (revitapidocs.com), SIN COMPROBAR contra la
// DLL. Si el complemento no compila alla, lo primero que hay que mirar es esto:
//   Solid.IntersectWithCurve(Curve, SolidCurveIntersectionOptions) -> SolidCurveIntersection
//   SolidCurveIntersection.SegmentCount y GetCurveSegment(int) -> Curve
//   SolidCurveIntersectionOptions() (por omision: los tramos de curva DENTRO del solido)
//   Outline(XYZ, XYZ), BoundingBoxIntersectsFilter(Outline) y FilteredElementCollector.WherePasses
//   Element.GetMaterialIds(bool) -> ICollection<ElementId>, y Face.Area

namespace Autodesk.Revit.DB;

/// <summary>Revit API: lo que de una curva queda dentro de un solido, en tramos.</summary>
public sealed class SolidCurveIntersection
{
    public int SegmentCount => 0;

    public Curve GetCurveSegment(int indice) => new Line();
}

/// <summary>Revit API: SolidCurveIntersectionOptions. Por omision, ResultType = CurveSegmentsInside.</summary>
public sealed class SolidCurveIntersectionOptions
{
}

/// <summary>Revit API: Outline(XYZ minimo, XYZ maximo). La caja donde se buscan las piezas.</summary>
public sealed class Outline
{
    public Outline(XYZ minimo, XYZ maximo) { }
}

/// <summary>Revit API: ElementFilter, la base de los filtros de FilteredElementCollector.</summary>
public abstract class ElementFilter
{
}

/// <summary>Revit API: BoundingBoxIntersectsFilter(Outline). Las piezas cuya caja toca la caja dada.</summary>
public sealed class BoundingBoxIntersectsFilter : ElementFilter
{
    public BoundingBoxIntersectsFilter(Outline caja) { }
}
