// Recortes de las VISTAS del despiece. Lo de siempre: esto NO es la Revit API, son
// declaraciones para poder compilar Despiece.cs aqui. Ver Recortes.cs para el porque.
//
// SIN COMPROBAR contra la DLL de Revit 2025/2026: se escribio de la documentacion de la API.
// Si el complemento no compila alla, lo primero que hay que mirar es esto:
//   ViewSection.CreateSection(Document, ElementId, BoundingBoxXYZ)
//   TextNote.Create(Document, ElementId, XYZ, string, ElementId)
//   IndependentTag.Create(Document, ElementId, Reference, bool, TagMode, TagOrientation, XYZ)
//   ViewSheet.Create(Document, ElementId)
//   Viewport.Create(Document, ElementId, ElementId, XYZ) y Viewport.CanAddViewToSheet(...)

namespace Autodesk.Revit.DB;

public enum ViewFamily { Section, Detail, FloorPlan, Elevation, Drafting, ThreeDimensional }

/// <summary>Revit API: DisplayStyle (Wireframe, HLR, Shading, ShadingWithEdges, Rendering, Realistic...).</summary>
public enum DisplayStyle { Wireframe, HLR, Shading, ShadingWithEdges, Rendering, Realistic }

/// <summary>Revit API: ViewOrientation3D(XYZ eye, XYZ up, XYZ forward).</summary>
public sealed class ViewOrientation3D
{
    public ViewOrientation3D(XYZ ojo, XYZ arriba, XYZ adelante) { }
}

/// <summary>Revit API: ViewDrafting.Create(Document, ElementId). Una vista de dibujo 2D.</summary>
public sealed class ViewDrafting : View
{
    public static ViewDrafting Create(Document doc, ElementId tipo) => new();
}

public enum ViewDetailLevel { Coarse, Medium, Fine }

public enum ElementTypeGroup { TextNoteType }

public enum TagMode { TM_ADDBY_CATEGORY, TM_ADDBY_MULTICATEGORY }

public enum TagOrientation { Horizontal, Vertical }

public sealed class ViewFamilyType : ElementType
{
    public ViewFamily ViewFamily => ViewFamily.Section;
}

public sealed class Transform
{
    public static Transform Identity => new();

    public XYZ Origin { get; set; } = new(0, 0, 0);

    public XYZ BasisX { get; set; } = new(1, 0, 0);

    public XYZ BasisY { get; set; } = new(0, 1, 0);

    public XYZ BasisZ { get; set; } = new(0, 0, 1);

    /// <summary>Revit API: Transform.OfVector y OfPoint.</summary>
    public XYZ OfVector(XYZ v) => v;

    public XYZ OfPoint(XYZ p) => p;

    /// <summary>Revit API: Transform.CreateTranslation(XYZ).</summary>
    public static Transform CreateTranslation(XYZ v) => new();
}

/// <summary>
/// Una vista 3D. Revit API: View3D.CreateIsometric(Document, ElementId), SetSectionBox(BoundingBoxXYZ),
/// SetOrientation(ViewOrientation3D).
/// </summary>
public sealed class View3D : View
{
    public static View3D CreateIsometric(Document doc, ElementId tipo) => new();

    public void SetSectionBox(BoundingBoxXYZ caja) { }

    public void SetOrientation(ViewOrientation3D o) { }
}

public sealed class ViewSection : View
{
    public static ViewSection CreateSection(Document doc, ElementId tipo, BoundingBoxXYZ caja) => new();
}

public sealed class TextNote : Element
{
    public static TextNote Create(Document doc, ElementId vista, XYZ punto, string texto, ElementId tipo) => new();

    /// <summary>Revit API: TextNote.BaseDirection y UpDirection, hacia donde se lee el texto en el modelo.</summary>
    public XYZ BaseDirection => new(1, 0, 0);

    public XYZ UpDirection => new(0, 1, 0);
}

public sealed class Reference
{
    public Reference(Element e) { }
}

public sealed class IndependentTag : Element
{
    public static IndependentTag Create(
        Document doc, ElementId vista, Reference referencia, bool conGuia,
        TagMode modo, TagOrientation orientacion, XYZ punto) => new();
}

public sealed class UV
{
    public double U => 0;

    public double V => 0;
}

public sealed class BoundingBoxUV
{
    public UV Min => new();

    public UV Max => new();
}

public sealed class ViewSheet : View
{
    public static ViewSheet Create(Document doc, ElementId cajetin) => new();
}

public sealed class Viewport : Element
{
    public static Viewport Create(Document doc, ElementId hoja, ElementId vista, XYZ punto) => new();

    public static bool CanAddViewToSheet(Document doc, ElementId hoja, ElementId vista) => true;

    // Revit API: Viewport.SheetId, Viewport.ViewId, Viewport.GetBoxCenter(). Para reponer un corte
    // en su hoja al actualizarlo.
    public ElementId SheetId => new(0L);

    public ElementId ViewId => new(0L);

    public XYZ GetBoxCenter() => new(0, 0, 0);
}

// Las COTAS del corte. Sin comprobar contra la DLL:
//   FamilyInstance.GetReferences(FamilyInstanceReferenceType) -> IList<Reference>
//   doc.Create.NewDimension(View, Line, ReferenceArray) -> Dimension
public enum FamilyInstanceReferenceType { Left, CenterLeftRight, Right, Front, CenterFrontBack, Back, Bottom, CenterElevation, Top }

public sealed class ReferenceArray
{
    public void Append(Reference r) { }
}

