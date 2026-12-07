using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;
using CadLink.Revit.Nucleo;

namespace CadLink.Revit;

/// <summary>
/// EL CORTE DE CIMENTACION de una zapata corrida modelada como Floor, como el de AutoCAD: un corte
/// perpendicular a su eje a media zapata, a 1:10, con lo modelado (zapata y su parrilla, contratrabe,
/// muro de enrase, cadena de desplante) y lo dibujado encima: el terreno hasta su nivel, la plantilla
/// de concreto pobre, las cotas, las notas con su flecha y el titulo.
/// </summary>
internal static class CorteCimentacion
{
    /// <summary>Lo que se pide: la zapata que representa a su tipo, el nombre del corte y el desplante.</summary>
    public sealed record Pedido(Element Zapata, string Tipo, string Nombre, double DesplanteM);

    /// <summary>Las zapatas del proyecto, una por tipo de Floor: la mas larga de cada tipo.</summary>
    /// <remarks>Cuentan los Floor que alojan varillas o cuyo tipo dice ZAPATA o ZC.</remarks>
    public static List<(string Tipo, Element Zapata, int Piezas)> Zapatas(Document doc)
    {
        var conVarillas = new HashSet<long>();

        foreach (var e in new FilteredElementCollector(doc).OfClass(typeof(Rebar)).WhereElementIsNotElementType())
        {
            try
            {
                if (e is Rebar rb)
                {
                    conVarillas.Add(rb.GetHostId().Value);
                }
            }
            catch (Exception)
            {
                // Nada.
            }
        }

        var res = new List<(string, Element, int)>();

        foreach (var g in new FilteredElementCollector(doc).OfClass(typeof(Floor)).WhereElementIsNotElementType()
                     .GroupBy(f => f.GetTypeId().Value))
        {
            var nombre = doc.GetElement(new ElementId(g.Key))?.Name ?? $"(tipo {g.Key})";
            var n = nombre.ToUpperInvariant();

            if (!g.Any(f => conVarillas.Contains(f.Id.Value)) && !n.Contains("ZAPATA") && !n.Contains("ZC"))
            {
                continue;
            }

            var mejor = g.Select(f => (f, ArmadorDeZapatas.Planta(f)))
                .Where(x => x.Item2 is not null)
                .OrderByDescending(x => x.Item2!.Value.Mayor)
                .Select(x => x.f)
                .FirstOrDefault();

            if (mejor is not null)
            {
                res.Add((nombre, mejor, g.Count()));
            }
        }

        return res.OrderBy(x => x.Item1, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public static (ResultadoArmado Resultado, List<View> Vistas) Crear(
        Document doc, IReadOnlyList<Pedido> pedidos, double plantillaM, bool reemplazar)
    {
        var r = new ResultadoArmado();
        var vistas = new List<View>();

        var tipoDeCorte = new FilteredElementCollector(doc).OfClass(typeof(ViewFamilyType)).OfType<ViewFamilyType>()
            .FirstOrDefault(v => v.ViewFamily == ViewFamily.Section);

        if (tipoDeCorte is null)
        {
            r.Errores.Add("«cimentacion»: el proyecto no tiene ningún tipo de vista de sección");
            return (r, vistas);
        }

        using var t = new Transaction(doc, "Cortes de cimentacion de CadLink");
        t.Start();

        var manejador = new SinCuadros();
        var opciones = t.GetFailureHandlingOptions();
        opciones.SetFailuresPreprocessor(manejador);
        opciones.SetClearAfterRollback(true);
        t.SetFailureHandlingOptions(opciones);

        try
        {
            var nombres = new HashSet<string>(
                new FilteredElementCollector(doc).OfClass(typeof(View)).Select(v => v.Name ?? string.Empty),
                StringComparer.OrdinalIgnoreCase);
            var texto = doc.GetDefaultElementTypeId(ElementTypeGroup.TextNoteType);
            var solido = Despiece.TipoDeRellenoSolido(doc);
            var terreno = TipoDeRegion(doc, "CadLink - Terreno", new[] { "EARTH", "TIERRA", "TERRENO", "SUELO", "SOIL", "GRAVEL" });
            var concreto = TipoDeRegion(doc, "CadLink - Plantilla", new[] { "CONCRE" });

            Despiece.Reemplazando(reemplazar);

            foreach (var p in pedidos)
            {
                try
                {
                    if (Uno(doc, tipoDeCorte, p, plantillaM, nombres, texto, solido, terreno, concreto, r) is { } v)
                    {
                        vistas.Add(v);
                    }
                }
                catch (Exception e)
                {
                    r.Errores.Add($"«{p.Nombre}»: {e.Message}");
                }
            }

            if (Despiece.Reemplazadas > 0)
            {
                r.Avisos.Add($"«cortes actualizados»: {Despiece.Reemplazadas} corte(s) que ya existian se rehicieron, en su misma hoja");
            }

            if (terreno is null)
            {
                r.Avisos.Add("«terreno»: el proyecto no tiene un patrón de dibujo de tierra (EARTH, TIERRA…); el terreno va solo con su contorno");
            }

            Despiece.Reemplazando(false);
            t.Commit();
            r.Piezas = vistas.Count;
        }
        catch (Exception e)
        {
            t.RollBack();
            vistas.Clear();
            r.Errores.Add("No se crearon los cortes de cimentación: " + e.Message);
        }

        return (r, vistas);
    }

    private static View? Uno(
        Document doc, ViewFamilyType tipoDeCorte, Pedido p, double plantillaM, HashSet<string> nombres,
        ElementId texto, ElementId? solido, ElementId? terreno, ElementId? concreto, ResultadoArmado r)
    {
        if (ArmadorDeZapatas.Planta(p.Zapata) is not { } pl)
        {
            r.Errores.Add($"«{p.Nombre}»: no se pudo medir la zapata");
            return null;
        }

        double M(double i) => Unidades.AMetros(i);
        V3 V(XYZ x) => new(M(x.X), M(x.Y), M(x.Z));

        var ex = V(pl.Ex).Unitario();
        var ey = V(pl.Ey).Unitario();
        var ancho = M(pl.Menor);
        var espesor = M(pl.Alto);
        var origen = V(pl.Esquina) + (ex * (M(pl.Mayor) / 2)) + (ey * (ancho / 2));
        var arriba = V3.Arriba;

        // La vista, y despues lo que de verdad es su derecha: con ella se mide todo, asi lo de la
        // izquierda queda a la izquierda en pantalla.
        var previo = new CorteDeSeccion(p.Nombre, origen, ey, arriba, ey.Cruz(arriba).Unitario(),
            new V3(-ancho - 1, -1, -0.30), new V3(ancho + 1, p.DesplanteM + 1, 0), new List<LlamadaDeCorte>(), new V3(0, 0, 0));
        var vista = Despiece.Vista(doc, tipoDeCorte, previo, nombres);
        var der = V(vista.RightDirection);
        der = new V3(der.X, der.Y, 0).Unitario();

        double U(V3 q) => (q - origen).Punto(der);
        double Alto(V3 q) => q.Z - origen.Z;

        // ---- Lo que va encima: contratrabe, muro de enrase, cadena de desplante ----
        var piezas = Piezas(doc, p.Zapata, origen, ex, espesor, p.DesplanteM, U, Alto);

        // ---- Las parrillas: las varillas que aloja la zapata ----
        var (notasParrilla, rec) = Parrillas(doc, p.Zapata, ex, espesor, Alto);

        if (notasParrilla.Count == 0)
        {
            r.Avisos.Add($"«{p.Nombre}»: la zapata no aloja varillas de Revit; el corte va sin las notas de su parrilla");
        }

        var plan = PlanCimentacion.Plan(ancho, espesor, p.DesplanteM, plantillaM, piezas, notasParrilla);
        var corte = previo with { EjeX = der, Min = new V3(plan.UMin, plan.VMin, previo.Min.Z), Max = new V3(plan.UMax, plan.VMax, previo.Max.Z) };

        // La caja de recorte, ya en la derecha de la vista.
        try
        {
            var caja = vista.CropBox;
            caja.Min = new XYZ(Unidades.AInternas(plan.UMin), Unidades.AInternas(plan.VMin), caja.Min.Z);
            caja.Max = new XYZ(Unidades.AInternas(plan.UMax), Unidades.AInternas(plan.VMax), caja.Max.Z);
            vista.CropBox = caja;
        }
        catch (Exception)
        {
            r.Avisos.Add($"«{p.Nombre}»: no se pudo ajustar su recorte; ajústalo a mano");
        }

        XYZ P(double u, double v) => Punto(origen + (der * u) + (arriba * v));

        CurveLoop Lazo(IReadOnlyList<(double U, double V)> pts) =>
            CurveLoop.Create(pts.Select((q, i) => (Curve)Line.CreateBound(P(q.U, q.V), P(pts[(i + 1) % pts.Count].U, pts[(i + 1) % pts.Count].V))).ToList());

        void Region(ElementId? tipo, IReadOnlyList<(double U, double V)> pts)
        {
            var hecho = false;

            if (tipo is not null)
            {
                try
                {
                    FilledRegion.Create(doc, tipo, vista.Id, new List<CurveLoop> { Lazo(pts) });
                    hecho = true;
                }
                catch (Exception)
                {
                    // Va con su contorno.
                }
            }

            if (!hecho)
            {
                for (var i = 0; i < pts.Count; i++)
                {
                    Despiece.Linea(doc, vista, P(pts[i].U, pts[i].V), P(pts[(i + 1) % pts.Count].U, pts[(i + 1) % pts.Count].V));
                }
            }
        }

        // ---- Terreno, plantilla y nivel del terreno ----
        foreach (var lado in plan.Terreno)
        {
            Region(terreno, lado);
        }

        if (plantillaM > 0.001)
        {
            Region(concreto, plan.Plantilla);
        }

        var b2 = ancho / 2;
        Despiece.Linea(doc, vista, P(-b2 - PlanCimentacion.AireLado - 0.10, plan.VTerreno), P(b2 + PlanCimentacion.AireLado + 0.10, plan.VTerreno));
        var nivel = TextNote.Create(doc, vista.Id, P(-b2 - PlanCimentacion.AireLado, plan.VTerreno + 0.05), "Nivel del terreno", texto);
        Acomodar(doc, vista, corte, nivel, -b2 - PlanCimentacion.AireLado, plan.VTerreno + 0.03, false, abajo: true);

        // ---- Cotas: marcas cortas donde van sus lineas de referencia, y la cota entre ellas ----
        var sinCota = false;

        foreach (var c in plan.Cotas)
        {
            var refs = new ReferenceArray();
            var marcas = 0;

            foreach (var q in c.Puntos)
            {
                var m = c.Horizontal
                    ? Despiece.Linea(doc, vista, P(q, c.En + 0.012), P(q, c.En - 0.012))
                    : Despiece.Linea(doc, vista, P(c.En + 0.012, q), P(c.En - 0.012, q));

                if (m is not null)
                {
                    refs.Append(m.GeometryCurve.Reference);
                    marcas++;
                }
            }

            var linea = c.Horizontal
                ? Line.CreateBound(P(c.Puntos[0], c.En), P(c.Puntos[^1], c.En))
                : Line.CreateBound(P(c.En, c.Puntos[0]), P(c.En, c.Puntos[^1]));

            sinCota |= marcas != c.Puntos.Count || !Cadena(doc, vista, linea, refs);
        }

        if (sinCota)
        {
            r.Avisos.Add($"«{p.Nombre}»: Revit no dejó poner alguna cota; acótala a mano");
        }

        // ---- Notas con su linea recta y su flecha ----
        foreach (var n in plan.Notas)
        {
            var nota = TextNote.Create(doc, vista.Id, P(n.X, n.Y), n.Texto, texto);
            var caja = Acomodar(doc, vista, corte, nota, n.X, n.Y, n.ALaIzquierda);
            var y0 = caja is { } cj ? (cj.YMin + cj.YMax) / 2 : n.Y;
            var x0 = n.X + (n.ALaIzquierda ? 0.01 : -0.01);

            Despiece.Linea(doc, vista, P(x0, y0), P(n.PuntaX, n.PuntaY));
            Flecha(doc, vista, solido, P, (x0, y0), (n.PuntaX, n.PuntaY));
        }

        // ---- Titulo ----
        var titulo = $"ZAPATA CORRIDA \"{p.Tipo.ToUpperInvariant()}\"\rELEVACION\r"
                     + (rec > 0 ? $"Rec. {rec * 100:0.#} cm   " : string.Empty) + $"Escala 1:{PlanDespiece.Escala}";
        var tt = TextNote.Create(doc, vista.Id, P(plan.Titulo.U, plan.Titulo.V), titulo, texto);
        doc.Regenerate();

        if (Despiece.EnLaVista(tt, vista, corte) is { } ct)
        {
            Despiece.Mover(doc, tt, corte, plan.Titulo.U - ((ct.XMin + ct.XMax) / 2), plan.Titulo.V - ct.YMax);
        }

        return vista;
    }

    /// <summary>
    /// Las piezas de encima en el corte: trabes y muros PARALELOS a la zapata que pasan por el punto
    /// del corte, de su cara de arriba hasta medio metro sobre el terreno. La trabe de abajo es la
    /// contratrabe; la que va sobre el muro, la cadena de desplante.
    /// </summary>
    private static List<PiezaDeCimentacion> Piezas(
        Document doc, Element zapata, V3 origen, V3 ex, double espesor, double desplante, Func<V3, double> U, Func<V3, double> Alto)
    {
        var res = new List<(string Que, Element E, double U0, double U1, double V0, double V1)>();
        double M(double i) => Unidades.AMetros(i);
        var tol = 0.03;

        foreach (var cat in new[] { BuiltInCategory.OST_StructuralFraming, BuiltInCategory.OST_Walls })
        {
            foreach (var e in new FilteredElementCollector(doc).OfCategory(cat).WhereElementIsNotElementType())
            {
                if (e.Id == zapata.Id || e.get_BoundingBox(null) is not { } c || e.Location is not LocationCurve { Curve: Line l })
                {
                    continue;
                }

                var d = l.GetEndPoint(1) - l.GetEndPoint(0);
                var dir = new V3(d.X, d.Y, 0).Unitario();

                if (Math.Abs(dir.Punto(ex)) < 0.9
                    || M(c.Min.X) > origen.X + tol || M(c.Max.X) < origen.X - tol
                    || M(c.Min.Y) > origen.Y + tol || M(c.Max.Y) < origen.Y - tol
                    || M(c.Max.Z) - origen.Z < espesor + 0.02 || M(c.Min.Z) - origen.Z > desplante + 0.5)
                {
                    continue;
                }

                var pts = Geometria.PuntosDelSolido(e).Select(x => new V3(M(x.X), M(x.Y), M(x.Z))).ToList();

                if (pts.Count < 4)
                {
                    continue;
                }

                res.Add((cat == BuiltInCategory.OST_Walls ? "muro" : "trabe", e,
                    pts.Min(U), pts.Max(U), Math.Max(pts.Min(Alto), espesor), pts.Max(Alto)));
            }
        }

        var orden = res.OrderBy(x => x.V0).ToList();
        var lista = new List<PiezaDeCimentacion>();
        var huboMuro = false;

        foreach (var x in orden)
        {
            var tipo = doc.GetElement(x.E.GetTypeId());
            var nombreTipo = tipo?.Name ?? string.Empty;
            var id = tipo is null ? nombreTipo : (Despiece.DescripcionDe(tipo) is { Length: > 0 } dsc ? dsc : nombreTipo);

            string texto;

            if (x.Que == "muro")
            {
                huboMuro = true;
                texto = $"MURO DE ENRASE DE {nombreTipo.ToUpperInvariant()}";
            }
            else
            {
                texto = huboMuro || x.V0 > espesor + 0.10
                    ? $"CADENA DE DESPLANTE \"{id.Trim()}\""
                    : $"CONTRATRABE \"{id.Trim()}\"";
            }

            lista.Add(new PiezaDeCimentacion(x.Que, texto, x.U0, x.U1, x.V0, x.V1));
        }

        return lista;
    }

    /// <summary>
    /// Las notas de las parrillas, de las varillas de Revit que aloja la zapata: por capa (abajo o
    /// arriba) y sentido (a lo largo de la zapata o a lo ancho), su varilla y su separacion. Y el
    /// recubrimiento de abajo.
    /// </summary>
    private static (List<(string Texto, double V, bool Inferior)> Notas, double Rec) Parrillas(
        Document doc, Element zapata, V3 ex, double espesor, Func<V3, double> Alto)
    {
        double M(double i) => Unidades.AMetros(i);
        var capas = new Dictionary<(bool Inf, bool Lon), (string Varilla, double Sep, double V, double D)>();

        foreach (var e in new FilteredElementCollector(doc).OfClass(typeof(Rebar)).WhereElementIsNotElementType())
        {
            try
            {
                if (e is not Rebar rb || rb.GetHostId() != zapata.Id)
                {
                    continue;
                }

                var curvas = rb.GetCenterlineCurves(false, true, true, MultiplanarOption.IncludeOnlyPlanarCurves, 0);
                var larga = curvas.OrderByDescending(c => c.Length).FirstOrDefault();

                if (larga is null)
                {
                    continue;
                }

                var a = larga.GetEndPoint(0);
                var b = larga.GetEndPoint(1);
                var dir = new V3(M(b.X - a.X), M(b.Y - a.Y), 0).Unitario();
                var medio = new V3(M((a.X + b.X) / 2), M((a.Y + b.Y) / 2), M((a.Z + b.Z) / 2));
                var v = Alto(medio);
                var inf = v < espesor / 2;
                var lon = Math.Abs(dir.Punto(ex)) > 0.7;
                var n = rb.Quantity;
                var sep = n > 1 ? M(rb.GetShapeDrivenAccessor().ArrayLength) / (n - 1) : 0;
                var tipo = doc.GetElement(rb.GetTypeId());
                var d = tipo is RebarBarType bt ? M(bt.BarNominalDiameter) : 0;

                if (!capas.ContainsKey((inf, lon)))
                {
                    capas[(inf, lon)] = (PlanCimentacion.Varilla(tipo?.Name ?? string.Empty), sep, v, d);
                }
            }
            catch (Exception)
            {
                // Una varilla que no se puede leer no va en la nota.
            }
        }

        var notas = new List<(string, double, bool)>();
        var rec = 0.0;

        foreach (var inf in new[] { true, false })
        {
            var deLaCapa = capas.Where(c => c.Key.Inf == inf).ToList();

            if (deLaCapa.Count == 0)
            {
                continue;
            }

            var texto = PlanCimentacion.NotaParrilla(inf, deLaCapa.Select(c => (c.Value.Varilla, c.Value.Sep, c.Key.Lon)));
            var v = inf ? deLaCapa.Min(c => c.Value.V) : deLaCapa.Max(c => c.Value.V);
            notas.Add((texto, v, inf));

            if (inf)
            {
                var abajo = deLaCapa.OrderBy(c => c.Value.V).First().Value;
                rec = Math.Max(0, abajo.V - (abajo.D / 2));
            }
        }

        return (notas, rec);
    }

    /// <summary>
    /// Pone el texto con su borde derecho (o izquierdo) en X y su centro en Y; con <paramref name="abajo"/>,
    /// su borde de abajo en Y. Devuelve donde quedo.
    /// </summary>
    private static (double XMin, double XMax, double YMin, double YMax)? Acomodar(
        Document doc, View vista, CorteDeSeccion corte, TextNote nota, double x, double y, bool derechoEnX, bool abajo = false)
    {
        doc.Regenerate();

        if (Despiece.EnLaVista(nota, vista, corte) is not { } c)
        {
            return null;
        }

        var dx = derechoEnX ? x - c.XMax : x - c.XMin;
        var dy = abajo ? y - c.YMin : y - ((c.YMin + c.YMax) / 2);
        Despiece.Mover(doc, nota, corte, dx, dy);

        return (c.XMin + dx, c.XMax + dx, c.YMin + dy, c.YMax + dy);
    }

    /// <summary>La flecha rellena en la punta de la nota: un triangulo de 1.5 cm a lo largo de su linea.</summary>
    private static void Flecha(
        Document doc, View vista, ElementId? solido, Func<double, double, XYZ> P, (double U, double V) de, (double U, double V) punta)
    {
        var du = punta.U - de.U;
        var dv = punta.V - de.V;
        var l = Math.Sqrt((du * du) + (dv * dv));

        if (l < 0.02)
        {
            return;
        }

        var (tu, tv) = (du / l, dv / l);
        var (nu, nv) = (-tv, tu);
        const double largo = 0.015, medio = 0.004;
        var bu = punta.U - (tu * largo);
        var bv = punta.V - (tv * largo);
        var a = P(punta.U, punta.V);
        var b = P(bu + (nu * medio), bv + (nv * medio));
        var c = P(bu - (nu * medio), bv - (nv * medio));

        try
        {
            if (solido is not null)
            {
                FilledRegion.Create(doc, solido, vista.Id, new List<CurveLoop>
                {
                    CurveLoop.Create(new List<Curve> { Line.CreateBound(a, b), Line.CreateBound(b, c), Line.CreateBound(c, a) })
                });
                return;
            }
        }
        catch (Exception)
        {
            // Va con lineas.
        }

        Despiece.Linea(doc, vista, a, b);
        Despiece.Linea(doc, vista, b, c);
        Despiece.Linea(doc, vista, c, a);
    }

    /// <summary>Una cota en cadena entre todas las referencias, en una subtransaccion: si Revit la rechaza, no queda nada.</summary>
    private static bool Cadena(Document doc, View vista, Line linea, ReferenceArray refs)
    {
        using var sub = new SubTransaction(doc);
        sub.Start();

        try
        {
            var cota = doc.Create.NewDimension(vista, linea, refs);
            doc.Regenerate();

            if (cota is not null && cota.IsValidObject)
            {
                sub.Commit();
                return true;
            }
        }
        catch (Exception)
        {
            // Se deshace abajo.
        }

        sub.RollBack();
        return false;
    }

    /// <summary>
    /// Un tipo de region rellena con un patron de DIBUJO cuyo nombre lleve alguna de esas palabras: el
    /// que ya se llame asi, o una copia del primer tipo con ese patron. Null si no hay patron.
    /// </summary>
    private static ElementId? TipoDeRegion(Document doc, string nombre, string[] palabras)
    {
        try
        {
            var tipos = new FilteredElementCollector(doc).OfClass(typeof(FilledRegionType)).OfType<FilledRegionType>().ToList();

            if (tipos.FirstOrDefault(t => t.Name == nombre) is { } ya)
            {
                return ya.Id;
            }

            var patron = new FilteredElementCollector(doc).OfClass(typeof(FillPatternElement)).OfType<FillPatternElement>()
                .FirstOrDefault(f =>
                {
                    var fp = f.GetFillPattern();
                    var n = (f.Name ?? fp.Name ?? string.Empty).ToUpperInvariant();
                    return fp.Target == FillPatternTarget.Drafting && !fp.IsSolidFill && palabras.Any(n.Contains);
                });

            if (patron is null || tipos.Count == 0)
            {
                return null;
            }

            if (tipos[0].Duplicate(nombre) is FilledRegionType nuevo)
            {
                nuevo.ForegroundPatternId = patron.Id;
                return nuevo.Id;
            }

            return null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static XYZ Punto(V3 p) => new(Unidades.AInternas(p.X), Unidades.AInternas(p.Y), Unidades.AInternas(p.Z));
}
