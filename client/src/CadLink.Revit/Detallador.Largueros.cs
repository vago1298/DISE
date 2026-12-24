using Autodesk.Revit.DB;
using CadLink.Revit.Nucleo;

namespace CadLink.Revit;

// ============================================================================
//  EL PANEL «LARGUEROS» EN REVIT: TORNILLOS EN ANGULOS Y CONTRAFLAMBEO
//
//  Las decisiones son del nucleo (TornillosEnAngulos.cs, Contraflambeo.cs). Aqui solo:
//
//    - se le dan las caras planas y los vertices de cada pieza, en METROS, para que mida el
//      angulo o el larguero de lo que Revit dibujo;
//    - se prueba con una LINEA por el eje de cada tornillo que hay detras y dentro del ala: que
//      piezas atraviesa, de donde a donde y de que material son. Con eso el nucleo sabe si el
//      tornillo aprieta acero (tornillo pasante) o se mete en concreto (ancla);
//    - lo que el nucleo arma se vuelve solidos: un DirectShape por tornillo, ancla o redondo,
//      con su cabeza, rondanas y tuercas, y con su llave para cambiarlo al volver a ponerlo.
//
//  Todo en una sola transaccion por boton, como los demas detalles: un Ctrl+Z lo deshace.
// ============================================================================

internal static partial class Detallador
{
    /// <summary>Hasta donde se busca lo que hay detras o dentro de un ala: mas que cualquier muro.</summary>
    private const double SondaM = 0.6;

    /// <summary>Un angulo elegido en el modelo y lo que se le midio; null si no es un angulo.</summary>
    public sealed record AnguloElegido(Element Pieza, AnguloMedido? Medido);

    /// <summary>Un larguero elegido y lo que se le midio; null si no tiene un alma que atravesar.</summary>
    public sealed record LargueroElegido(Element Pieza, LargueroMedido? Medido);

    // ======================================================================
    //  MEDIR LO ELEGIDO
    // ======================================================================

    /// <summary>
    /// Mide cada pieza como angulo. Se hace ANTES del cuadro, para proponer el diametro que cabe
    /// en el ala mas angosta de los elegidos.
    /// </summary>
    public static List<AnguloElegido> MedirAngulos(IEnumerable<Element> piezas)
    {
        var res = new List<AnguloElegido>();

        foreach (var e in piezas)
        {
            AnguloMedido? medido = null;

            try
            {
                var (caras, puntos, volumen) = CarasYPuntos(e);
                medido = Angulos.Medir(caras, puntos, volumen);
            }
            catch (Exception)
            {
                // Una geometria que Revit no deja leer no es un angulo que se pueda medir: sale en el
                // informe como tal, y las demas piezas siguen.
            }

            res.Add(new AnguloElegido(e, medido));
        }

        return res;
    }

    /// <summary>
    /// Mide cada pieza como larguero. La direccion de su linea de Revit, si la tiene, ayuda a
    /// encontrar su eje; una forma generica no tiene linea y el eje sale de sus caras.
    /// </summary>
    public static List<LargueroElegido> MedirLargueros(IEnumerable<Element> piezas)
    {
        var res = new List<LargueroElegido>();

        foreach (var e in piezas)
        {
            LargueroMedido? medido = null;

            try
            {
                var eje = e.Location is LocationCurve lc && lc.Curve is Line linea
                    ? V((linea.GetEndPoint(1) - linea.GetEndPoint(0)).Normalize())
                    : default;
                var (caras, puntos, _) = CarasYPuntos(e);
                medido = Contraflambeo.Medir(e.Id.Value, caras, puntos, eje);
            }
            catch (Exception)
            {
                // Igual que con los angulos: sin geometria legible no se mide, y se dice.
            }

            res.Add(new LargueroElegido(e, medido));
        }

        return res;
    }

