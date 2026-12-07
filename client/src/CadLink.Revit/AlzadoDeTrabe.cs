using Autodesk.Revit.DB;
using CadLink.Revit.Nucleo;

namespace CadLink.Revit;

/// <summary>
/// Lo que se dibuja en el ALZADO de una trabe, como en AutoCAD: una cota por cada juego de varillas
/// con su texto («3 Varillas Superiores #5C», los bastones con su largo), la cadena de las zonas de
/// estribos («Est. #3 @ 6 cm») y debajo sus largos (L/4, L/2), el peralte, las marcas de los cortes
/// (A, B…) y el titulo. Las cotas van entre marcas cortas de linea de detalle, con el texto en lugar
/// del numero.
/// </summary>
internal static class AlzadoDeTrabe
{
    public static void Dibujar(
        Document doc, View vista, CorteDeSeccion plan, ArmadoJson a, FamilyInstance pieza, MarcoPieza m,
        ElementId tipoDeTexto, ResultadoArmado r)
    {
        try
        {
            var estribos = Armador.EstribosDe(pieza, a, m);
            var cortes = PlanAlzado.PuntosDeCorte(a, m.LargoM);
            var p = PlanAlzado.Plan(a, m.LargoM, estribos, cortes);

            // En el corte: S a lo largo desde el paño de arranque, V desde la cara de abajo, por el
            // medio del ancho (el plano de la vista).
            XYZ P(double sM, double vM) => Punto(m.En(a.BaseCm / 2, vM * 100, sM));

            // El recorte: lo que ocupan las cotas, y 60 cm de columna a cada lado.
            var h = a.AlturaCm / 100;

            try
            {
                var caja = vista.CropBox;
                caja.Min = new XYZ(caja.Min.X, Unidades.AInternas(p.VMin - (h / 2) - 0.10), caja.Min.Z);
                caja.Max = new XYZ(caja.Max.X, Unidades.AInternas(p.VMax - (h / 2) + 0.05), caja.Max.Z);
                vista.CropBox = caja;
            }
            catch (Exception)
            {
                // Se queda el recorte de antes.
            }

            var sinCota = 0;

            foreach (var c in p.Cotas)
            {
                var refs = new ReferenceArray();
                var marcas = 0;
                const double d = 0.012;

                foreach (var q in c.Puntos)
                {
                    var marca = c.Horizontal
                        ? Despiece.Linea(doc, vista, P(q, c.En - d), P(q, c.En + d))
                        : Despiece.Linea(doc, vista, P(c.En - d, q), P(c.En + d, q));

                    if (marca is not null)
                    {
                        refs.Append(marca.GeometryCurve.Reference);
                        marcas++;
                    }
                }

                var linea = c.Horizontal
                    ? Line.CreateBound(P(c.Puntos[0], c.En), P(c.Puntos[^1], c.En))
                    : Line.CreateBound(P(c.En, c.Puntos[0]), P(c.En, c.Puntos[^1]));

                if (marcas != c.Puntos.Count || !Cota(doc, vista, linea, refs, c.Textos, c.Encima))
                {
                    sinCota++;
                }
            }

            // Las marcas de los cortes: una raya arriba y otra abajo de la trabe, con su letra.
            foreach (var (s, letra) in p.Cortes)
            {
                foreach (var (v0, v1, vt) in new[] { (h + 0.02, h + 0.10, h + 0.13), (-0.02, -0.10, -0.13) })
                {
                    Despiece.Linea(doc, vista, P(s, v0), P(s, v1));
                    Texto(doc, vista, plan, tipoDeTexto, P(s, vt), letra);
                }
            }

            Texto(doc, vista, plan, tipoDeTexto, P(m.LargoM / 2, p.VTitulo), p.Titulo, arriba: true);

            if (sinCota > 0)
            {
                r.Avisos.Add($"«{plan.Nombre}»: Revit no dejó poner {sinCota} cota(s) del alzado; acótalas a mano");
            }

            if (estribos.Count > 0 && RecetaArmado.ParaLargo(a, m.LargoM).EstribosM.Count != estribos.Count)
            {
                r.Avisos.Add($"«{plan.Nombre}»: los estribos se juntaron donde llega la trabe secundaria");
            }
        }
        catch (Exception e)
        {
            r.Avisos.Add($"«{plan.Nombre}»: el alzado quedó sin cotas ni textos: {e.Message}");
        }
    }

    /// <summary>La cota entre todas las marcas, con el texto de cada tramo en lugar del numero.</summary>
    private static bool Cota(Document doc, View vista, Line linea, ReferenceArray refs, IReadOnlyList<string?> textos, string? encima = null)
    {
        using var sub = new SubTransaction(doc);
        sub.Start();

        try
        {
            var cota = doc.Create.NewDimension(vista, linea, refs);
            doc.Regenerate();

            if (cota is null || !cota.IsValidObject)
            {
                sub.RollBack();
                return false;
            }

            try
            {
                if (encima is { Length: > 0 })
                {
                    cota.Above = encima;
                }

                if (cota.NumberOfSegments <= 1)
                {
                    if (textos.Count > 0 && textos[0] is { Length: > 0 } t)
                    {
                        cota.ValueOverride = t;
                    }
                }
                else
                {
                    var k = 0;

                    foreach (DimensionSegment seg in cota.Segments)
                    {
                        if (k < textos.Count && textos[k] is { Length: > 0 } t)
                        {
                            seg.ValueOverride = t;
                        }

                        k++;
                    }
                }
            }
            catch (Exception)
            {
                // Si Revit no deja cambiar el texto, se queda el numero.
            }

            sub.Commit();
            return true;
        }
        catch (Exception)
        {
            sub.RollBack();
            return false;
        }
    }

    /// <summary>Un texto centrado en el punto (con <paramref name="arriba"/>, colgado de su borde de arriba).</summary>
    private static void Texto(Document doc, View vista, CorteDeSeccion plan, ElementId tipo, XYZ en, string texto, bool arriba = false)
    {
        try
        {
            var nota = TextNote.Create(doc, vista.Id, en, texto, tipo);
            doc.Regenerate();

            var donde = new V3(Unidades.AMetros(en.X), Unidades.AMetros(en.Y), Unidades.AMetros(en.Z)) - plan.Origen;
            var x = donde.Punto(plan.EjeX);
            var y = donde.Punto(plan.EjeY);

            if (Despiece.EnLaVista(nota, vista, plan) is { } c)
            {
                Despiece.Mover(doc, nota, plan, x - ((c.XMin + c.XMax) / 2), arriba ? y - c.YMax : y - ((c.YMin + c.YMax) / 2));
            }
        }
        catch (Exception)
        {
            // Sin ese texto.
        }
    }

    private static XYZ Punto(V3 p) => new(Unidades.AInternas(p.X), Unidades.AInternas(p.Y), Unidades.AInternas(p.Z));
}