/// <summary>Revit API: Dimension.Value es double? -null en las de varios tramos-.</summary>
public sealed class Dimension : Element
{
    public double? Value => 0;

    /// <summary>Revit API: Dimension.TextPosition, de lectura y escritura en las de un tramo.</summary>
    public XYZ TextPosition { get; set; } = new(0, 0, 0);

    // Revit API: Dimension.NumberOfSegments, Dimension.Segments (DimensionSegmentArray) y el texto en
    // lugar del numero, ValueOverride, en la cota y en cada tramo.
    public int NumberOfSegments => 0;

    public DimensionSegmentArray Segments => new();

    public string ValueOverride { get; set; } = string.Empty;

    /// <summary>Revit API: Dimension.Above, el texto encima del numero.</summary>
    public string Above { get; set; } = string.Empty;
}

public sealed class DimensionSegment
{
    public string ValueOverride { get; set; } = string.Empty;
}

public sealed class DimensionSegmentArray : System.Collections.IEnumerable
{
    public System.Collections.IEnumerator GetEnumerator() => new List<DimensionSegment>().GetEnumerator();
}

/// <summary>Revit API: CurveElement.GeometryCurve, la curva de la linea de detalle (con su Reference).</summary>
public sealed class DetailCurve : Element
{
    public Curve GeometryCurve => new Line();
}

/// <summary>Revit API: FilledRegion.Create(Document, ElementId tipo, ElementId vista, IList&lt;CurveLoop&gt;).</summary>
public sealed class FilledRegion : Element
{
    public static FilledRegion Create(Document doc, ElementId tipo, ElementId vista, IList<CurveLoop> contornos) => new();
}

/// <summary>Revit API: FilledRegionType.ForegroundPatternId (2019+).</summary>
public sealed class FilledRegionType : ElementType
{
    public ElementId ForegroundPatternId { get; set; } = ElementId.InvalidElementId;
}

/// <summary>Revit API: FillPatternElement.GetFillPattern() y FillPattern.IsSolidFill.</summary>
public sealed class FillPatternElement : Element
{
    public FillPattern GetFillPattern() => new();
}

public enum FillPatternTarget { Drafting, Model }

public sealed class FillPattern
{
    public bool IsSolidFill => false;

    /// <summary>Revit API: FillPattern.Target y FillPattern.Name.</summary>
    public FillPatternTarget Target => FillPatternTarget.Drafting;

    public string Name => string.Empty;
}

/// <summary>Revit API: SubTransaction(Document), Start, Commit, RollBack. Dentro de una Transaction.</summary>
public sealed class SubTransaction : IDisposable
{
    public SubTransaction(Document doc) { }

    public void Start() { }

    public void Commit() { }

    public void RollBack() { }

    public void Dispose() { }
}

/// <summary>Revit API: Options.ComputeReferences, DetailLevel, View.</summary>
public sealed class Options
{
    public bool ComputeReferences { get; set; }

    public ViewDetailLevel DetailLevel { get; set; }

    public View? View { get; set; }
}

public abstract class GeometryObject { }

/// <summary>Revit API: GeometryElement es IEnumerable&lt;GeometryObject&gt;.</summary>
public sealed class GeometryElement : GeometryObject, IEnumerable<GeometryObject>
{
    public IEnumerator<GeometryObject> GetEnumerator() => new List<GeometryObject>().GetEnumerator();

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
}

/// <summary>Revit API: GeometryInstance.GetSymbolGeometry() y Transform.</summary>
public sealed class GeometryInstance : GeometryObject
{
    public Transform Transform => Transform.Identity;

    public GeometryElement GetSymbolGeometry() => new();

    public GeometryElement GetInstanceGeometry() => new();
}

public abstract class Face
{
    public Reference? Reference => null;

    /// <summary>Revit API: Face.GetEdgesAsCurveLoops(). El contorno que se suelda.</summary>
    public IList<CurveLoop> GetEdgesAsCurveLoops() => new List<CurveLoop>();

    /// <summary>Revit API: Face.Area, en pies cuadrados. Para medir angulos y largueros de sus caras.</summary>
    public double Area => 0;
}

/// <summary>Revit API: PlanarFace.FaceNormal y Origin.</summary>
public sealed class PlanarFace : Face
{
    public XYZ FaceNormal => new(0, 0, 1);

    public XYZ Origin => new(0, 0, 0);
}

/// <summary>Revit API: FaceArray.Size y se recorre con foreach.</summary>
public sealed class FaceArray : IEnumerable<Face>
{
    public int Size => 0;

    public IEnumerator<Face> GetEnumerator() => new List<Face>().GetEnumerator();

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
}

/// <summary>Revit API: Edge.Tessellate() devuelve IList&lt;XYZ&gt;.</summary>
public sealed class Edge
{
    public IList<XYZ> Tessellate() => new List<XYZ>();
}

/// <summary>Revit API: EdgeArray se recorre con foreach.</summary>
public sealed class EdgeArray : IEnumerable<Edge>
{
    public int Size => 0;

    public IEnumerator<Edge> GetEnumerator() => new List<Edge>().GetEnumerator();

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
}

public sealed class Solid : GeometryObject
{
    public FaceArray Faces => new();

    public EdgeArray Edges => new();

    public double Volume => 0;

    /// <summary>
    /// Revit API: Solid.IntersectWithCurve(Curve, SolidCurveIntersectionOptions). Lo que hay detras
    /// del ala de un angulo, por el eje de cada tornillo. Lanza si la curva va casi sobre una cara.
    /// </summary>
    public SolidCurveIntersection IntersectWithCurve(Curve curva, SolidCurveIntersectionOptions opciones) => new();
}