    /// <summary>Las caras planas, los vertices y el volumen de la pieza, en METROS, como los pide el nucleo.</summary>
    /// <remarks>
    /// <see cref="Unidades"/> solo convierte largos: un area se convierte dos veces y un volumen
    /// tres, que es lo que son (pie² y pie³).
    /// </remarks>
    private static (List<CaraDeSolido> Caras, List<V3> Puntos, double Volumen) CarasYPuntos(Element e)
    {
        var caras = new List<CaraDeSolido>();
        var volumen = 0.0;

        foreach (var s in SolidosDe(e))
        {
            volumen += s.Volume;

            foreach (var f in s.Faces)
            {
                if (f is PlanarFace pf)
                {
                    caras.Add(new CaraDeSolido(V(pf.FaceNormal), Vm(pf.Origin), Unidades.AMetros(Unidades.AMetros(pf.Area))));
                }
            }
        }

        var puntos = Geometria.PuntosDelSolido(e).Select(Vm).ToList();

        return (caras, puntos, Unidades.AMetros(Unidades.AMetros(Unidades.AMetros(volumen))));
    }

    /// <summary>Un punto de Revit (pies) en metros.</summary>
    private static V3 Vm(XYZ p) => new(Unidades.AMetros(p.X), Unidades.AMetros(p.Y), Unidades.AMetros(p.Z));

    /// <summary>Un punto del nucleo (metros) en pies.</summary>
    private static XYZ Xyz(V3 p) => new(Unidades.AInternas(p.X), Unidades.AInternas(p.Y), Unidades.AInternas(p.Z));

    /// <summary>Una direccion del nucleo: no lleva unidades.</summary>
    private static XYZ Dir(V3 d) => new XYZ(d.X, d.Y, d.Z).Normalize();

    // ======================================================================
    //  TORNILLOS EN ANGULOS
    // ======================================================================

