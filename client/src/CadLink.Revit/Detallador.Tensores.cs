using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;
using CadLink.Revit.Nucleo;

namespace CadLink.Revit;

// ============================================================================
//  TENSORES DE VARILLA A COLUMNAS, EN REVIT
//
//  El nucleo (Tensores.cs) arma cada conexion. Aqui:
//
//    - se mide cada tensor de lo que Revit dibujo: su eje, sus puntas y su diametro;
//    - en cada punta se sigue el eje del tensor hasta 60 cm mas alla: la primera columna de acero
//      que atraviesa -o, si no hay, la primera viga- es su apoyo, y de ella se leen la cara por
//      donde entra el eje, la cara por donde sale de esa placa y hacia donde corre la pieza;
//    - lo que arma el nucleo se vuelve solidos: la placa, sus dos filetes y la tornilleria, cada
//      cosa con su material y con la llave de la punta para cambiarla al volver a ponerla;
//    - si se pide, la pieza de Revit se alarga o se acorta para que termine en su rosca.
// ============================================================================

internal static partial class Detallador
{
    /// <summary>Un tensor elegido en el modelo y lo que se le midio; null si no es una varilla.</summary>
    public sealed record TensorElegido(Element Pieza, TensorMedido? Medido);

    /// <summary>Mide cada pieza como tensor, antes del cuadro, para decir cuantos son.</summary>
    public static List<TensorElegido> MedirTensores(IEnumerable<Element> piezas) =>
        piezas.Select(e => new TensorElegido(e, MedirTensor(e))).ToList();

