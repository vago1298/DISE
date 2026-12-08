using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;
using CadLink.Revit.Nucleo;

namespace CadLink.Revit;

/// <summary>
/// Pone el Area Reinforcement en todos los muros de concreto elegidos: verticales y horizontales,
/// en una o dos caras.
/// </summary>
/// <remarks>
/// <para>
/// Se usa Area Reinforcement y no varillas sueltas a proposito: es lo que se pone a mano, se
/// edita con su contorno, recorta solo en puertas y ventanas, y cada capa se cambia despues desde
/// Propiedades como cualquier otro.
/// </para>
/// <para>
/// El contorno va en el plano del muro, de punta a punta de su linea y de su base a su corona,
/// medidas de la caja del muro. Volver a armar un muro borra el armado que CadLink le habia
/// puesto -lo reconoce por su comentario- y deja el puesto a mano.
/// </para>
/// </remarks>
internal static class ArmadorDeMuros
{
    public static ResultadoDetalles Armar(Document doc, IReadOnlyList<Wall> muros, OpcionesArmadoMuro o)
    {
        var r = new ResultadoDetalles();

        var tipoArea = new FilteredElementCollector(doc).OfClass(typeof(AreaReinforcementType)).FirstElementId();
        var varillas = Varillas(doc);

        // SIN TIPO DE AREA REINFORCEMENT (plantilla de arquitectura, o Revit 2026 sin la estructural):
        // se crea el de por omision de Revit, en su propia transaccion.
        if (tipoArea == ElementId.InvalidElementId)
        {
            using var tt = new Transaction(doc, "Tipo de Area Reinforcement de CadLink");
            tt.Start();

            try
            {
                tipoArea = AreaReinforcementType.CreateDefaultAreaReinforcementType(doc);
                tt.Commit();
                r.Avisos.Add("«tipo de area»: el proyecto no tenia tipo de Area Reinforcement; se creo el de por omision de Revit.");
            }
            catch (Exception e)
            {
                tt.RollBack();
                tipoArea = ElementId.InvalidElementId;
                r.Errores.Add("El proyecto no tiene ningun tipo de Area Reinforcement y Revit no dejo crearlo: " + e.Message);
            }

            if (tipoArea == ElementId.InvalidElementId)
            {
                return r;
            }
        }

        if (!varillas.TryGetValue(o.VarillaVertical, out var vertical) || !varillas.TryGetValue(o.VarillaHorizontal, out var horizontal))
        {
            r.Errores.Add("No se encontro el tipo de varilla elegido en el proyecto.");
            return r;
        }

        using var t = new Transaction(doc, "Armado de muros de CadLink");
        t.Start();

        var manejador = new SinCuadros();
        var opciones = t.GetFailureHandlingOptions();
        opciones.SetFailuresPreprocessor(manejador);
        opciones.SetClearAfterRollback(true);
        t.SetFailureHandlingOptions(opciones);

        try
        {
            // Los ganchos se buscan por su nombre -«CadLink 90° - 40d»- y se crean si no estan.
            var inferior = Gancho(doc, o.GanchoInferior);
            var superior = Gancho(doc, o.GanchoSuperior);

            foreach (var muro in muros)
            {
                var nombre = $"muro {muro.Id.Value}";

                try
                {
                    var datos = RebarHostData.GetRebarHostData(muro);

                    if (datos is null || !datos.IsValidHost())
                    {
                        r.Errores.Add($"«{nombre}»: No admite armado. Tiene que ser estructural y de un material de concreto.");
                        continue;
                    }

                    if (muro.Location is not LocationCurve lc || lc.Curve is not Line linea)
                    {
                        r.Errores.Add($"«{nombre}»: Muro curvo. Se arman muros rectos.");
                        continue;
                    }

                    var caja = muro.get_BoundingBox(null);

                    if (caja is null)
                    {
                        r.Errores.Add($"«{nombre}»: Sin geometria.");
                        continue;
                    }

                    var p0 = linea.GetEndPoint(0);
                    var p1 = linea.GetEndPoint(1);
                    var dir = new XYZ(p1.X - p0.X, p1.Y - p0.Y, 0);
                    var largo = dir.GetLength();
                    dir = dir.Normalize();

                    // EL CONTORNO EN EL PLANO MEDIO DEL MURO, MEDIDO DE SU SOLIDO. Con la linea de
                    // ubicacion salia «Area Reinforcement is sketched completely outside of its host»
                    // y no se veia ninguna varilla: la linea de ubicacion puede ir en una CARA del muro
                    // (Finish Face, Core Face) o salirse de el despues de llevarlo al paño de las
                    // columnas, y el croquis quedaba fuera. Del solido sale el centro del espesor y
                    // de donde a donde va el muro DE VERDAD.
                    var normal = XYZ.BasisZ.CrossProduct(dir).Normalize();
                    var solido = Geometria.PuntosDelSolido(muro);

                    if (solido.Count >= 4)
                    {
                        var s = solido.Select(q => (q - p0).DotProduct(dir)).ToList();
                        var espesor = solido.Select(q => (q - p0).DotProduct(normal)).ToList();
                        var medio = (espesor.Min() + espesor.Max()) / 2;

                        p0 = p0 + (normal * medio) + (dir * s.Min());
                        largo = s.Max() - s.Min();
                    }

                    var esquinas = ArmadoDeMuros.Contorno(
                        Unidades.AMetros(largo), Unidades.AMetros(caja.Min.Z), Unidades.AMetros(caja.Max.Z), o.LibreM);

                    if (esquinas.Count == 0)
                    {
                        r.Errores.Add($"«{nombre}»: Es demasiado chico para armarlo.");
                        continue;
                    }

                    var puntos = esquinas
                        .Select(e => new XYZ(p0.X, p0.Y, 0) + (dir * Unidades.AInternas(e.S)) + new XYZ(0, 0, Unidades.AInternas(e.Z)))
                        .ToList();

                    var curvas = new List<Curve>();

                    for (var i = 0; i < puntos.Count; i++)
                    {
                        curvas.Add(Line.CreateBound(puntos[i], puntos[(i + 1) % puntos.Count]));
                    }

                    var reemplazadas = BorrarLasDeCadLink(doc, muro.Id);

                    // MAJOR VERTICAL: la direccion mayor es la de las barras verticales. POSICIONALES,
                    // como todas las llamadas a la Revit API del complemento (validar.py §26).
                    var area = AreaReinforcement.Create(doc, muro, curvas, XYZ.BasisZ, tipoArea, vertical, inferior);

                    Capa(area, BuiltInParameter.REBAR_SYSTEM_ACTIVE_TOP_DIR_1, BuiltInParameter.REBAR_SYSTEM_BAR_TYPE_TOP_DIR_1,
                        BuiltInParameter.REBAR_SYSTEM_SPACING_TOP_DIR_1, true, vertical, o.SeparacionVerticalM);
                    Capa(area, BuiltInParameter.REBAR_SYSTEM_ACTIVE_TOP_DIR_2, BuiltInParameter.REBAR_SYSTEM_BAR_TYPE_TOP_DIR_2,
                        BuiltInParameter.REBAR_SYSTEM_SPACING_TOP_DIR_2, true, horizontal, o.SeparacionHorizontalM);
                    Capa(area, BuiltInParameter.REBAR_SYSTEM_ACTIVE_BOTTOM_DIR_1, BuiltInParameter.REBAR_SYSTEM_BAR_TYPE_BOTTOM_DIR_1,
                        BuiltInParameter.REBAR_SYSTEM_SPACING_BOTTOM_DIR_1, o.DosParrillas, vertical, o.SeparacionVerticalM);
                    Capa(area, BuiltInParameter.REBAR_SYSTEM_ACTIVE_BOTTOM_DIR_2, BuiltInParameter.REBAR_SYSTEM_BAR_TYPE_BOTTOM_DIR_2,
                        BuiltInParameter.REBAR_SYSTEM_SPACING_BOTTOM_DIR_2, o.DosParrillas, horizontal, o.SeparacionHorizontalM);

                    // Las horizontales sin gancho: el gancho elegido es solo de las verticales.
                    area.get_Parameter(BuiltInParameter.REBAR_SYSTEM_HOOK_TYPE_TOP_DIR_2)?.Set(ElementId.InvalidElementId);
                    area.get_Parameter(BuiltInParameter.REBAR_SYSTEM_HOOK_TYPE_BOTTOM_DIR_2)?.Set(ElementId.InvalidElementId);

                    area.get_Parameter(BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS)?.Set(ArmadoDeMuros.Llave(muro.Id.Value));

                    // GANCHOS DISTINTOS EN CADA PUNTA: se suelta el Area Reinforcement en varillas y a
                    // cada vertical se le pone el de arriba en su punta de arriba. La de abajo ya trae
                    // el inferior, con la orientacion del sistema -hacia dentro-, y la de arriba copia
                    // esa orientacion.
                    // LAS HORIZONTALES AL CABEZAL: la columna de cada punta del muro.
                    var cabezales = o.AnclarEnCabezales ? Cabezales(doc, muro, p0, dir, normal, largo, caja) : (0.0, 0.0, false, false);
                    var anclar = cabezales.Item3 || cabezales.Item4;
                    List<ElementId>? sueltasYa = null;

                    if (!o.MismosGanchos || anclar)
                    {
                        doc.Regenerate();
                        var sueltas = AreaReinforcement.RemoveAreaReinforcementSystem(doc, area).ToList();
                        sueltasYa = sueltas;
                        var llave = ArmadoDeMuros.Llave(muro.Id.Value);

                        foreach (var id in sueltas)
                        {
                            if (doc.GetElement(id) is not Rebar varilla)
                            {
                                continue;
                            }

                            varilla.get_Parameter(BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS)?.Set(llave);

                            var eje = varilla.GetCenterlineCurves(false, true, true, MultiplanarOption.IncludeOnlyPlanarCurves, 0);

                            if (eje.Count == 0)
                            {
                                continue;
                            }

                            var a = eje[0].GetEndPoint(0);
                            var b = eje[eje.Count - 1].GetEndPoint(1);
                            var enPlanta = Math.Sqrt(Math.Pow(b.X - a.X, 2) + Math.Pow(b.Y - a.Y, 2));

                            if (!ArmadoDeMuros.EsVertical(b.Z - a.Z, enPlanta))
                            {
                                continue;
                            }

                            var abajo = ArmadoDeMuros.ExtremoDeAbajo(a.Z, b.Z);
                            var arriba = 1 - abajo;

                            varilla.SetHookTypeId(abajo, inferior);
                            varilla.SetHookTypeId(arriba, superior);
                            varilla.SetHookOrientation(arriba, varilla.GetHookOrientation(abajo));
                        }

                        if (!o.MismosGanchos)
                        {
                            r.Avisos.Add($"«{nombre}»: Lleva ganchos distintos arriba y abajo, asi que va en varillas sueltas "
                                         + "y no como Area Reinforcement: ya no se edita con su contorno.");
                        }
                    }

                    if (anclar && sueltasYa is not null)
                    {
                        var hechas = AlCabezal(doc, muro, sueltasYa, p0, dir, normal, largo, cabezales, o, ArmadoDeMuros.Llave(muro.Id.Value));
                        r.Avisos.Add(hechas > 0
                            ? $"«{nombre}»: {hechas} juego(s) de horizontales entran al cabezal con gancho de 90°; van como varillas sueltas."
                            : $"«{nombre}»: tiene cabezal pero Revit no dejo alargar las horizontales; quedaron al paño.");
                    }

                    if (reemplazadas > 0)
                    {
                        r.Reemplazadas++;
                    }

                    r.Hechas++;
                }
                catch (Exception e)
                {
                    r.Errores.Add($"«{nombre}»: No se pudo armar. {e.Message}");
                }
            }

            t.Commit();
        }
        catch (Exception e)
        {
            t.RollBack();
            r.Hechas = 0;
            r.Reemplazadas = 0;
            r.Errores.Add("Se deshizo todo el armado de muros: " + e.Message);
        }

        return r;
    }