    /// <summary>
    /// Pone tornillos y anclas en las alas de los angulos: en el gramil de cada ala, a lo largo del
    /// angulo, y de lo que toca cada uno sale si es tornillo pasante o ancla.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Cada clase lleva su llave</b>: <c>…|tornillo|0</c> y <c>…|ancla|0</c>. Asi se pueden poner
    /// en dos pasadas con distinto diametro -tornillos de 1/2" al larguero y anclas de 5/8" al muro-
    /// sin que la segunda borre la primera: «solo concreto» cambia las anclas y deja los tornillos.
    /// </para>
    /// <para>
    /// <b>Espalda con espalda</b>: lo que se pone en esta misma corrida se recuerda, y un angulo cuya
    /// ala cae en el eje de un tornillo que ya se puso no lleva otro; ese tornillo ya los atraviesa a
    /// los dos. Lo que ya estaba de antes lo encuentra la linea de prueba.
    /// </para>
    /// </remarks>
    public static ResultadoDetalles TornillosEnAngulos(Document doc, IReadOnlyList<AnguloElegido> angulos, OpcionesTornillos o)
    {
        return EnTransaccion(doc, "Tornillos en ángulos (CadLink)", r =>
        {
            var mat = Solidos.Anclas(doc);
            var categoria = Solidos.Categoria(doc, BuiltInCategory.OST_StructConnections, BuiltInCategory.OST_GenericModel);
            var m = Tornilleria.Medidas(o.DiametroM);
            var sonda = new Sonda(doc);
            var hechos = new List<(V3 Cero, V3 Hacia, double Desde, double Hasta)>();
            var tornillos = 0;
            var anclas = 0;

            foreach (var elegido in angulos)
            {
                var pieza = elegido.Pieza;
                var donde = $"«ángulo {pieza.Id.Value}»";

                if (elegido.Medido is not { } ang)
                {
                    r.Errores.Add($"{donde}: No se reconoce como angulo: sus caras no forman una L (¿es una placa, una canal o una te?).");
                    continue;
                }

                try
                {
                    var llave = LlaveDetalle.De(ClaseDetalle.TornillosAngulo, pieza.Id.Value);
                    var avisos = new List<string>();
                    var nuevos = new List<(List<GeometryObject> Cuerpo, string Rotulo, bool Ancla, V3 Cero, V3 Hacia, (double Desde, double Hasta) Largo)>();
                    var repetidos = 0;
                    var fuera = 0;

                    foreach (var (ala, otra) in new[] { (ang.AlaA, ang.AlaB), (ang.AlaB, ang.AlaA) })
                    {
                        avisos.AddRange(Tornilleria.Problemas(ala.Ancho, otra.Espesor, m));
                        var gramil = Tornilleria.GramilUsual(ala.Ancho);

                        foreach (var s in TornillosEnAngulo.AlLargo(ang.Largo, m, o.PorAla, o.SeparacionM, avisos))
                        {
                            // El centro del barreno en la cara de FUERA del ala, y a medio espesor: de ahi
                            // arrancan las lineas de prueba, dentro del propio angulo, para no fallar por
                            // una cara que coincide justo con la del apoyo.
                            var enCara = ang.Talon + (ang.Eje * s) + (ala.Hacia * gramil);
                            var medio = enCara - (ala.Fuera * (ala.Espesor / 2));

                            if (hechos.Any(h => Tornilleria.MismoEje(h.Cero, h.Hacia, h.Desde, h.Hasta, enCara, ala.Fuera, m.DiametroM)))
                            {
                                repetidos++;
                                continue;
                            }

                            var atras = sonda.Probar(medio, ala.Fuera, ala.Espesor / 2, pieza.Id, llave);
                            var dentro = sonda.Probar(medio, -ala.Fuera, ala.Espesor / 2, pieza.Id, llave);
                            var apoyo = TornillosEnAngulo.Apoyo(atras, dentro);

                            if (apoyo.YaHayTornillo)
                            {
                                repetidos++;
                                continue;
                            }

                            if (!TornillosEnAngulo.Lleva(apoyo, o.Alas))
                            {
                                fuera++;
                                continue;
                            }

                            var perno = TornillosEnAngulo.Armar(apoyo, ala.Espesor, m, o, avisos);

                            // El cero de las piezas es la cara LIBRE del ala -la que no toca lo que se
                            // aprieta- y crecen hacia lo que se aprieta.
                            var (cero, hacia) = apoyo.Lado == LadoDelApoyo.Dentro
                                ? (enCara, -ala.Fuera)
                                : (enCara - (ala.Fuera * ala.Espesor), ala.Fuera);

                            nuevos.Add((SolidosDelPerno(perno.Piezas, cero, hacia, ang.Eje, mat),
                                $"{perno.Rotulo}, en el {Angulos.NombreDelAla(ala)} de un {ang.Rotulo}", perno.EsAncla,
                                cero, hacia, perno.Extension));
                        }
                    }

                    foreach (var a in avisos.Distinct())
                    {
                        r.Avisos.Add($"{donde}: {a}");
                    }

                    if (repetidos > 0)
                    {
                        r.Avisos.Add($"{donde}: {repetidos} tornillo(s) caian en el eje de otro ya puesto (un angulo espalda con espalda): ese los atraviesa a los dos y no se repitio.");
                    }

                    // Lo de antes se quita ahora, ya con todo calculado: si algo fallo arriba, no se pierde
                    // nada. Solo la clase que se volvio a poner.
                    var quitados = o.Alas switch
                    {
                        AlasConTornillos.SoloAcero => Solidos.Borrar(doc, llave + "|tornillo"),
                        AlasConTornillos.SoloConcreto => Solidos.Borrar(doc, llave + "|ancla"),
                        _ => Solidos.Borrar(doc, llave)
                    };

                    if (nuevos.Count == 0)
                    {
                        if (repetidos == 0)
                        {
                            r.Avisos.Add(fuera > 0
                                ? $"{donde}: ninguna de sus alas se apoya en {(o.Alas == AlasConTornillos.SoloAcero ? "acero" : "concreto")}; no lleva nada."
                                : $"{donde}: no le cupo ningun tornillo.");
                        }

                        continue;
                    }

                    var i = 0;

                    foreach (var n in nuevos)
                    {
                        Solidos.Forma(doc, categoria, n.Cuerpo, $"{llave}|{(n.Ancla ? "ancla" : "tornillo")}|{i++}",
                            "CadLink: " + n.Rotulo, string.Empty);
                        hechos.Add((n.Cero, n.Hacia, n.Largo.Desde, n.Largo.Hasta));

                        if (n.Ancla)
                        {
                            anclas++;
                        }
                        else
                        {
                            tornillos++;
                        }
                    }

                    r.Hechas++;

                    if (quitados > 0)
                    {
                        r.Reemplazadas++;
                    }
                }
                catch (Exception e)
                {
                    r.Errores.Add($"{donde}: No se le pudieron poner los tornillos. {e.Message}");
                }
            }

            r.Detalle = $"{tornillos} tornillo(s) y {anclas} ancla(s) de {m.Nombre}";
        });
    }