    /// <summary>
    /// El tensor, de su geometria. La direccion de su linea de Revit hace que la punta 0 sea la del
    /// arranque de la linea: asi se sabe que punta de la linea mover al ajustar el largo.
    /// </summary>
    private static TensorMedido? MedirTensor(Element e)
    {
        try
        {
            var eje = e.Location is LocationCurve lc && lc.Curve is Line linea
                ? V((linea.GetEndPoint(1) - linea.GetEndPoint(0)).Normalize())
                : default;
            var (_, puntos, volumen) = CarasYPuntos(e);
            return Tensores.Medir(e.Id.Value, puntos, volumen, eje);
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>
    /// Pone la conexion de cada punta de los tensores elegidos a la columna o viga a la que llega.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Ajustar el largo</b>: un tensor modelado de eje a eje de columna atravesaria la placa, la
    /// tuerca y media columna. Se le sueltan las puntas -sin union, como «Soltar piezas»- para que
    /// Revit no lo recorte por su cuenta, se mide de nuevo y se mueve cada punta de su linea lo que
    /// pide el nucleo. Si despues de moverla su solido no termina donde debe, la punta roscada va
    /// como pieza aparte y se avisa: el tensor nunca se queda sin llegar a su tuerca.
    /// </para>
    /// <para>
    /// Cada punta lleva su llave, <c>CadLink|Tensor|&lt;id&gt;|&lt;punta&gt;</c>, con la placa en
    /// <c>…|placa</c> y los filetes en <c>…|soldadura</c>: volver a conectarla la cambia entera.
    /// </para>
    /// </remarks>
    public static ResultadoDetalles TensoresAColumnas(Document doc, IReadOnlyList<TensorElegido> tensores, OpcionesTensor o)
    {
        return EnTransaccion(doc, "Tensores a columnas (CadLink)", r =>
        {
            var acero = Solidos.Acero(doc);
            var tornilleria = Solidos.Anclas(doc);
            var soldadura = Solidos.Soldadura(doc);
            var categoria = Solidos.Categoria(doc, BuiltInCategory.OST_StructConnections, BuiltInCategory.OST_GenericModel);
            var elegidos = tensores.Select(x => x.Pieza.Id.Value).ToHashSet();
            var puntas = 0;
            var ajustados = 0;

            foreach (var elegido in tensores)
            {
                var pieza = elegido.Pieza;
                var donde = $"«tensor {pieza.Id.Value}»";

                if (elegido.Medido is not { } medido)
                {
                    r.Errores.Add($"{donde}: No es un tensor: tiene que ser una varilla recta, redonda y llena, mucho mas larga que gruesa.");
                    continue;
                }

                try
                {
                    var t = medido;
                    var avisos = new List<string>();
                    var viga = o.AjustarLargo && pieza is FamilyInstance fi
                               && fi.Category?.BuiltInCategory == BuiltInCategory.OST_StructuralFraming
                               && fi.Location is LocationCurve { Curve: Line }
                        ? fi
                        : null;

                    // ---- 1. La conexion de cada punta, con el tensor como esta ----
                    List<PuntaDeTensor> Conectar(TensorMedido tensor, List<string> dichos)
                    {
                        var res = new List<PuntaDeTensor>();

                        for (var extremo = 0; extremo <= 1; extremo++)
                        {
                            var (apoyo, motivo) = ApoyoDelTensor(doc, tensor, extremo, elegidos);

                            if (apoyo is null)
                            {
                                dichos.Add(motivo);
                            }
                            else if (Tensores.Punta(tensor, extremo, apoyo, o, dichos) is { } punta)
                            {
                                res.Add(punta);
                            }
                        }

                        return res;
                    }

                    var conexiones = Conectar(t, avisos);

                    // ---- 2. Las puntas sueltas, para que Revit no lo recorte en la columna ----
                    // Solo si alguna punta se va a conectar: un tensor que no llega a nada se queda
                    // como estaba. Suelto, su solido cambia, asi que se mide y se conecta de nuevo.
                    if (viga is not null && conexiones.Count > 0)
                    {
                        for (var k = 0; k <= 1; k++)
                        {
                            if (StructuralFramingUtils.IsJoinAllowedAtEnd(viga, k))
                            {
                                StructuralFramingUtils.DisallowJoinAtEnd(viga, k);
                            }
                        }

                        doc.Regenerate();

                        if (MedirTensor(pieza) is { } suelto)
                        {
                            t = suelto;
                            avisos.Clear();
                            conexiones = Conectar(t, avisos);
                        }
                    }

                    if (conexiones.Count == 0)
                    {
                        foreach (var a in avisos.Distinct())
                        {
                            r.Avisos.Add($"{donde}: {a}");
                        }

                        continue;
                    }

                    // ---- 3. El largo, hasta la contratuerca ----
                    var ajustada = new bool[2];

                    if (viga?.Location is LocationCurve lc && lc.Curve is Line linea)
                    {
                        var p0 = linea.GetEndPoint(0);
                        var p1 = linea.GetEndPoint(1);
                        var dir = (p1 - p0).Normalize();

                        foreach (var c in conexiones)
                        {
                            var mueve = Unidades.AInternas(c.AjusteM);

                            if (c.Extremo == 0)
                            {
                                p0 -= dir * mueve;
                            }
                            else
                            {
                                p1 += dir * mueve;
                            }
                        }

                        if ((p1 - p0).DotProduct(dir) > Unidades.AInternas(0.05))
                        {
                            lc.Curve = Line.CreateBound(p0, p1);
                            doc.Regenerate();

                            if (MedirTensor(pieza) is { } nuevo)
                            {
                                foreach (var c in conexiones)
                                {
                                    ajustada[c.Extremo] = (nuevo.Punta(c.Extremo) - c.Fin).Largo < 0.003;
                                }
                            }
                        }

                        if (conexiones.Any(c => !ajustada[c.Extremo]))
                        {
                            avisos.Add("no se pudo ajustar su largo hasta la contratuerca: su punta roscada va como pieza aparte");
                        }
                        else
                        {
                            ajustados++;
                        }
                    }

                    // ---- 4. Los solidos de cada punta ----
                    var cambio = false;

                    foreach (var c in conexiones)
                    {
                        var llave = LlaveDetalle.De(ClaseDetalle.Tensor, pieza.Id.Value, c.Extremo);

                        // Si la pieza de Revit ya llega a su tuerca, la punta roscada es ella misma.
                        var piezas = ajustada[c.Extremo]
                            ? c.Piezas.Where(q => q.Parte != ParteDePerno.Vastago).ToList()
                            : c.Piezas;
                        var auxiliar = Math.Abs(c.Direccion.Z) < 0.9 ? new V3(0, 0, 1) : new V3(1, 0, 0);
                        var ex = auxiliar.Cruz(c.Direccion).Unitario();

                        var tuercas = SolidosDelPerno(piezas, c.Origen, c.Direccion, ex, tornilleria, c.BiselNormal);
                        var placa = c.Placa is { } pl ? SolidoDePlaca(pl, acero) : null;
                        var filetes = c.Cordones.Select(x => (GeometryObject)SolidoDeCordon(x, soldadura)).ToList();

                        cambio |= Solidos.Borrar(doc, llave) > 0;

                        Solidos.Forma(doc, categoria, tuercas, llave, "CadLink: " + c.Rotulo, string.Empty);

                        if (placa is not null)
                        {
                            Solidos.Forma(doc, categoria, new List<GeometryObject> { placa }, llave + "|placa",
                                "CadLink: " + c.RotuloPlaca, string.Empty);
                        }

                        if (filetes.Count > 0)
                        {
                            Solidos.Forma(doc, categoria, filetes, llave + "|soldadura", "CadLink: " + c.RotuloSoldadura, string.Empty);
                        }

                        puntas++;
                    }

                    foreach (var a in avisos.Distinct())
                    {
                        r.Avisos.Add($"{donde}: {a}");
                    }

                    r.Hechas++;

                    if (cambio)
                    {
                        r.Reemplazadas++;
                    }
                }
                catch (Exception e)
                {
                    r.Errores.Add($"{donde}: No se pudo conectar. {e.Message}");
                }
            }

            r.Detalle = $"{puntas} punta(s) conectada(s)"
                        + (ajustados > 0 ? $", {ajustados} tensor(es) ajustado(s) hasta su contratuerca" : string.Empty);
        });
    }

    /// <summary>
    /// Lo que encuentra el eje del tensor al seguir de largo desde su punta: la primera columna de
    /// acero que atraviesa y, si no hay ninguna, la primera viga. Null, con el motivo, si no hay nada.
    /// </summary>
    /// <remarks>
    /// La linea arranca dentro del tensor -medio metro antes de su punta, o menos si es corto- para
    /// encontrar tambien la columna de un tensor modelado hasta su eje, que ya la atraviesa.
    /// </remarks>
    private static (ApoyoDeTensor? Apoyo, string Motivo) ApoyoDelTensor(Document doc, TensorMedido t, int extremo, HashSet<long> tensores)
    {
        var d = t.HaciaFuera(extremo);
        var a = Xyz(t.Punta(extremo) - (d * Math.Min(0.5, 0.45 * t.Largo)));
        var b = Xyz(t.Punta(extremo) + (d * Tensores.BuscarM));
        var dd = Dir(d);
        var linea = Line.CreateBound(a, b);
        var h = Unidades.AInternas(0.01);
        var caja = new Outline(
            new XYZ(Math.Min(a.X, b.X) - h, Math.Min(a.Y, b.Y) - h, Math.Min(a.Z, b.Z) - h),
            new XYZ(Math.Max(a.X, b.X) + h, Math.Max(a.Y, b.Y) + h, Math.Max(a.Z, b.Z) + h));
        var opciones = new SolidCurveIntersectionOptions();
        var tolerancia = Unidades.AInternas(0.001);

        foreach (var cat in new[] { BuiltInCategory.OST_StructuralColumns, BuiltInCategory.OST_StructuralFraming })
        {
            Element? pieza = null;
            Solid? solido = null;
            List<(double T0, double T1)> tramos = new();

            var cerca = new FilteredElementCollector(doc)
                .OfCategory(cat)
                .WhereElementIsNotElementType()
                .WherePasses(new BoundingBoxIntersectsFilter(caja));

            foreach (var e in cerca)
            {
                if (tensores.Contains(e.Id.Value))
                {
                    continue;
                }

                foreach (var s in SolidosDe(e))
                {
                    SolidCurveIntersection cortes;

                    try
                    {
                        cortes = s.IntersectWithCurve(linea, opciones);
                    }
                    catch (Exception)
                    {
                        continue;
                    }

                    if (cortes is null)
                    {
                        continue;
                    }

                    var deEste = new List<(double T0, double T1)>();

                    for (var i = 0; i < cortes.SegmentCount; i++)
                    {
                        var tramo = cortes.GetCurveSegment(i);
                        var t0 = (tramo.GetEndPoint(0) - a).DotProduct(dd);
                        var t1 = (tramo.GetEndPoint(1) - a).DotProduct(dd);
                        deEste.Add((Math.Min(t0, t1), Math.Max(t0, t1)));
                    }

                    // Un tramo que empieza en el arranque de la linea no tiene cara de entrada: la
                    // linea ya iba dentro de esa pieza.
                    deEste = deEste.Where(x => x.T0 > tolerancia).OrderBy(x => x.T0).ToList();

                    if (deEste.Count > 0 && (tramos.Count == 0 || deEste[0].T0 < tramos[0].T0))
                    {
                        pieza = e;
                        solido = s;
                        tramos = deEste;
                    }
                }
            }

            if (pieza is null || solido is null)
            {
                continue;
            }

            var nombre = cat == BuiltInCategory.OST_StructuralColumns ? $"columna {pieza.Id.Value}" : $"viga {pieza.Id.Value}";

            if (pieza is FamilyInstance fi && EsDeConcreto(fi))
            {
                return (null, $"la punta {extremo + 1} llega a la {nombre}, que es de concreto: ahi va un ancla, no esta conexion");
            }

            var entrada = a + (dd * tramos[0].T0);
            var salida = a + (dd * tramos[0].T1);
            var normalEntrada = NormalDeCara(solido, entrada, dd, -1, tolerancia) ?? dd.Negate();
            var normalSalida = NormalDeCara(solido, salida, dd, 1, tolerancia) ?? dd;
            var libre = tramos.Count > 1 ? Unidades.AMetros(tramos[1].T0 - tramos[0].T1) : double.PositiveInfinity;
            var eje = pieza.Location is LocationCurve lc && lc.Curve is Line l
                ? V((l.GetEndPoint(1) - l.GetEndPoint(0)).Normalize())
                : new V3(0, 0, 1);

            return (new ApoyoDeTensor(pieza.Id.Value, nombre, Vm(entrada), V(normalEntrada), Vm(salida), V(normalSalida), eje, libre),
                string.Empty);
        }

        return (null, $"la punta {extremo + 1} no llega a ninguna columna ni viga a menos de {Cm(Tensores.BuscarM)} cm, siguiendo su eje");
    }

    /// <summary>
    /// La normal de la cara plana del solido que pasa por ese punto: la que mira contra el tensor
    /// (<paramref name="signo"/> -1, la de entrada) o a su favor (+1, la de salida).
    /// </summary>
    private static XYZ? NormalDeCara(Solid s, XYZ punto, XYZ d, int signo, double tolerancia)
    {
        XYZ? mejor = null;
        var cerca = tolerancia;

        foreach (var f in s.Faces)
        {
            if (f is PlanarFace pf && pf.FaceNormal.DotProduct(d) * signo > 0.05)
            {
                var distancia = Math.Abs(pf.FaceNormal.DotProduct(punto - pf.Origin));

                if (distancia <= cerca)
                {
                    cerca = distancia;
                    mejor = pf.FaceNormal;
                }
            }
        }

        return mejor;
    }

    /// <summary>Una placa del nucleo como solido: su contorno extruido su espesor.</summary>
    private static Solid SolidoDePlaca(PlacaPieza pl, ElementId material)
    {
        var puntos = pl.Contorno.Select(c => Xyz(pl.Punto(c.U, c.V))).ToList();

        return GeometryCreationUtilities.CreateExtrusionGeometry(
            new List<CurveLoop> { Solidos.Poligono(puntos) }, Dir(pl.N), Unidades.AInternas(pl.Espesor),
            new SolidOptions(material, ElementId.InvalidElementId));
    }

    /// <summary>Un filete del nucleo como solido: su triangulo extruido a lo largo del cordon.</summary>
    private static Solid SolidoDeCordon(CordonPieza c, ElementId material)
    {
        var a = Xyz(c.P0);
        var b = Xyz(c.P1);
        var triangulo = new List<XYZ> { a, Xyz(c.P0 + (c.Pata1 * c.Lado)), Xyz(c.P0 + (c.Pata2 * c.Lado)) };

        return GeometryCreationUtilities.CreateExtrusionGeometry(
            new List<CurveLoop> { Solidos.Poligono(triangulo) }, (b - a).Normalize(), (b - a).GetLength(),
            new SolidOptions(material, ElementId.InvalidElementId));
    }

    /// <summary>
    /// Lo que del solido queda del lado de <paramref name="normal"/> del plano que pasa por
    /// <paramref name="punto"/>: asi se corta la rondana biselada con la cara donde se asienta.
    /// </summary>
    /// <param name="lado">Lo que mide la pieza, en unidades internas: el corte se hace con una caja de tres veces eso.</param>
    private static Solid CortadoPorPlano(Solid solido, XYZ punto, XYZ normal, double lado, ElementId material)
    {
        var n = normal.Normalize();
        var (u, v) = Solidos.Perpendiculares(n);
        var l = 3 * lado;
        var detras = Solidos.Caja(punto, u, v, n, new CajaLocal("corte", -l, l, -l, l, -l, 0), material);

        return Solidos.Restar(solido, detras);
    }
}