    private static void Capa(
        Element area, BuiltInParameter activa, BuiltInParameter tipo, BuiltInParameter separacion,
        bool encendida, ElementId varilla, double separacionM)
    {
        area.get_Parameter(activa)?.Set(encendida ? 1 : 0);

        if (encendida)
        {
            area.get_Parameter(tipo)?.Set(varilla);
            area.get_Parameter(separacion)?.Set(Unidades.AInternas(separacionM));
        }
    }

    /// <summary>Los tipos de varilla del proyecto, por nombre.</summary>
    public static Dictionary<string, ElementId> Varillas(Document doc) =>
        new FilteredElementCollector(doc).OfClass(typeof(RebarBarType)).Cast<Element>()
            .GroupBy(e => e.Name ?? string.Empty, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().Id, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// El tipo de gancho de Revit para ese angulo y ese largo en diametros: el de CadLink con ese
    /// nombre, o uno nuevo. El largo es el multiplicador de la pata, asi que se ajusta solo a cada
    /// diametro de varilla.
    /// </summary>
    private static ElementId Gancho(Document doc, GanchoMuro g)
    {
        if (g.Ninguno)
        {
            return ElementId.InvalidElementId;
        }

        foreach (var e in new FilteredElementCollector(doc).OfClass(typeof(RebarHookType)))
        {
            if (string.Equals(e.Name, g.Nombre, StringComparison.OrdinalIgnoreCase))
            {
                return e.Id;
            }
        }

        var nuevo = RebarHookType.Create(doc, g.AnguloGrados * Math.PI / 180, g.Diametros);
        nuevo.Name = g.Nombre;
        nuevo.Style = RebarStyle.Standard;

        return nuevo.Id;
    }

    /// <summary>Borra el Area Reinforcement que CadLink ya le habia puesto a este muro.</summary>
    private static int BorrarLasDeCadLink(Document doc, ElementId muro)
    {
        var llave = ArmadoDeMuros.Llave(muro.Value);

        // El Area Reinforcement y, si se solto en varillas por llevar ganchos distintos, sus varillas.
        var ids = new FilteredElementCollector(doc).OfClass(typeof(AreaReinforcement))
            .Concat(new FilteredElementCollector(doc).OfClass(typeof(Rebar)))
            .Where(e => e.get_Parameter(BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS)?.AsString() == llave)
            .Select(e => e.Id)
            .ToList();

        if (ids.Count > 0)
        {
            doc.Delete(ids);
        }

        return ids.Count;
    }

    /// <summary>
    /// Los CABEZALES de las puntas del muro: columnas que tocan su arranque o su final, cruzan su
    /// espesor y su altura. Cuanto pasan de la punta del muro (unidades internas), y si hay.
    /// </summary>
    private static (double Ini, double Fin, bool HayIni, bool HayFin) Cabezales(
        Document doc, Wall muro, XYZ p0, XYZ dir, XYZ normal, double largo, BoundingBoxXYZ caja)
    {
        double ini = 0, fin = 0;
        var tol = Unidades.AInternas(0.03);
        var espesor = muro.Width;

        foreach (var e in new FilteredElementCollector(doc).OfCategory(BuiltInCategory.OST_StructuralColumns).WhereElementIsNotElementType())
        {
            if (e.get_BoundingBox(null) is not { } c || c.Max.Z < caja.Min.Z + tol || c.Min.Z > caja.Max.Z - tol)
            {
                continue;
            }

            var pts = Geometria.PuntosDelSolido(e);

            if (pts.Count < 4)
            {
                continue;
            }

            var s = pts.Select(q => (q - p0).DotProduct(dir)).ToList();
            var n = pts.Select(q => (q - p0).DotProduct(normal)).ToList();

            // Que cruce el espesor del muro.
            if (n.Max() < -espesor / 2 + tol || n.Min() > espesor / 2 - tol)
            {
                continue;
            }

            if (Math.Abs(s.Max()) < tol && s.Min() < -tol)
            {
                ini = Math.Max(ini, -s.Min());
            }

            if (Math.Abs(s.Min() - largo) < tol && s.Max() > largo + tol)
            {
                fin = Math.Max(fin, s.Max() - largo);
            }
        }

        return (ini, fin, ini > 0, fin > 0);
    }

    /// <summary>
    /// Rehace cada juego de horizontales ya suelto alargado hasta la cara de atras del cabezal (menos el
    /// recubrimiento), con gancho de 90° hacia la otra cara del muro. Cuantos juegos se rehicieron.
    /// </summary>
    private static int AlCabezal(
        Document doc, Wall muro, List<ElementId> sueltas, XYZ p0, XYZ dir, XYZ normal, double largo,
        (double Ini, double Fin, bool HayIni, bool HayFin) cab, OpcionesArmadoMuro o, string llave)
    {
        var gancho = Gancho(doc, new GanchoMuro(90, 12));
        var rec = Unidades.AInternas(o.RecubrimientoCabezalM);
        var hechas = 0;

        foreach (var id in sueltas)
        {
            if (doc.GetElement(id) is not Rebar v)
            {
                continue;
            }

            try
            {
                var eje = v.GetCenterlineCurves(false, true, true, MultiplanarOption.IncludeOnlyPlanarCurves, 0);

                if (eje.Count == 0)
                {
                    continue;
                }

                var a = eje[0].GetEndPoint(0);
                var b = eje[eje.Count - 1].GetEndPoint(1);
                var enPlanta = Math.Sqrt(Math.Pow(b.X - a.X, 2) + Math.Pow(b.Y - a.Y, 2));

                if (ArmadoDeMuros.EsVertical(b.Z - a.Z, enPlanta) || enPlanta < 1e-6)
                {
                    continue;
                }

                // La de mas abajo del juego, para repartir hacia arriba.
                var n = v.Quantity;
                var ultima = n > 1 ? v.GetCenterlineCurves(false, true, true, MultiplanarOption.IncludeOnlyPlanarCurves, n - 1) : eje;
                var subir = n > 1 && ultima.Count > 0 ? ultima[0].GetEndPoint(0).Z - a.Z : 0;

                if (subir < 0)
                {
                    a = ultima[0].GetEndPoint(0);
                    b = ultima[ultima.Count - 1].GetEndPoint(1);
                }

                // De la punta de arranque a la del final, a lo largo del muro.
                if ((b - a).DotProduct(dir) < 0)
                {
                    (a, b) = (b, a);
                }

                var sa = (a - p0).DotProduct(dir);
                var sb = (b - p0).DotProduct(dir);
                var nuevaA = cab.HayIni ? a + (dir * (-(cab.Ini - rec) - sa)) : a;
                // Las caras de atras: el cabezal del arranque acaba en -Ini y el del final en largo + Fin.
                var nuevaB = cab.HayFin ? b + (dir * ((largo + cab.Fin - rec) - sb)) : b;

                var paso = n > 1 ? v.GetShapeDrivenAccessor().ArrayLength / (n - 1) : 0;
                var tipo = v.GetTypeId();

                // Hacia la otra cara: del lado de la varilla hacia el plano medio del muro.
                var lado = (a - p0).DotProduct(normal) >= 0 ? normal.Negate() : normal;
                var t = (nuevaB - nuevaA).Normalize();
                var izquierda = XYZ.BasisZ.CrossProduct(t).DotProduct(lado) >= 0;
                var orient = izquierda ? RebarHookOrientation.Left : RebarHookOrientation.Right;

                if (doc.GetElement(tipo) is not RebarBarType bt)
                {
                    continue;
                }

                var nueva = Rebar.CreateFromCurves(
                    doc, RebarStyle.Standard, bt,
                    cab.HayIni ? doc.GetElement(gancho) as RebarHookType : null,
                    cab.HayFin ? doc.GetElement(gancho) as RebarHookType : null,
                    muro, XYZ.BasisZ, new List<Curve> { Line.CreateBound(nuevaA, nuevaB) },
                    orient, orient, true, true);

                if (nueva is null)
                {
                    continue;
                }

                if (n > 1 && paso > 0)
                {
                    nueva.GetShapeDrivenAccessor().SetLayoutAsNumberWithSpacing(n, paso, true, true, true);
                }

                nueva.get_Parameter(BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS)?.Set(llave);
                doc.Delete(new List<ElementId> { v.Id });
                hechas++;
            }
            catch (Exception)
            {
                // Esa se queda al paño.
            }
        }

        return hechas;
    }
}