    /// <summary>Los solidos de un tornillo, un ancla o un redondo, a lo largo de su eje.</summary>
    /// <param name="cero">Donde esta el cero de las piezas, en metros.</param>
    /// <param name="hacia">Unitario: hacia donde crecen.</param>
    /// <param name="ex">Una direccion perpendicular al eje: hacia ahi apunta una esquina de cada tuerca.</param>
    /// <param name="asiento">
    /// La normal de la cara donde se asienta la rondana biselada, en el cero: por ese plano se corta
    /// su cilindro. Sin ella, la biselada sale como cilindro entero.
    /// </param>
    private static List<GeometryObject> SolidosDelPerno(
        IReadOnlyList<PiezaDePerno> piezas, V3 cero, V3 hacia, V3 ex, ElementId material, V3? asiento = null)
    {
        var res = new List<GeometryObject>();
        var o = Xyz(cero);
        var d = Dir(hacia);
        var u = Dir(ex);

        foreach (var p in piezas)
        {
            var alto = Unidades.AInternas(p.Alto);
            var ancho = Unidades.AInternas(p.Ancho);

            if (p.Parte is ParteDePerno.Vastago or ParteDePerno.Rondana)
            {
                res.Add(Solidos.Cilindro(o + (d * Unidades.AInternas(p.Desde)), d, alto, ancho / 2, material));
            }
            else if (p.Parte == ParteDePerno.Biselada)
            {
                var cilindro = Solidos.Cilindro(o + (d * Unidades.AInternas(p.Desde)), d, alto, ancho / 2, material);
                res.Add(asiento is { } n ? CortadoPorPlano(cilindro, o, Dir(n), ancho + alto, material) : cilindro);
            }
            else
            {
                // La cabeza y la tuerca se apoyan en su cara y crecen hacia fuera de ella.
                res.Add(Solidos.Tuerca(o + (d * Unidades.AInternas(p.Apoyo)), d * p.Sale, u, ancho, alto, 0, material));
            }
        }

        return res;
    }

    /// <summary>
    /// Lo que atraviesa una linea recta desde un punto: que piezas, de donde a donde y de que son.
    /// Guarda los solidos y la clase de cada pieza ya leida, porque las mismas se prueban una vez
    /// por tornillo.
    /// </summary>
    private sealed class Sonda
    {
        private readonly Document _doc;

        private readonly Dictionary<long, List<Solid>> _solidos = new();

        private readonly Dictionary<long, ClaseApoyo> _clases = new();

        private readonly SolidCurveIntersectionOptions _opciones = new();

        public Sonda(Document doc) => _doc = doc;

        /// <summary>
        /// Lo que atraviesa la linea de <paramref name="desde"/> hacia <paramref name="hacia"/>, en
        /// metros desde la cara del ala: a <paramref name="corrimiento"/> del arranque de la linea.
        /// </summary>
        /// <param name="propio">El angulo mismo, que no cuenta.</param>
        /// <param name="llavePropia">Sus tornillos de antes, que tampoco: se van a cambiar.</param>
        public List<TramoProbado> Probar(V3 desde, V3 hacia, double corrimiento, ElementId propio, string llavePropia)
        {
            var res = new List<TramoProbado>();
            var a = Xyz(desde);
            var d = Dir(hacia);
            var b = a + (d * Unidades.AInternas(SondaM));
            var h = Unidades.AInternas(0.01);
            var caja = new Outline(
                new XYZ(Math.Min(a.X, b.X) - h, Math.Min(a.Y, b.Y) - h, Math.Min(a.Z, b.Z) - h),
                new XYZ(Math.Max(a.X, b.X) + h, Math.Max(a.Y, b.Y) + h, Math.Max(a.Z, b.Z) + h));
            var linea = Line.CreateBound(a, b);

            var cerca = new FilteredElementCollector(_doc)
                .WherePasses(new BoundingBoxIntersectsFilter(caja))
                .WhereElementIsNotElementType();

            foreach (var e in cerca)
            {
                if (e.Id == propio || e.Category is null || e.Category.BuiltInCategory == BuiltInCategory.OST_Rebar
                    || EsDeLaLlave(e, llavePropia))
                {
                    continue;
                }

                foreach (var s in SolidosGuardados(e))
                {
                    SolidCurveIntersection cortes;

                    try
                    {
                        cortes = s.IntersectWithCurve(linea, _opciones);
                    }
                    catch (Exception)
                    {
                        // Revit lanza si la linea va casi sobre una cara del solido. Ese solido no
                        // cuenta para este tornillo; los demas, si.
                        continue;
                    }

                    if (cortes is null)
                    {
                        continue;
                    }

                    for (var i = 0; i < cortes.SegmentCount; i++)
                    {
                        var tramo = cortes.GetCurveSegment(i);
                        var t0 = (tramo.GetEndPoint(0) - a).DotProduct(d);
                        var t1 = (tramo.GetEndPoint(1) - a).DotProduct(d);

                        res.Add(new TramoProbado(
                            Unidades.AMetros(Math.Min(t0, t1)) - corrimiento,
                            Unidades.AMetros(Math.Max(t0, t1)) - corrimiento,
                            Clase(e), e.Id.Value));
                    }
                }
            }

            return res;
        }

        private List<Solid> SolidosGuardados(Element e)
        {
            if (!_solidos.TryGetValue(e.Id.Value, out var s))
            {
                s = SolidosDe(e);
                _solidos[e.Id.Value] = s;
            }

            return s;
        }

        private ClaseApoyo Clase(Element e)
        {
            if (!_clases.TryGetValue(e.Id.Value, out var c))
            {
                c = ClaseDe(_doc, e);
                _clases[e.Id.Value] = c;
            }

            return c;
        }
    }

    /// <summary>¿Es una forma de CadLink con esa llave, o con una de sus partes?</summary>
    private static bool EsDeLaLlave(Element e, string llave) =>
        e is DirectShape ds && ds.ApplicationId == LlaveDetalle.Aplicacion
        && (ds.ApplicationDataId == llave || (ds.ApplicationDataId ?? string.Empty).StartsWith(llave + "|", StringComparison.Ordinal));

    /// <summary>
    /// De que es una pieza, para saber si lleva tornillo o ancla: primero su material estructural,
    /// luego el nombre de sus materiales y, si no dicen nada, su categoria.
    /// </summary>
    /// <remarks>
    /// La categoria es lo ultimo porque miente: un muro puede ser de lamina y una columna de
    /// concreto. Pero un muro, una losa o una zapata sin material conocido casi siempre son de
    /// concreto o mamposteria, y una viga, una columna o una conexion, de acero.
    /// </remarks>
    private static ClaseApoyo ClaseDe(Document doc, Element e)
    {
        if (e is DirectShape ds && ds.ApplicationId == LlaveDetalle.Aplicacion)
        {
            var llave = ds.ApplicationDataId ?? string.Empty;

            if (llave.StartsWith(TornillosEnAngulo.Prefijo, StringComparison.Ordinal)
                || llave.StartsWith(Contraflambeo.Prefijo, StringComparison.Ordinal))
            {
                return ClaseApoyo.Tornillo;
            }
        }

        if (e is FamilyInstance fi)
        {
            switch (fi.StructuralMaterialType)
            {
                case Autodesk.Revit.DB.Structure.StructuralMaterialType.Steel:
                case Autodesk.Revit.DB.Structure.StructuralMaterialType.Aluminum:
                    return ClaseApoyo.Acero;
                case Autodesk.Revit.DB.Structure.StructuralMaterialType.Concrete:
                case Autodesk.Revit.DB.Structure.StructuralMaterialType.PrecastConcrete:
                    return ClaseApoyo.Concreto;
                case Autodesk.Revit.DB.Structure.StructuralMaterialType.Wood:
                    return ClaseApoyo.Madera;
            }
        }

        var nombres = new List<string?>();

        try
        {
            foreach (var id in e.GetMaterialIds(false))
            {
                nombres.Add(doc.GetElement(id)?.Name);
            }
        }
        catch (Exception)
        {
            // Sin materiales legibles se decide por la categoria, abajo.
        }

        var porNombre = Tornilleria.ClaseDeMaterial(nombres);

        if (porNombre != ClaseApoyo.Nada)
        {
            return porNombre;
        }

        return e.Category?.BuiltInCategory switch
        {
            BuiltInCategory.OST_Walls or BuiltInCategory.OST_Floors or BuiltInCategory.OST_StructuralFoundation
                or BuiltInCategory.OST_Columns => ClaseApoyo.Concreto,
            _ => ClaseApoyo.Acero
        };
    }

    // ======================================================================
    //  CONTRAFLAMBEO ENTRE LARGUEROS
    // ======================================================================

    /// <summary>
    /// Pone los redondos de contraflambeo entre los largueros elegidos: un DirectShape por redondo,
    /// con sus rondanas y tuercas.
    /// </summary>
    /// <remarks>
    /// Lo que CadLink ya habia puesto entre DOS o mas de los largueros elegidos se quita antes de
    /// poner lo nuevo (ver <see cref="Contraflambeo.SeQuita"/>): volver a ponerlo con otro diametro
    /// u otras lineas lo cambia, no lo encima, y el claro de al lado que no se eligio se queda.
    /// </remarks>
    public static ResultadoDetalles ContraflambeoEntreLargueros(
        Document doc, IReadOnlyList<LargueroElegido> largueros, OpcionesContraflambeo o)
    {
        return EnTransaccion(doc, "Contraflambeo entre largueros (CadLink)", r =>
        {
            var medidos = new List<LargueroMedido>();

            foreach (var l in largueros)
            {
                if (l.Medido is null)
                {
                    r.Errores.Add($"«larguero {l.Pieza.Id.Value}»: No se le encontro un alma que atravesar: tiene que ser un perfil recto (C, Z, I o PTR).");
                }
                else
                {
                    medidos.Add(l.Medido);
                }
            }

            var avisos = new List<string>();
            var redondos = Contraflambeo.Armar(medidos, o, avisos);
            r.Avisos.AddRange(avisos);

            // ---- Lo de antes entre estos largueros, ya con todo calculado ----
            var elegidos = medidos.Select(x => x.Id).ToHashSet();
            var viejos = new List<ElementId>();
            var conViejo = new HashSet<long>();

            foreach (var e in new FilteredElementCollector(doc).OfClass(typeof(DirectShape)))
            {
                if (e is DirectShape ds && ds.ApplicationId == LlaveDetalle.Aplicacion
                    && Contraflambeo.SeQuita(ds.ApplicationDataId, elegidos))
                {
                    viejos.Add(ds.Id);
                    conViejo.UnionWith(Contraflambeo.IdsDeLlave(ds.ApplicationDataId).Where(elegidos.Contains));
                }
            }

            if (viejos.Count > 0)
            {
                doc.Delete(viejos);
            }

            // ---- Los redondos ----
            var mat = Solidos.Anclas(doc);
            var categoria = Solidos.Categoria(doc, BuiltInCategory.OST_StructConnections, BuiltInCategory.OST_GenericModel);
            var porLlave = new Dictionary<string, int>(StringComparer.Ordinal);
            var conRedondo = new HashSet<long>();
            var puestos = 0;

            foreach (var rd in redondos)
            {
                try
                {
                    var llave = Contraflambeo.Llave(rd.Largueros);
                    var i = porLlave.TryGetValue(llave, out var k) ? k : 0;
                    porLlave[llave] = i + 1;

                    // Las esquinas de las tuercas hacia lo largo del larguero, como se aprietan.
                    var ex = medidos.First(x => x.Id == rd.Largueros[0]).Eje;

                    Solidos.Forma(doc, categoria, SolidosDelPerno(rd.Piezas, rd.Desde, rd.Direccion, ex, mat),
                        $"{llave}|{i}", "CadLink: " + rd.Rotulo, string.Empty);

                    conRedondo.UnionWith(rd.Largueros);
                    puestos++;
                }
                catch (Exception e)
                {
                    r.Errores.Add($"«larguero {rd.Largueros[0]}»: No salio un redondo de contraflambeo. {e.Message}");
                }
            }

            r.Hechas = conRedondo.Count;
            r.Reemplazadas = conRedondo.Count(conViejo.Contains);
            r.Detalle = $"{puestos} redondo(s)";

            if (viejos.Count > 0)
            {
                r.Avisos.Add($"Se quitaron {viejos.Count} redondo(s) de contraflambeo que CadLink ya habia puesto entre estos largueros.");
            }
        });
    }
}
