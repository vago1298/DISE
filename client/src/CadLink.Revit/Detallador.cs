using Autodesk.Revit.DB;
using CadLink.Revit.Nucleo;

namespace CadLink.Revit;

/// <summary>Lo que salio de poner placas, zapatas o soldaduras.</summary>
public sealed class ResultadoDetalles
{
    /// <summary>Piezas del modelo que recibieron su detalle.</summary>
    public int Hechas { get; set; }

    /// <summary>De esas, las que ya tenian uno de CadLink y se les cambio.</summary>
    public int Reemplazadas { get; set; }

    /// <summary>
    /// Lo que se puso, contado en una frase para el informe: «12 tornillo(s) y 4 ancla(s)». Las
    /// piezas del modelo son los angulos o los largueros; esto son las piezas sueltas que llevan.
    /// </summary>
    public string Detalle { get; set; } = string.Empty;

    public List<string> Avisos { get; } = new();

    public List<string> Errores { get; } = new();
}

/// <summary>Como se conecta un extremo de viga que llega a una columna.</summary>
public enum TipoConexion
{
    /// <summary>Filete todo alrededor del perfil, sobre la cara de la columna.</summary>
    Filete,

    /// <summary>IR a IR a momento: placa en cada patin y placa de cortante atornillada al alma.</summary>
    Momento,

    /// <summary>A cortante: solo la placa de cortante atornillada al alma y soldada a la columna.</summary>
    Cortante
}

/// <summary>Que extremos de la columna se sueldan.</summary>
public enum ExtremosColumna { Base, Cabeza, Ambos }

/// <summary>Las opciones del cuadro de cada boton.</summary>
public sealed class OpcionesDetalle
{
    /// <summary>Girar la placa 90° sobre la columna, por si la medida no decide bien.</summary>
    public bool Girar { get; set; }

    /// <summary>
    /// La placa SOBRE el dado o el muro, con su grout. Apagado: embebida, con su cara de arriba a
    /// paño del arranque de la columna.
    /// </summary>
    public bool SobreElApoyo { get; set; } = true;

    /// <summary>Con la placa sobre el apoyo, subir el arranque de la columna a la cara de la placa.</summary>
    public bool SubirColumna { get; set; } = true;

    /// <summary>Soldar la columna a la placa base, todo alrededor.</summary>
    public bool SoldarColumna { get; set; } = true;

    /// <summary>
    /// Contraplaca: una segunda placa al FONDO de las anclas, ahogada en el dado, con su tuerca
    /// abajo. Con ella las anclas van rectas: la contraplaca hace lo que haria el gancho.
    /// </summary>
    public bool Contraplaca { get; set; }

    /// <summary>El espesor del grout, en metros. Null = el de la hoja de CadLink.</summary>
    public double? GroutM { get; set; }

    /// <summary>La plantilla bajo las zapatas, en metros. Cero = sin plantilla.</summary>
    public double PlantillaM { get; set; } = Cimentacion.PlantillaPorOmisionM;

    /// <summary>El filete de las conexiones, en metros.</summary>
    public double SoldaduraM { get; set; } = Cordon.PorOmisionM;

    /// <summary>Conectar solo los extremos de viga que llegan a una columna o a un muro.</summary>
    public bool SoloEnApoyos { get; set; } = true;

    /// <summary>En un extremo que llega a un muro, la placa embebida con sus anclas.</summary>
    public bool PlacaEnMuro { get; set; } = true;

    /// <summary>
    /// La placa y sus anclas como ACERO DE REVIT (Structural Plates / Anchors de Steel Connections):
    /// editables y filtrables. El grout y la soldadura siguen como formas.
    /// </summary>
    public bool AceroNativo { get; set; }

    /// <summary>
    /// Con la viga ENCIMA del concreto, probar primero la placa de apoyo horizontal. Apagado cuando
    /// la pone ya el boton de Placas base y solo faltan las verticales de los costados.
    /// </summary>
    public bool ApoyoHorizontal { get; set; } = true;

    public TipoConexion Conexion { get; set; } = TipoConexion.Filete;

    public ExtremosColumna ExtremosColumna { get; set; } = ExtremosColumna.Base;

    /// <summary>Las medidas de las placas y los tornillos de las conexiones.</summary>
    public OpcionesConexion MedidasDeConexion { get; set; } = new();

    /// <summary>
    /// La placa de la hoja de CadLink para la placa VERTICAL embebida. Null = la de CadLink por
    /// omision, que reparte sus propias anclas en el perimetro.
    /// </summary>
    public PlacaBaseJson? PlacaDeArchivo { get; set; }
}

/// <summary>
/// Pone en Revit las placas base, las zapatas y los cordones de soldadura de CadLink.
/// </summary>
/// <remarks>
/// <para>
/// Una sola transaccion por boton, como la importacion y el armado: un solo Ctrl+Z deshace todo
/// lo que se puso. Y con <see cref="SinCuadros"/>, para que cien avisos de Revit no se conviertan
/// en cien cuadros que cerrar.
/// </para>
/// <para>
/// Cada pieza se calcula ENTERA antes de crear nada. Si una falla a medias -un booleano que
/// Revit no resuelve, una columna sin cara de abajo-, esa pieza no deja restos y las demas
/// siguen.
/// </para>
/// </remarks>
internal static partial class Detallador
{
    // ======================================================================
    //  PLACAS BASE
    // ======================================================================

    public static ResultadoDetalles Placas(
        Document doc, IReadOnlyList<FamilyInstance> columnas, PlacaBaseJson placa, OpcionesDetalle o)
    {
        var nativas = new List<PlacaNativa>();

        var res = EnTransaccion(doc, "Placas base de CadLink", r =>
        {
            var acero = Solidos.Acero(doc);
            var anclas = Solidos.Anclas(doc);
            var soldadura = Solidos.Soldadura(doc);
            var grout = Solidos.Grout(doc);
            var categoria = Solidos.Categoria(
                doc, BuiltInCategory.OST_StructConnections, BuiltInCategory.OST_GenericModel);
            var apoyos = o.SobreElApoyo ? Apoyos(doc) : new List<(ElementId Id, BoundingBoxXYZ Caja, bool EsLosa)>();

            if (o.GroutM is double grueso)
            {
                placa.GroutM = Math.Max(0, grueso);
            }

            if (placa.Cartabones > 0)
            {
                r.Avisos.Add($"«placa {placa.Marca}»: Lleva {placa.Cartabones} cartabon(es); todavia no se "
                             + "modelan en Revit, estan solo en el detalle de AutoCAD.");
            }

            foreach (var col in columnas)
            {
                var nombre = $"columna {col.Id.Value}";

                // LA PLACA BASE ES DE LA COLUMNA DE ACERO. Un dado modelado como columna de
                // concreto cae en la misma categoria, y al elegir con ventana se lleva su propia
                // placa en el fondo: una segunda placa que nadie pidio.
                if (EsDeConcreto(col))
                {
                    r.Avisos.Add($"«{nombre}»: Es de concreto (un dado o una columna); la placa va en la de acero que se apoya en ella.");
                    continue;
                }

                try
                {
                    var marco = MarcoDeColumna(col, abajo: true);

                    if (marco is null)
                    {
                        r.Errores.Add($"«{nombre}»: Sin cara de abajo. No se encontro el arranque de la columna.");
                        continue;
                    }

                    var m = marco.Value;
                    var (ex, ey) = EjesDeLaPlaca(placa, m, o.Girar);

                    // ---- Las cotas: embebida, o sobre el dado o el muro que tiene debajo ----
                    double? apoyo = null;

                    if (o.SobreElApoyo)
                    {
                        // PRIMERO EL DADO, LA COLUMNA DE CONCRETO, EL MURO O LA ZAPATA; la losa solo si no
                        // hay nada de eso. Antes contaba igual la losa del firme que rodea a la columna:
                        // si quedaba mas alta que el dado, la placa se ponia sobre la losa y entre la
                        // placa y el dado quedaba un hueco que parecia el grout sin modelar.
                        var debajo = apoyos
                            .Where(a => a.Id != col.Id && Contiene(a.Caja, m.Centro, Unidades.AInternas(0.01)))
                            .ToList();

                        apoyo = PlacaBase.CaraDelApoyo(
                                    debajo.Where(a => !a.EsLosa).Select(a => Unidades.AMetros(a.Caja.Max.Z)),
                                    Unidades.AMetros(m.BaseZ))
                                ?? PlacaBase.CaraDelApoyo(
                                    debajo.Where(a => a.EsLosa).Select(a => Unidades.AMetros(a.Caja.Max.Z)),
                                    Unidades.AMetros(m.BaseZ));

                        if (apoyo is null)
                        {
                            r.Avisos.Add($"«{nombre}»: No tiene dado ni muro debajo; la placa se apoyo en el arranque de la columna.");
                        }
                    }

                    var cotas = PlacaBase.Cotas(placa, Unidades.AMetros(m.BaseZ), apoyo, o.SobreElApoyo);
                    var fondoGrout = Unidades.AInternas(cotas.FondoGroutM);
                    var caraInf = Unidades.AInternas(cotas.CaraInferiorM);
                    var caraSup = Unidades.AInternas(cotas.CaraSuperiorM);
                    var centro = new XYZ(m.Centro.X, m.Centro.Y, caraInf);

                    var contornoSoldadura = o.SoldarColumna
                        ? CurveLoop.CreateViaTransform(
                            m.Contorno, Transform.CreateTranslation(new XYZ(0, 0, caraSup - m.BaseZ)))
                        : null;

                    var pz = PiezasDePlaca(placa, centro, ex, ey, caraInf, caraSup, fondoGrout,
                        contornoSoldadura, o, acero, anclas, soldadura, grout, r, nombre);

                    // ---- Ya todo calculado: se cambia lo anterior y se crea ----
                    var llave = LlaveDetalle.De(ClaseDetalle.Placa, col.Id.Value);

                    if (Solidos.Borrar(doc, llave) > 0)
                    {
                        r.Reemplazadas++;
                    }

                    if (o.AceroNativo && AceroDeRevit.Disponible)
                    {
                        // Placa y anclas nativas, despues de esta transaccion; aqui solo grout y filete.
                        // LAS ANCLAS VAN COMO SOLIDOS SIEMPRE, con su tuerca y rondana y del largo que deben:
                        // las de Steel Connections por la API salian cortas y sin tuerca. Nativa, la placa.
                        CrearPlaca(doc, categoria, llave, placa, pz, "placa base", sinPlaca: true);
                        var respaldo = new List<(GeometryObject Solido, string Que)> { (pz.Placa, $"placa base {placa.Marca} {TextoDeMedidas(placa)}") };
                        nativas.Add(new PlacaNativa($"placa {placa.Marca} en {nombre}", centro, ex, ey,
                            Unidades.AInternas(placa.LadoXM), Unidades.AInternas(placa.LadoYM), caraSup - caraInf,
                            new List<AnclaNativa>()) { Llave = llave, Respaldo = respaldo });
                    }
                    else
                    {
                        CrearPlaca(doc, categoria, llave, placa, pz, "placa base");
                    }

                    // ---- Sobre el apoyo: la columna arranca en la cara de la placa ----
                    var subir = caraSup - m.BaseZ;

                    if (o.SobreElApoyo && o.SubirColumna && Math.Abs(subir) > Unidades.AInternas(0.0005))
                    {
                        var desfase = col.get_Parameter(BuiltInParameter.FAMILY_BASE_LEVEL_OFFSET_PARAM);

                        if (desfase is not null && !desfase.IsReadOnly)
                        {
                            desfase.Set(desfase.AsDouble() + subir);
                        }
                        else
                        {
                            r.Avisos.Add($"«{nombre}»: No se pudo subir su arranque a la cara de la placa; la columna atraviesa la placa.");
                        }
                    }

                    r.Hechas++;
                }
                catch (Exception e)
                {
                    r.Errores.Add($"«{nombre}»: No se pudo poner la placa. {e.Message}");
                }
            }
        });

        // FUERA de la transaccion del boton: la de Advance Steel no puede ir dentro de otra.
        if (o.AceroNativo)
        {
            Respaldo(doc, AceroDeRevit.Placas(doc, nativas, res), res);
        }

        return res;
    }

    // ======================================================================
    //  PLACA DE APOYO DE VIGA SOBRE MURO O CABEZAL
    // ======================================================================

    /// <summary>
    /// La placa bajo cada extremo de viga de acero que se APOYA en concreto: un muro, un cabezal,
    /// una columna de concreto o una zapata.
    /// </summary>
    /// <remarks>
    /// La viga no se mueve: la placa queda con su cara de arriba en el patin de abajo, el grout llena
    /// hasta el concreto y las anclas bajan a el. El patin se suelda a la placa alrededor de lo que
    /// toca. La X de la placa va a lo largo de la viga.
    /// </remarks>
    /// <param name="soloEn">Si se eligio el concreto, solo esos apoyos; null = cualquiera.</param>
    public static ResultadoDetalles PlacasDeViga(
        Document doc, IReadOnlyList<FamilyInstance> vigas, PlacaBaseJson placa, OpcionesDetalle o,
        IReadOnlyCollection<ElementId>? soloEn = null)
    {
        return EnTransaccion(doc, "Placas de apoyo de vigas de CadLink", r =>
        {
            var acero = Solidos.Acero(doc);
            var anclas = Solidos.Anclas(doc);
            var soldadura = Solidos.Soldadura(doc);
            var grout = Solidos.Grout(doc);
            var categoria = Solidos.Categoria(
                doc, BuiltInCategory.OST_StructConnections, BuiltInCategory.OST_GenericModel);

            if (o.GroutM is double grueso)
            {
                placa.GroutM = Math.Max(0, grueso);
            }

            var apoyos = ApoyosDeConcreto(doc);

            foreach (var viga in vigas)
            {
                var nombre = $"viga {viga.Id.Value}";

                try
                {
                    var hechos = ApoyoDeUnaViga(doc, viga, placa, o, r, apoyos, soloEn, null,
                        acero, anclas, soldadura, grout, categoria);

                    if (hechos > 0)
                    {
                        r.Hechas++;
                    }
                    else
                    {
                        r.Avisos.Add($"«{nombre}»: Ningun extremo se apoya en concreto: muro, cabezal, columna de concreto o zapata.");
                    }
                }
                catch (Exception e)
                {
                    r.Errores.Add($"«{nombre}»: No se pudo poner la placa. {e.Message}");
                }
            }
        });
    }

    /// <summary>
    /// La placa de apoyo -horizontal, bajo el patin- de los extremos de UNA viga que se apoyan en
    /// concreto. Devuelve cuantos extremos la recibieron. La llaman «Placas base» y «Conectar vigas».
    /// </summary>
    /// <param name="placa">La de la hoja; null = una de apoyo que sigue al ancho de la viga.</param>
    /// <param name="soloExtremo">0 o 1 para uno solo; null para los dos.</param>
    private static int ApoyoDeUnaViga(
        Document doc, FamilyInstance viga, PlacaBaseJson? placa, OpcionesDetalle o, ResultadoDetalles r,
        List<(ElementId Id, BoundingBoxXYZ Caja)> apoyos, IReadOnlyCollection<ElementId>? soloEn, int? soloExtremo,
        ElementId acero, ElementId anclas, ElementId soldadura, ElementId grout, ElementId categoria)
    {
        var nombre = $"viga {viga.Id.Value}";

            if (viga.Location is not LocationCurve lc || lc.Curve is not Line linea)
            {
                r.Errores.Add($"«{nombre}»: Viga curva. Solo se ponen placas a vigas rectas.");
                return 0;
            }

            var p0 = linea.GetEndPoint(0);
            var p1 = linea.GetEndPoint(1);
            var eje = new XYZ(p1.X - p0.X, p1.Y - p0.Y, 0);

            if (eje.GetLength() < 1e-6)
            {
                r.Errores.Add($"«{nombre}»: Es vertical; para una columna usa la placa base de columna.");
                return 0;
            }

            eje = eje.Normalize();
            var lado = XYZ.BasisZ.CrossProduct(eje).Normalize();
            var puntos = Geometria.PuntosDelSolido(viga);

            if (puntos.Count < 4)
            {
                r.Errores.Add($"«{nombre}»: Sin geometria.");
                return 0;
            }

            var origen = new XYZ(p0.X, p0.Y, 0);

            // A lo largo, lo que cubre el SOLIDO y la LINEA de la viga. Revit recorta el solido
            // en la cara de la columna o el castillo al que se une, pero la linea sigue hasta
            // su centro: con el solido solo, la punta quedaba en la orilla del apoyo.
            var tLinea = (new XYZ(p1.X, p1.Y, 0) - origen).DotProduct(eje);
            var t0 = Math.Min(0, puntos.Min(q => (q - origen).DotProduct(eje)));
            var t1 = Math.Max(tLinea, puntos.Max(q => (q - origen).DotProduct(eje)));
            var u0 = puntos.Min(q => (q - origen).DotProduct(lado));
            var u1 = puntos.Max(q => (q - origen).DotProduct(lado));

            // Sin placa de la hoja -desde «Conectar vigas»-, una que sigue a la viga: del
            // ancho de su patin mas las anclas, por fuera de el.
            var pl = placa ?? PlacaBase.DeApoyo(Unidades.AMetros(u1 - u0), o.SoldaduraM, o.MedidasDeConexion);
            var fondo = puntos.Min(q => q.Z);
            var hechos = 0;

            for (var extremo = 0; extremo <= 1; extremo++)
            {
                if (soloExtremo is int solo && solo != extremo)
                {
                    continue;
                }

                var donde = $"«{nombre}, extremo {extremo + 1}»";
                var punta = origen + (eje * (extremo == 0 ? t0 : t1)) + (lado * ((u0 + u1) / 2));

                // El concreto de ese extremo: el de cara de arriba mas alta que todavia quede
                // bajo el patin de abajo.
                (ElementId Id, double S0, double S1, double Cara)? mejor = null;
                var alCostado = false;

                // La punta se busca en un tramo corto hacia DENTRO de la viga, no solo en su
                // extremo: asi se encuentra el apoyo aunque la viga termine justo en su orilla.
                var hacia = extremo == 0 ? eje : eje.Negate();

                foreach (var (id, caja) in apoyos)
                {
                    if (id == viga.Id || (soloEn is not null && !soloEn.Contains(id)))
                    {
                        continue;
                    }

                    var toca = new[] { 0.0, 0.05, 0.15 }.Any(d =>
                        Contiene(caja, punta + (hacia * Unidades.AInternas(d)), Unidades.AInternas(0.02)));

                    if (!toca)
                    {
                        continue;
                    }

                    var cara = PlacaBase.CaraDeApoyo(
                        Unidades.AMetros(fondo), Unidades.AMetros(caja.Min.Z), Unidades.AMetros(caja.Max.Z));

                    var esquinas = new[]
                    {
                        caja.Min, new XYZ(caja.Max.X, caja.Min.Y, 0), caja.Max, new XYZ(caja.Min.X, caja.Max.Y, 0)
                    };
                    var s0 = esquinas.Min(q => (new XYZ(q.X, q.Y, 0) - origen).DotProduct(eje));
                    var s1 = esquinas.Max(q => (new XYZ(q.X, q.Y, 0) - origen).DotProduct(eje));
                    var encime = Math.Min(s1, t1) - Math.Max(s0, t0);

                    // Si apenas se toca, la viga llega a la CARA del concreto: eso es la placa
                    // embebida de «Conectar vigas», no una placa de apoyo.
                    if (cara is null || encime < Unidades.AInternas(PlacaBase.EncimeMinimoM))
                    {
                        alCostado |= PlacaBase.LlegaAlCostado(
                            Unidades.AMetros(fondo), Unidades.AMetros(caja.Min.Z), Unidades.AMetros(caja.Max.Z));
                        continue;
                    }

                    if (mejor is null || cara.Value > mejor.Value.Cara)
                    {
                        mejor = (id, s0, s1, cara.Value);
                    }
                }

                if (mejor is null)
                {
                    if (alCostado)
                    {
                        r.Avisos.Add($"{donde}: Llega al costado del muro o cabezal: lleva la placa vertical embebida a paño de su cara.");
                    }

                    continue;
                }

                // A lo largo de la viga, la placa va en el tramo donde viga y concreto se enciman.
                var a = Math.Max(mejor.Value.S0, t0);
                var b = Math.Min(mejor.Value.S1, t1);

                if (b - a < Unidades.AInternas(0.02))
                {
                    continue;
                }

                // Y en ESTE extremo: con un apoyo largo -un muro corrido bajo toda la viga-, la
                // placa va junto a la punta y no en medio del encime.
                var largoPlaca = Unidades.AInternas(o.Girar ? pl.LadoYM : pl.LadoXM);

                if (b - a > largoPlaca)
                {
                    (a, b) = extremo == 0 ? (a, a + largoPlaca) : (b - largoPlaca, b);
                }

                var cotas = PlacaBase.CotasDeApoyoDeViga(pl, Unidades.AMetros(fondo), mejor.Value.Cara);
                var caraInf = Unidades.AInternas(cotas.CaraInferiorM);
                var caraSup = Unidades.AInternas(cotas.CaraSuperiorM);
                var fondoGrout = Unidades.AInternas(cotas.FondoGroutM);

                var centro = origen + (eje * ((a + b) / 2)) + (lado * ((u0 + u1) / 2));
                centro = new XYZ(centro.X, centro.Y, caraInf);

                var (ex, ey) = o.Girar ? (lado, eje.Negate()) : (eje, lado);

                // El filete del patin a la placa: alrededor del rectangulo que el patin le
                // toca, del ancho de la viga y del largo de la placa o del apoyo.
                CurveLoop? contorno = null;

                if (o.SoldarColumna && pl.SoldaduraM > 0)
                {
                    var largo = Math.Min(b - a, Unidades.AInternas(o.Girar ? pl.LadoYM : pl.LadoXM));
                    contorno = Solidos.Poligono(Solidos.Rectangulo(
                        new XYZ(centro.X, centro.Y, caraSup), eje, lado, largo, u1 - u0));
                }

                var pz = PiezasDePlaca(pl, centro, ex, ey, caraInf, caraSup, fondoGrout,
                    contorno, o, acero, anclas, soldadura, grout, r, donde.Trim('«', '»'));

                var bajoElPatin = pl.Anclas.Count(q =>
                {
                    var enPlanta = centro + (ex * Unidades.AInternas(q.X)) + (ey * Unidades.AInternas(q.Y));
                    var u = (enPlanta - origen).DotProduct(lado);
                    return u > u0 && u < u1;
                });

                if (bajoElPatin > 0)
                {
                    r.Avisos.Add($"{donde}: {bajoElPatin} ancla(s) quedan bajo el patin de la viga; su tuerca choca con el. Usa una placa mas ancha que el patin.");
                }

                var llave = LlaveDetalle.De(ClaseDetalle.PlacaViga, viga.Id.Value, extremo);

                if (Solidos.Borrar(doc, llave) > 0)
                {
                    r.Reemplazadas++;
                }

                CrearPlaca(doc, categoria, llave, pl, pz, "pl de apoyo");
                hechos++;
            }

            return hechos;
    }

    /// <summary>
    /// El concreto en que se puede apoyar una viga: muros, zapatas, y columnas y vigas de concreto
    /// -los cabezales-.
    /// </summary>
    public static List<(ElementId Id, BoundingBoxXYZ Caja)> ApoyosDeConcreto(Document doc)
    {
        var res = new List<(ElementId, BoundingBoxXYZ)>();

        foreach (var c in new[]
                 {
                     BuiltInCategory.OST_Walls, BuiltInCategory.OST_StructuralFoundation,
                     BuiltInCategory.OST_StructuralColumns, BuiltInCategory.OST_StructuralFraming,

                     // Los castillos se modelan muchas veces como columna ARQUITECTONICA.
                     BuiltInCategory.OST_Columns,

                     // Un cabezal o un dado modelado como Floor tambien recibe la placa de la viga.
                     BuiltInCategory.OST_Floors
                 })
        {
            foreach (var e in new FilteredElementCollector(doc).OfCategory(c).WhereElementIsNotElementType())
            {
                // Todo lo que NO sea de acero -ni madera ni aluminio- cuenta como concreto: un castillo
                // de familia generica o con un material sin clase no se marca como concreto en Revit,
                // y antes no se tomaba como apoyo.
                var concreto = e is not FamilyInstance fi || !EsMetalOMadera(fi);

                if (concreto && e is not DirectShape && e.get_BoundingBox(null) is { } caja)
                {
                    res.Add((e.Id, caja));
                }
            }
        }

        return res;
    }

    /// <summary>Los solidos de una placa base ya calculados, antes de crear nada.</summary>
    private sealed record PiezasPlaca(
        Solid Placa, List<GeometryObject> Anclas, Solid? Grout, Solid? Contraplaca, Solid? Filete);

    /// <summary>
    /// La placa con sus barrenos, las anclas con su codo y sus tuercas, el grout, la contraplaca y
    /// el filete del perfil. La comparten la placa base de columna y la placa de apoyo de viga.
    /// </summary>
    /// <param name="contornoSoldadura">El paño del perfil sobre la cara de la placa. Null = sin soldar.</param>
    private static PiezasPlaca PiezasDePlaca(
        PlacaBaseJson placa, XYZ centro, XYZ ex, XYZ ey, double caraInf, double caraSup, double fondoGrout,
        CurveLoop? contornoSoldadura, OpcionesDetalle o, ElementId acero, ElementId anclas,
        ElementId soldadura, ElementId grout, ResultadoDetalles r, string nombre)
    {
            var planta = Solidos.Rectangulo(
                centro, ex, ey, Unidades.AInternas(placa.LadoXM), Unidades.AInternas(placa.LadoYM));

            // ---- La placa, con sus barrenos ----
            var solidoPlaca = Solidos.Prisma(planta, caraInf, caraSup, acero);
            var piezasAncla = new List<GeometryObject>();
            var espesor = caraSup - caraInf;

            // ---- La contraplaca, al fondo de las anclas: la placa misma, con su tuerca abajo ----
            Solid? contraplaca = null;
            var fondoAnclas = placa.Anclas
                .Where(a => a.PuntaM - a.FondoM > 0.001)
                .Select(a => caraInf + Unidades.AInternas(a.FondoM))
                .DefaultIfEmpty(double.NaN)
                .Max();
            var tuercaAbajo = Unidades.AInternas(placa.Anclas.Select(a => a.TuercaAltoM).DefaultIfEmpty(0).Max());
            var caraContra = fondoAnclas + tuercaAbajo;

            if (o.Contraplaca && !double.IsNaN(fondoAnclas))
            {
                contraplaca = Solidos.Prisma(planta, caraContra, caraContra + espesor, acero);
            }

            foreach (var a in placa.Anclas)
            {
                var eje = centro + (ex * Unidades.AInternas(a.X)) + (ey * Unidades.AInternas(a.Y));
                var radio = Unidades.AInternas(a.DiametroM / 2);
                var radioBarreno = Unidades.AInternas((a.AgujeroM > 0 ? a.AgujeroM : a.DiametroM) / 2);

                // El barreno atraviesa la placa con holgura arriba y abajo, para que la
                // resta no deje una pelicula de espesor cero.
                var holgura = Unidades.AInternas(0.002);
                var barreno = Solidos.Cilindro(
                    new XYZ(eje.X, eje.Y, caraInf - holgura), XYZ.BasisZ,
                    (caraSup - caraInf) + (2 * holgura), radioBarreno, acero);
                solidoPlaca = Solidos.Restar(solidoPlaca, barreno);

                if (contraplaca is not null)
                {
                    contraplaca = Solidos.Restar(contraplaca, Solidos.Cilindro(
                        new XYZ(eje.X, eje.Y, caraContra - holgura), XYZ.BasisZ,
                        espesor + (2 * holgura), radioBarreno, acero));
                }

                // Sin alzado -ni ahogo ni longitud en la hoja- el detalle de AutoCAD no
                // dibuja el vastago, y aqui tampoco se modela: queda el barreno.
                if (radio <= 0 || a.PuntaM - a.FondoM <= 0.001)
                {
                    continue;
                }

                // ---- El ancla con su codo y su pata, HACIA EL CENTRO de la placa ----
                //
                // Hacia el centro y no a lo largo de su hilera: asi la pata se mete en el
                // nucleo del dado y nunca se sale por una de sus caras. Con contraplaca va
                // recta: la contraplaca ya ancla.
                var punta = new XYZ(eje.X, eje.Y, caraInf + Unidades.AInternas(a.PuntaM));
                var hacia = (ex * -a.X) + (ey * -a.Y);
                hacia = hacia.GetLength() < 1e-9
                    ? ((ex * a.PataX) + (ey * a.PataY)).GetLength() < 1e-9 ? ex : ((ex * a.PataX) + (ey * a.PataY)).Normalize()
                    : hacia.Normalize();
                // La pata de la hoja, tal cual (cero = recta); con contraplaca, recta.
                var pata = contraplaca is null ? Unidades.AInternas(a.PataM) : 0;

                foreach (var pieza in Solidos.AnclaDoblada(
                             punta, caraInf + Unidades.AInternas(a.FondoM), hacia,
                             pata, Unidades.AInternas(a.RadioDobleM), radio, anclas))
                {
                    piezasAncla.Add(pieza);
                }

                // La tuerca de abajo de la contraplaca, colgando de su cara de abajo.
                if (contraplaca is not null && a.TuercaM > 0 && a.TuercaAltoM > 0)
                {
                    piezasAncla.Add(Solidos.Tuerca(
                        new XYZ(eje.X, eje.Y, caraContra), XYZ.BasisZ.Negate(), ex,
                        Unidades.AInternas(a.TuercaM), Unidades.AInternas(a.TuercaAltoM), radio, anclas));
                }

                // ---- La tuerca sobre la placa, con su chaflan y su barreno ----
                if (a.TuercaM > 0 && a.TuercaAltoM > 0)
                {
                    piezasAncla.Add(Solidos.Tuerca(
                        new XYZ(eje.X, eje.Y, caraSup), XYZ.BasisZ, ex, Unidades.AInternas(a.TuercaM),
                        Unidades.AInternas(a.TuercaAltoM), radio, anclas));
                }
            }

            // ---- El grout, de la placa al dado ----
            Solid? solidoGrout = caraInf - fondoGrout > Unidades.AInternas(0.0005)
                ? Solidos.Prisma(planta, fondoGrout, caraInf, grout)
                : null;

            if (solidoGrout is null && o.SobreElApoyo)
            {
                r.Avisos.Add($"«{nombre}»: Sin grout: la placa se apoya directo en el concreto. Escribe su espesor en el cuadro.");
            }

            // ---- La soldadura de la columna, todo alrededor, sobre la cara de la placa ----
            Solid? filete = null;

            if (contornoSoldadura is not null && placa.SoldaduraM > 0)
            {
                filete = Solidos.Filete(
                    contornoSoldadura, XYZ.BasisZ, Unidades.AInternas(placa.SoldaduraM), soldadura, out var cuadrado);

                if (cuadrado)
                {
                    r.Avisos.Add($"«{nombre}»: Soldadura de seccion cuadrada. Revit no pudo hacer el "
                                 + "triangulo del filete con el contorno del perfil.");
                }
            }

        return new PiezasPlaca(solidoPlaca, piezasAncla, solidoGrout, contraplaca, filete);
    }

    /// <summary>Crea las formas de la placa: la placa, las anclas, el grout, la contraplaca y el filete.</summary>
    private static void CrearPlaca(
        Document doc, ElementId categoria, string llave, PlacaBaseJson placa, PiezasPlaca pz, string que, bool sinPlaca = false)
    {
            var marca = placa.Marca;
            var texto = $"CadLink: {que} {placa.Marca}";

            if (!sinPlaca)
            {
                Solidos.Forma(doc, categoria, new List<GeometryObject> { pz.Placa }, llave,
                    $"{texto} {TextoDeMedidas(placa)}", marca);
            }

            // Las anclas y la contraplaca van como PARTE de la llave: se borran con la placa,
            // pero no cuentan para saber donde termina el dado.
            var llaveAnclas = llave + "|anclas";

            if (pz.Anclas.Count > 0)
            {
                Solidos.Forma(doc, categoria, pz.Anclas, llaveAnclas,
                    $"{texto}, {placa.Anclas.Count} anclas", marca);
            }

            if (pz.Grout is not null)
            {
                Solidos.Forma(doc, categoria, new List<GeometryObject> { pz.Grout }, llave,
                    $"{texto}, grout {Cm(placa.GroutM)} cm", marca);
            }

            if (pz.Contraplaca is not null)
            {
                Solidos.Forma(doc, categoria, new List<GeometryObject> { pz.Contraplaca }, llaveAnclas,
                    $"{texto}, contraplaca", marca);
            }

            if (pz.Filete is not null)
            {
                Solidos.Forma(doc, categoria, new List<GeometryObject> { pz.Filete }, llave,
                    $"{texto}, filete {Mm(placa.SoldaduraM)} mm todo alrededor {placa.Electrodo}".TrimEnd(),
                    marca);
            }
    }

    /// <summary>
    /// Lo que puede tener una columna debajo: dados, columnas de concreto, muros, zapatas y losas.
    /// </summary>
    /// <remarks>
    /// Se compara por la caja de cada uno, que basta para saber que esta debajo y a que altura
    /// termina. Las formas de CadLink de la categoria de conexiones -las placas ya puestas- no
    /// estan en estas categorias, asi que no se toman por apoyo.
    /// </remarks>
    private static List<(ElementId Id, BoundingBoxXYZ Caja, bool EsLosa)> Apoyos(Document doc)
    {
        var res = new List<(ElementId, BoundingBoxXYZ, bool)>();

        foreach (var c in new[]
                 {
                     BuiltInCategory.OST_StructuralColumns, BuiltInCategory.OST_Walls,
                     BuiltInCategory.OST_StructuralFoundation, BuiltInCategory.OST_Floors
                 })
        {
            foreach (var e in new FilteredElementCollector(doc).OfCategory(c).WhereElementIsNotElementType())
            {
                if (e.get_BoundingBox(null) is { } caja)
                {
                    res.Add((e.Id, caja, c == BuiltInCategory.OST_Floors));
                }
            }
        }

        return res;
    }

    /// <summary>
    /// Las vigas y columnas de ACERO que llegan a los concretos elegidos: vigas con una punta de su
    /// linea sobre o junto al concreto, y columnas cuyo arranque cae sobre el.
    /// </summary>
    /// <remarks>
    /// Se compara con la caja del concreto crecida 15 cm: basta para la viga que termina en la cara
    /// del muro y deja fuera la del claro de al lado.
    /// </remarks>
    public static List<FamilyInstance> AceroSobre(Document doc, IReadOnlyList<Element> concreto)
    {
        var res = new List<FamilyInstance>();

        if (concreto.Count == 0)
        {
            return res;
        }

        var h = Unidades.AInternas(0.15);
        var cajas = concreto.Select(e => e.get_BoundingBox(null)).OfType<BoundingBoxXYZ>().ToList();

        bool Dentro(XYZ p) => cajas.Any(c =>
            p.X >= c.Min.X - h && p.X <= c.Max.X + h && p.Y >= c.Min.Y - h && p.Y <= c.Max.Y + h
            && p.Z >= c.Min.Z - h && p.Z <= c.Max.Z + h);

        foreach (var c in new[] { BuiltInCategory.OST_StructuralFraming, BuiltInCategory.OST_StructuralColumns })
        {
            foreach (var e in new FilteredElementCollector(doc).OfCategory(c).WhereElementIsNotElementType())
            {
                if (e is not FamilyInstance fi || !EsMetalOMadera(fi))
                {
                    continue;
                }

                var toca = c == BuiltInCategory.OST_StructuralFraming
                    ? fi.Location is LocationCurve lc && (Dentro(lc.Curve.GetEndPoint(0)) || Dentro(lc.Curve.GetEndPoint(1))
                        || (fi.get_BoundingBox(null) is { } bv
                            && (Dentro(new XYZ(bv.Min.X, bv.Min.Y, bv.Min.Z)) || Dentro(new XYZ(bv.Max.X, bv.Max.Y, bv.Min.Z)))))
                    : fi.get_BoundingBox(null) is { } bc
                      && Dentro(new XYZ((bc.Min.X + bc.Max.X) / 2, (bc.Min.Y + bc.Max.Y) / 2, bc.Min.Z));

                if (toca)
                {
                    res.Add(fi);
                }
            }
        }

        return res;
    }

    /// <summary>¿Es de acero, aluminio o madera? Lo que no lo sea puede ser un apoyo de concreto.</summary>
    public static bool EsMetalOMadera(FamilyInstance fi) =>
        fi.StructuralMaterialType is Autodesk.Revit.DB.Structure.StructuralMaterialType.Steel
            or Autodesk.Revit.DB.Structure.StructuralMaterialType.Wood
            or Autodesk.Revit.DB.Structure.StructuralMaterialType.Aluminum;

    /// <summary>¿Es una columna de concreto -un dado modelado como columna-?</summary>
    public static bool EsDeConcreto(FamilyInstance col) =>
        col.StructuralMaterialType == Autodesk.Revit.DB.Structure.StructuralMaterialType.Concrete
        || col.StructuralMaterialType == Autodesk.Revit.DB.Structure.StructuralMaterialType.PrecastConcrete;

    /// <summary>¿El punto cae dentro de la caja en planta?</summary>
    private static bool Contiene(BoundingBoxXYZ c, XYZ p, double holgura) =>
        p.X >= c.Min.X - holgura && p.X <= c.Max.X + holgura
        && p.Y >= c.Min.Y - holgura && p.Y <= c.Max.Y + holgura;

    /// <summary>
    /// Los ejes de la placa en el modelo: la X y la Y del detalle de AutoCAD.
    /// </summary>
    private static (XYZ Ex, XYZ Ey) EjesDeLaPlaca(PlacaBaseJson p, MarcoColumna m, bool girar)
    {
        var intercambiar = PlacaBase.Intercambiar(
            p.PerfilXM, p.PerfilYM, Unidades.AMetros(m.LadoX), Unidades.AMetros(m.LadoY));

        if (girar)
        {
            intercambiar = !intercambiar;
        }

        return intercambiar ? (m.Ey, m.Ex.Negate()) : (m.Ex, m.Ey);
    }

    // ======================================================================
    //  ZAPATAS AISLADAS
    // ======================================================================

    public static ResultadoDetalles Zapatas(
        Document doc, IReadOnlyList<FamilyInstance> columnas, ZapataAisladaJson z, OpcionesDetalle o)
    {
        return EnTransaccion(doc, "Zapatas de CadLink", r =>
        {
            var concreto = Solidos.Concreto(doc);
            var plantilla = Solidos.Plantilla(doc);
            var categoria = Solidos.Categoria(
                doc, BuiltInCategory.OST_StructuralFoundation, BuiltInCategory.OST_GenericModel);

            if (Cimentacion.EsLindero(z.Tipo))
            {
                r.Avisos.Add($"«zapata {z.Id}»: Es de lindero y se puso centrada en la columna; muevela "
                             + "hacia el lindero con Mover, porque desde la columna no se sabe de que lado esta.");
            }

            foreach (var col in columnas)
            {
                var nombre = $"columna {col.Id.Value}";

                try
                {
                    var marco = MarcoDeColumna(col);

                    if (marco is null)
                    {
                        r.Errores.Add($"«{nombre}»: Sin cara de abajo. No se encontro el arranque de la columna.");
                        continue;
                    }

                    var m = marco.Value;

                    // SI LA COLUMNA YA TIENE PLACA BASE DE CADLINK, el dado termina bajo su grout,
                    // no en el arranque de la columna: si no, el dado se meteria en la placa.
                    var fondoPlaca = Solidos.FondoDe(doc, LlaveDetalle.De(ClaseDetalle.Placa, col.Id.Value));
                    var tope = Unidades.AMetros(fondoPlaca ?? m.BaseZ);

                    var c = Cimentacion.Cotas(z, tope, o.PlantillaM);
                    var centro = new XYZ(m.Centro.X, m.Centro.Y, 0);

                    var zapata = Solidos.Prisma(
                        Solidos.Rectangulo(centro, m.Ex, m.Ey, Unidades.AInternas(z.AnchoM), Unidades.AInternas(z.LargoM)),
                        Unidades.AInternas(c.DesplanteM), Unidades.AInternas(c.TopeZapataM), concreto);

                    Solid? dado = null;

                    if (z.DadoXM > 0 && c.AltoDadoM > 0.001)
                    {
                        var z0 = Unidades.AInternas(c.TopeZapataM);
                        var alto = Unidades.AInternas(c.AltoDadoM);

                        dado = z.DadoCircular
                            ? Solidos.Cilindro(new XYZ(centro.X, centro.Y, z0), XYZ.BasisZ, alto,
                                Unidades.AInternas(z.DadoXM / 2), concreto)
                            : Solidos.Prisma(
                                Solidos.Rectangulo(centro, m.Ex, m.Ey, Unidades.AInternas(z.DadoXM),
                                    Unidades.AInternas(z.DadoYM > 0 ? z.DadoYM : z.DadoXM)),
                                z0, z0 + alto, concreto);
                    }

                    Solid? solidoPlantilla = null;

                    if (o.PlantillaM > 0)
                    {
                        var s = 2 * Cimentacion.SalientePlantillaM;
                        solidoPlantilla = Solidos.Prisma(
                            Solidos.Rectangulo(centro, m.Ex, m.Ey, Unidades.AInternas(z.AnchoM + s),
                                Unidades.AInternas(z.LargoM + s)),
                            Unidades.AInternas(c.PlantillaM), Unidades.AInternas(c.DesplanteM), plantilla);
                    }

                    var llave = LlaveDetalle.De(ClaseDetalle.Zapata, col.Id.Value);

                    if (Solidos.Borrar(doc, llave) > 0)
                    {
                        r.Reemplazadas++;
                    }

                    var texto = $"CadLink: zapata {z.Id}";

                    Solidos.Forma(doc, categoria, new List<GeometryObject> { zapata }, llave,
                        $"{texto} {Cm(z.AnchoM)}x{Cm(z.LargoM)}x{Cm(z.EspesorM)} cm{Fc(z.Fc)}", z.Id);

                    if (dado is not null)
                    {
                        Solidos.Forma(doc, categoria, new List<GeometryObject> { dado }, llave,
                            $"{texto}, dado de {Cm(c.AltoDadoM)} cm de alto", z.Id);
                    }

                    if (solidoPlantilla is not null)
                    {
                        Solidos.Forma(doc, categoria, new List<GeometryObject> { solidoPlantilla }, llave,
                            $"{texto}, plantilla de {Cm(o.PlantillaM)} cm", z.Id);
                    }

                    r.Hechas++;
                }
                catch (Exception e)
                {
                    r.Errores.Add($"«{nombre}»: No se pudo poner la zapata. {e.Message}");
                }
            }
        });
    }

    // ======================================================================
    //  ZAPATAS CORRIDAS
    // ======================================================================

    public static ResultadoDetalles Corridas(
        Document doc, IReadOnlyList<Wall> muros, ZapataCorridaJson z, OpcionesDetalle o)
    {
        return EnTransaccion(doc, "Zapatas corridas de CadLink", r =>
        {
            var concreto = Solidos.Concreto(doc);
            var plantilla = Solidos.Plantilla(doc);
            var categoria = Solidos.Categoria(
                doc, BuiltInCategory.OST_StructuralFoundation, BuiltInCategory.OST_GenericModel);

            foreach (var muro in muros)
            {
                var nombre = $"muro {muro.Id.Value}";

                try
                {
                    if (muro.Location is not LocationCurve lc || lc.Curve is not Line linea)
                    {
                        r.Errores.Add($"«{nombre}»: Muro curvo. La zapata corrida solo se pone bajo muros rectos.");
                        continue;
                    }

                    var caja = muro.get_BoundingBox(null);

                    if (caja is null)
                    {
                        r.Errores.Add($"«{nombre}»: Sin geometria.");
                        continue;
                    }

                    var a0 = linea.GetEndPoint(0);
                    var a1 = linea.GetEndPoint(1);
                    var eje = new XYZ(a1.X - a0.X, a1.Y - a0.Y, 0).Normalize();
                    var fuera = new XYZ(muro.Orientation.X, muro.Orientation.Y, 0).Normalize();
                    var anchoMuro = muro.Width;

                    // La linea de ubicacion puede ir en cualquier cara del muro: se pasa al EJE.
                    var aEje = fuera * CorrimientoAlEje(muro, anchoMuro);
                    var p0 = new XYZ(a0.X, a0.Y, 0) + aEje;
                    var p1 = new XYZ(a1.X, a1.Y, 0) + aEje;

                    var c = Cimentacion.Cotas(z, Unidades.AMetros(caja.Min.Z), o.PlantillaM);
                    var anchoMuroM = Unidades.AMetros(anchoMuro);

                    // Las tres franjas -zapata, contratrabe o enrase, plantilla- se alargan medio
                    // ancho de zapata por cada punta: asi en las esquinas las de los dos muros se
                    // encuentran y no queda una muesca sin cimentar.
                    var alargar = Unidades.AInternas(z.AnchoM / 2);

                    List<XYZ> Franja(double anchoM, double extraM) => FranjaDeMuro(
                        p0, p1, eje, fuera,
                        Unidades.AInternas(anchoM + extraM),
                        Unidades.AInternas(Cimentacion.DesfaseHaciaFuera(z.Tipo, anchoM, anchoMuroM)),
                        alargar + Unidades.AInternas(extraM / 2));

                    var zapata = Solidos.Prisma(Franja(z.AnchoM, 0),
                        Unidades.AInternas(c.DesplanteM), Unidades.AInternas(c.TopeZapataM), concreto);

                    Solid? encima = null;
                    var queEncima = string.Empty;

                    if (Cimentacion.LlevaContratrabe(z))
                    {
                        encima = Solidos.Prisma(Franja(z.ContratrabeAnchoM, 0),
                            Unidades.AInternas(c.TopeZapataM), Unidades.AInternas(c.TopeContratrabeM), concreto);
                        queEncima = $"contratrabe {z.Contratrabe}";

                        var diferencia = c.TopeContratrabeM - c.BaseMuroM;

                        if (Math.Abs(diferencia) > 0.005)
                        {
                            r.Avisos.Add(diferencia > 0
                                ? $"«{nombre}»: Contratrabe mas alta que la base del muro. Sube {Cm(diferencia)} cm de mas."
                                : $"«{nombre}»: Hueco bajo el muro. Quedan {Cm(-diferencia)} cm entre la contratrabe y el muro.");
                        }
                    }
                    else if (z.EnraseM > 0 && c.BaseMuroM - c.TopeZapataM > 0.005)
                    {
                        encima = Solidos.Prisma(Franja(z.EnraseM, 0),
                            Unidades.AInternas(c.TopeZapataM), Unidades.AInternas(c.BaseMuroM), concreto);
                        queEncima = $"enrase de {Cm(z.EnraseM)} cm";
                    }

                    Solid? solidoPlantilla = o.PlantillaM > 0
                        ? Solidos.Prisma(Franja(z.AnchoM, 2 * Cimentacion.SalientePlantillaM),
                            Unidades.AInternas(c.PlantillaM), Unidades.AInternas(c.DesplanteM), plantilla)
                        : null;

                    var llave = LlaveDetalle.De(ClaseDetalle.Corrida, muro.Id.Value);

                    if (Solidos.Borrar(doc, llave) > 0)
                    {
                        r.Reemplazadas++;
                    }

                    var texto = $"CadLink: zapata corrida {z.Id}";

                    Solidos.Forma(doc, categoria, new List<GeometryObject> { zapata }, llave,
                        $"{texto} de {Cm(z.AnchoM)}x{Cm(z.EspesorM)} cm{Fc(z.Fc)}", z.Id);

                    if (encima is not null)
                    {
                        Solidos.Forma(doc, categoria, new List<GeometryObject> { encima }, llave,
                            $"{texto}, {queEncima}", z.Id);
                    }

                    if (solidoPlantilla is not null)
                    {
                        Solidos.Forma(doc, categoria, new List<GeometryObject> { solidoPlantilla }, llave,
                            $"{texto}, plantilla de {Cm(o.PlantillaM)} cm", z.Id);
                    }

                    r.Hechas++;
                }
                catch (Exception e)
                {
                    r.Errores.Add($"«{nombre}»: No se pudo poner la zapata corrida. {e.Message}");
                }
            }
        });
    }

    /// <summary>
    /// Cuanto hay que correr la linea de ubicacion del muro, hacia fuera, para llegar a su eje.
    /// </summary>
    /// <remarks>
    /// <c>WALL_KEY_REF_PARAM</c>: 0 eje del muro, 1 eje del nucleo, 2 y 4 caras exteriores, 3 y 5
    /// caras interiores. Las del nucleo se tratan como las de acabado: la diferencia es el
    /// aplanado, centimetros que no cambian la zapata.
    /// </remarks>
    private static double CorrimientoAlEje(Wall muro, double ancho)
    {
        var p = muro.get_Parameter(BuiltInParameter.WALL_KEY_REF_PARAM);
        var linea = p?.AsInteger() ?? 0;

        return linea switch
        {
            2 or 4 => -ancho / 2,
            3 or 5 => ancho / 2,
            _ => 0
        };
    }

    /// <summary>El rectangulo en planta de una franja a lo largo del muro.</summary>
    private static List<XYZ> FranjaDeMuro(
        XYZ p0, XYZ p1, XYZ eje, XYZ fuera, double ancho, double desfase, double alargar)
    {
        var a = p0 - (eje * alargar) + (fuera * desfase);
        var b = p1 + (eje * alargar) + (fuera * desfase);
        var h = fuera * (ancho / 2);

        return new List<XYZ> { a - h, b - h, b + h, a + h };
    }

    // ======================================================================
    //  SOLDADURA DE VIGAS
    // ======================================================================

    /// <summary>Una viga y, si se eligio un solo extremo, el punto donde se dio clic.</summary>
    public readonly record struct VigaElegida(FamilyInstance Viga, XYZ? Clic);

    /// <summary>
    /// Conecta los extremos de las vigas: a una columna, con filete o a momento; a un muro, con su
    /// placa embebida.
    /// </summary>
    public static ResultadoDetalles Soldaduras(
        Document doc, IReadOnlyList<VigaElegida> vigas, IReadOnlyList<Element> columnas,
        IReadOnlyList<Element> muros, OpcionesDetalle o)
    {
        var nativas = new List<PlacaNativa>();

        var res = EnTransaccion(doc, "Conexiones de vigas de CadLink", r =>
        {
            var mat = new Materiales(doc);
            var categoria = Solidos.Categoria(
                doc, BuiltInCategory.OST_StructConnections, BuiltInCategory.OST_GenericModel);
            var lado = Unidades.AInternas(o.SoldaduraM);
            var holgura = Unidades.AInternas(0.05);

            var cajasColumnas = Cajas(columnas);
            var cajasMuros = Cajas(muros);
            var apoyos = ApoyosDeConcreto(doc);
            var grout = Solidos.Grout(doc);

            foreach (var elegida in vigas)
            {
                var viga = elegida.Viga;
                var nombre = $"viga {viga.Id.Value}";

                try
                {
                    if (viga.Location is not LocationCurve lc || lc.Curve is not Line linea)
                    {
                        r.Errores.Add($"«{nombre}»: Viga curva. Solo se conectan vigas rectas.");
                        continue;
                    }

                    var p0 = linea.GetEndPoint(0);
                    var p1 = linea.GetEndPoint(1);
                    var eje = (p1 - p0).Normalize();
                    var caras = CarasDeExtremo(viga, eje);

                    // UN extremo si se dio clic en la viga: el mas cercano al clic. Si no, los dos.
                    var extremos = elegida.Clic is { } clic
                        ? new[] { Conexion.ExtremoMasCercano(V(p0), V(p1), V(clic)) }
                        : new[] { 0, 1 };

                    var hechos = 0;

                    foreach (var extremo in extremos)
                    {
                        var donde = $"«{nombre}, extremo {extremo + 1}»";
                        var cara = Extremo(caras, p0, eje, extremo);

                        if (cara is null)
                        {
                            r.Avisos.Add($"{donde}: Extremo sin cara plana.");
                            continue;
                        }

                        var contorno = ContornoExterior(cara);

                        if (contorno is null)
                        {
                            continue;
                        }

                        // SE MIDE EN EL CENTRO DE LA CARA, no en cara.Origin. Origin es un punto del PLANO
                        // de la cara que Revit no garantiza dentro de ella: podia caer fuera de la caja
                        // de la columna, y ese extremo se saltaba sin decir nada.
                        var marco = MarcoDeExtremo(cara, contorno);
                        // CUALQUIER PARTE DE LA CARA cuenta, no solo su centro: una viga que llega al
                        // cabezal con su peralte por debajo de el -o corrida a un lado- tiene el centro
                        // de su cara FUERA del cabezal aunque la cara lo toque, y antes no se conectaba.
                        // EL QUE ESTA ENFRENTE DE LA PUNTA, y el mas cercano. Basta que se encime con una
                        // parte de la cara -el cabezal que solo toma el peralte de arriba-, pero tiene que
                        // estar delante: la losa de encima o el muro de al lado tambien tocan la cara, y
                        // antes se llevaban la placa.
                        var puntosCara = contorno.SelectMany(c => c.Tessellate()).Append(marco.Origen).ToList();
                        var colEnfrente = MasCercanoEnfrente(cajasColumnas, marco);
                        var muroEnfrente = MasCercanoEnfrente(cajasMuros, marco);

                        // Gana el mas cercano de los dos.
                        var enColumna = colEnfrente is double hc && (muroEnfrente is not double hm0 || hc <= hm0);
                        var enMuro = !enColumna && muroEnfrente is not null;
                        var huecoM = enColumna ? colEnfrente!.Value : enMuro ? muroEnfrente!.Value : 0;

                        if (o.SoloEnApoyos && !enColumna && !enMuro)
                        {
                            var hueco = Hueco(cajasColumnas.Concat(cajasMuros), puntosCara);
                            r.Avisos.Add(hueco is double h
                                ? $"{donde}: No tiene concreto ENFRENTE a menos de {Cm(Conexion.HuecoMaximoM)} cm; lo mas cercano queda a {Cm(Unidades.AMetros(h))} cm de su cara."
                                : $"{donde}: No llega a una columna ni a un muro; no se conecto.");
                            continue;
                        }

                        // LA PLACA VA EN LA CARA DEL CONCRETO, no en la punta de la viga: si la viga se
                        // quedo corta, el marco -y con el la placa, sus anclas y la soldadura- se corre
                        // hasta la cara.
                        if (huecoM > 1e-4)
                        {
                            var hasta = marco.A * -Unidades.AInternas(huecoM);
                            marco = marco with { Origen = marco.Origen + hasta };
                            contorno = CurveLoop.CreateViaTransform(contorno, Transform.CreateTranslation(hasta));

                            if (huecoM > 0.01)
                            {
                                r.Avisos.Add($"{donde}: La viga queda a {Cm(huecoM)} cm del concreto; la placa se puso en su cara. Alarga la viga hasta la placa.");
                            }
                        }

                        var piezas = new List<(GeometryObject Solido, string Que)>();

                        // ENCIMA DEL CONCRETO -cabezal, columna, castillo o muro bajo la viga-: la placa va
                        // HORIZONTAL bajo el patin, siguiendo a la viga. Antes todo el concreto se trataba
                        // como un muro al que la viga llega de lado, y la placa salia vertical.
                        // El extremo que ya tiene su placa de apoyo horizontal no lleva tambien la vertical.
                        if (!o.ApoyoHorizontal
                            && Solidos.FondoDe(doc, LlaveDetalle.De(ClaseDetalle.PlacaViga, viga.Id.Value, extremo)) is not null)
                        {
                            continue;
                        }

                        if (enMuro && o.PlacaEnMuro && o.ApoyoHorizontal && ApoyoDeUnaViga(doc, viga, null, o, r, apoyos, null, extremo,
                                mat.Acero, mat.Anclas, mat.Soldadura, grout, categoria) > 0)
                        {
                            // La placa vertical que pudo quedar de antes en este extremo, fuera.
                            Solidos.Borrar(doc, LlaveDetalle.De(ClaseDetalle.Soldadura, viga.Id.Value, extremo));
                            hechos++;
                            continue;
                        }

                        if (enMuro && o.PlacaEnMuro)
                        {
                            // Hasta donde llega el concreto detras de la placa: ahi va la contraplaca.
                            var fondo = FondoDetras(cajasMuros, marco);
                            PlacaEmbebida(marco, contorno, lado, o, mat, piezas, r, donde, fondo, nativas,
                                LlaveDetalle.De(ClaseDetalle.Soldadura, viga.Id.Value, extremo));
                        }
                        else if (enColumna && o.Conexion is TipoConexion.Momento or TipoConexion.Cortante)
                        {
                            if (!AMomento(marco, contorno, caras, lado, o, mat, piezas, r, donde, o.Conexion == TipoConexion.Momento))
                            {
                                continue;
                            }
                        }
                        else
                        {
                            piezas.Add((Filete(contorno, marco.A, lado, mat.Soldadura, r, donde),
                                $"filete de {Mm(o.SoldaduraM)} mm todo alrededor"));
                        }

                        var llave = LlaveDetalle.De(ClaseDetalle.Soldadura, viga.Id.Value, extremo);

                        if (Solidos.Borrar(doc, llave) > 0)
                        {
                            r.Reemplazadas++;
                        }

                        foreach (var (solido, que) in piezas)
                        {
                            Solidos.Forma(doc, categoria, new List<GeometryObject> { solido }, llave,
                                $"CadLink: {que}, extremo {extremo + 1}", string.Empty);
                        }

                        hechos++;
                    }

                    if (hechos > 0)
                    {
                        r.Hechas++;
                    }
                    else if (o.SoloEnApoyos)
                    {
                        r.Avisos.Add($"«{nombre}»: No llega a una columna ni a un muro. No se conecto ningun extremo.");
                    }
                }
                catch (Exception e)
                {
                    r.Errores.Add($"«{nombre}»: No se pudo conectar. {e.Message}");
                }
            }
        });

        // Las placas embebidas como acero de Revit, FUERA de la transaccion del boton.
        if (o.AceroNativo)
        {
            Respaldo(doc, AceroDeRevit.Placas(doc, nativas, res), res);
        }

        return res;
    }

    /// <summary>Los ejes del extremo: U de lado, V hacia arriba, A hacia dentro de la viga.</summary>
    /// <param name="Origen">El centro del perfil, sobre la cara de la columna o del muro.</param>
    private readonly record struct MarcoExtremo(
        XYZ Origen, XYZ U, XYZ V, XYZ A, double U0, double U1, double V0, double V1);

    private static MarcoExtremo MarcoDeExtremo(PlanarFace cara, CurveLoop contorno)
    {
        var a = cara.FaceNormal.Negate().Normalize();

        // V: la vertical, sin la parte que va a lo largo de la viga. En una viga vertical -que no
        // es una viga- se toma la X.
        var arriba = XYZ.BasisZ - (a * XYZ.BasisZ.DotProduct(a));
        var v = arriba.GetLength() < 1e-6 ? XYZ.BasisX : arriba.Normalize();
        var u = v.CrossProduct(a).Normalize();

        var o = cara.Origin;
        double u0 = double.MaxValue, u1 = double.MinValue, v0 = double.MaxValue, v1 = double.MinValue;

        foreach (var c in contorno)
        {
            foreach (var p in c.Tessellate())
            {
                var d = p - o;
                u0 = Math.Min(u0, d.DotProduct(u));
                u1 = Math.Max(u1, d.DotProduct(u));
                v0 = Math.Min(v0, d.DotProduct(v));
                v1 = Math.Max(v1, d.DotProduct(v));
            }
        }

        var centro = o + (u * ((u0 + u1) / 2)) + (v * ((v0 + v1) / 2));
        var mu = (u1 - u0) / 2;
        var mv = (v1 - v0) / 2;

        return new MarcoExtremo(centro, u, v, a, -mu, mu, -mv, mv);
    }

    /// <summary>
    /// La viga que llega a un muro de concreto: placa embebida a paño del muro, sus anclas hacia
    /// dentro del muro, y la viga soldada a la placa todo alrededor.
    /// </summary>
    private static void PlacaEmbebida(
        MarcoExtremo m, CurveLoop contorno, double lado, OpcionesDetalle o, Materiales mat,
        List<(GeometryObject, string)> piezas, ResultadoDetalles r, string donde,
        double? fondo = null, List<PlacaNativa>? nativas = null, string llave = "")
    {
        // CON LA PLACA DE LA HOJA, SUS ANCLAS: cuantas y donde dice el archivo de CadLink. Antes la
        // placa vertical repartia anclas propias y no respetaba las de la hoja.
        var deArchivo = o.PlacaDeArchivo;
        var (placa, pernos) = deArchivo is not null
            ? Conexion.PlacaEnMuroDeArchivo(deArchivo, o.Girar)
            : Conexion.PlacaEnMuro(
                Unidades.AMetros(m.U0), Unidades.AMetros(m.U1), Unidades.AMetros(m.V0), Unidades.AMetros(m.V1),
                o.MedidasDeConexion);

        var espesorM = deArchivo?.EspesorM ?? o.MedidasDeConexion.PlacaMuroEspesorM;
        var t = Unidades.AInternas(espesorM);

        if (deArchivo is not null)
        {
            var mu0 = Unidades.AMetros(m.U0);
            var mu1 = Unidades.AMetros(m.U1);
            var mv0 = Unidades.AMetros(m.V0);
            var mv1 = Unidades.AMetros(m.V1);

            if (placa.U0 > mu0 || placa.U1 < mu1 || placa.V0 > mv0 || placa.V1 < mv1)
            {
                r.Avisos.Add($"{donde}: La placa {deArchivo.Marca} ({Cm(placa.U1 - placa.U0)}x{Cm(placa.V1 - placa.V0)} cm) es mas chica que el perfil de la viga; marca «Girar 90°» o usa una placa mayor.");
            }

            var detras = Conexion.DetrasDelPerfil(pernos, mu0, mu1, mv0, mv1);

            if (detras > 0)
            {
                r.Avisos.Add($"{donde}: {detras} de las {pernos.Count} anclas de la placa {deArchivo.Marca} caen detras de la viga; su tuerca choca con ella. Prueba «Girar 90°».");
            }
        }
        var solidoPlaca = Solidos.Caja(m.Origen, m.U, m.V, m.A, AInternas(placa), mat.Acero);
        var holgura = Unidades.AInternas(0.002);

        // LA CONTRAPLACA, EN AUTOMATICO AL ANCHO DEL ELEMENTO: ahogada a paño en la cara de atras del muro,
        // cabezal o castillo (como la placa en la de enfrente), y las anclas lo atraviesan entero hasta
        // ella, con su rondana y su tuerca por fuera.
        var conContra = o.Contraplaca && fondo is double f0 && f0 > t + Unidades.AInternas(0.03);
        var hondo = conContra ? fondo!.Value : 0;
        Solid? contra = null;

        if (conContra)
        {
            contra = Solidos.Caja(m.Origen, m.U, m.V, m.A,
                AInternas(placa with { A0 = -Unidades.AMetros(hondo), A1 = -Unidades.AMetros(hondo) + espesorM }), mat.Acero);
        }
        else if (o.Contraplaca)
        {
            r.Avisos.Add($"{donde}: No se pudo medir el ancho del concreto detras de la placa"
                         + (fondo is double f1 ? $" (sale {Cm(Unidades.AMetros(f1))} cm)" : string.Empty) + "; va sin contraplaca.");
        }

        // TODO EL ACERO EN SOLIDOS, SIEMPRE. Si va como acero de Revit, esto es el RESPALDO: si Steel
        // Connections falla, se pone esto y la placa no se queda sin salir (antes no salia nada).
        var acero = new List<(GeometryObject Solido, string Que)>();
        var largos = new List<double>();

        foreach (var perno in pernos)
        {
            var radio = Unidades.AInternas(perno.DiametroM / 2);
            var d = Unidades.AInternas(perno.DiametroM);
            var enCara = m.Origen + (m.U * Unidades.AInternas(perno.U)) + (m.V * Unidades.AInternas(perno.V));
            // LAS MEDIDAS DEL .JSON DE CADLINK, tal cual las del detalle de AutoCAD: la punta y el fondo
            // se miden desde la cara de ATRAS de la placa (la que toca el concreto), la tuerca es la de la
            // hoja y la pata la de la hoja (cero = recta). Sin archivo, las de siempre.
            var json = perno.DeArchivo && perno.PuntaM - perno.FondoM > 0.001;
            var tuercaLado = json && perno.TuercaM > 0 ? Unidades.AInternas(perno.TuercaM) : 1.6 * d;
            var alto = json && perno.TuercaAltoM > 0 ? Unidades.AInternas(perno.TuercaAltoM) : 0.8 * d;
            var rondana = json ? 0 : Math.Max(0.15 * d, Unidades.AInternas(0.003));
            var asoma = json
                ? Math.Max(alto, Unidades.AInternas(perno.PuntaM) - t)
                : rondana + alto + Math.Max(0.5 * d, Unidades.AInternas(0.01));
            var punta = enCara + (m.A * asoma);

            solidoPlaca = Solidos.Restar(solidoPlaca, Solidos.Cilindro(
                enCara + (m.A * holgura), m.A.Negate(), t + (2 * holgura), radio + Unidades.AInternas(0.0015), mat.Acero));

            // Con contraplaca el largo es el ancho del elemento: atraviesa y asoma por atras con su tuerca.
            var total = conContra ? asoma + hondo + asoma
                : json ? asoma + t + Unidades.AInternas(-perno.FondoM)
                : asoma + t + Unidades.AInternas(perno.LargoM);
            largos.Add(Unidades.AMetros(total));

            if (conContra)
            {
                // Con contraplaca va RECTA: la contraplaca ancla, y asoma por atras con su tuerca.
                acero.Add((Solidos.Cilindro(punta, m.A.Negate(), total, radio, mat.Anclas),
                    $"ancla de {Mm(perno.DiametroM)} mm de la placa embebida"));
            }
            else
            {
                // CON SU GANCHO, como en la placa base sobre el dado: antes iba recta. La pata dobla en
                // el plano de la placa HACIA EL CENTRO, para quedar dentro del concreto.
                var cu = (placa.U0 + placa.U1) / 2;
                var cv = (placa.V0 + placa.V1) / 2;
                var hacia = (m.U * (cu - perno.U)) + (m.V * (cv - perno.V));
                hacia = hacia.GetLength() < 1e-9 ? m.V.Negate() : hacia.Normalize();
                // La pata de la hoja; sin archivo, 12 diametros.
                var pata = Unidades.AInternas(perno.DeArchivo ? perno.PataM : 12 * perno.DiametroM);

                foreach (var pieza in Solidos.AnclaConGancho(punta, m.A.Negate(), total, hacia, pata,
                             Unidades.AInternas(perno.RadioDobleM), radio, mat.Anclas))
                {
                    acero.Add((pieza, $"ancla de {Mm(perno.DiametroM)} mm de la placa embebida, con gancho"));
                }
            }

            // ANCLA REAL: rondana y tuerca por fuera de la placa.
            if (rondana > 0)
            {
                acero.Add((Solidos.Cilindro(enCara, m.A, rondana, 1.1 * d, mat.Anclas), "rondana del ancla"));
            }

            acero.Add((Solidos.Tuerca(enCara + (m.A * rondana), m.A, m.U, tuercaLado, alto, radio, mat.Anclas),
                "tuerca del ancla de la placa embebida"));

            if (contra is not null)
            {
                var atras = enCara - (m.A * hondo);
                contra = Solidos.Restar(contra, Solidos.Cilindro(atras - (m.A * holgura), m.A, t + (2 * holgura),
                    radio + Unidades.AInternas(0.0015), mat.Acero));
                if (rondana > 0)
                {
                    acero.Add((Solidos.Cilindro(atras, m.A.Negate(), rondana, 1.1 * d, mat.Anclas), "rondana en la contraplaca"));
                }

                acero.Add((Solidos.Tuerca(atras - (m.A * rondana), m.A.Negate(), m.U, tuercaLado, alto, radio, mat.Anclas),
                    "tuerca del ancla en la contraplaca"));
            }
        }

        if (contra is not null)
        {
            acero.Add((contra, $"contraplaca de {Cm(placa.U1 - placa.U0)}x{Cm(placa.V1 - placa.V0)} cm, {Mm(espesorM)} mm, en la cara de atras ({Cm(Unidades.AMetros(hondo))} cm de concreto)"));
        }

        acero.Insert(0, (solidoPlaca,
            $"placa embebida {deArchivo?.Marca ?? string.Empty} de {Cm(placa.U1 - placa.U0)}x{Cm(placa.V1 - placa.V0)} cm, {Mm(espesorM)} mm, {pernos.Count} anclas".Replace("  ", " ")));

        if (o.AceroNativo && AceroDeRevit.Disponible && nativas is not null)
        {
            // Placa, contraplaca y anclas como ACERO DE REVIT, con los solidos de respaldo.
            XYZ En(double u, double v) => m.Origen + (m.U * Unidades.AInternas(u)) + (m.V * Unidades.AInternas(v));
            var centroP = En((placa.U0 + placa.U1) / 2, (placa.V0 + placa.V1) / 2);
            var lu = Unidades.AInternas(placa.U1 - placa.U0);
            var lv = Unidades.AInternas(placa.V1 - placa.V0);

            // Nativas la placa y la contraplaca; las ANCLAS como solidos, que atraviesan las dos y asoman
            // con su rondana y su tuerca (las de Steel Connections salian cortas y sin tuerca).
            bool EsAncla(string q) => q.StartsWith("ancla", StringComparison.Ordinal)
                                      || q.StartsWith("rondana", StringComparison.Ordinal)
                                      || q.StartsWith("tuerca", StringComparison.Ordinal);
            piezas.AddRange(acero.Where(x => EsAncla(x.Que)));
            _ = largos;

            nativas.Add(new PlacaNativa($"placa embebida en {donde}", centroP - (m.A * t), m.U, m.V, lu, lv, t,
                new List<AnclaNativa>(), m.A)
            {
                Llave = llave,
                Respaldo = acero.Where(x => !EsAncla(x.Que)).ToList(),
                Contra = conContra ? new PlacaNativa($"contraplaca en {donde}", centroP - (m.A * hondo), m.U, m.V, lu, lv, t,
                    new List<AnclaNativa>(), m.A) : null
            });
        }
        else
        {
            piezas.AddRange(acero);
        }

        piezas.Add((Filete(contorno, m.A, lado, mat.Soldadura, r, donde),
            $"filete de {Mm(o.SoldaduraM)} mm todo alrededor, a la placa embebida"));
    }

    /// <summary>
    /// IR a columna a MOMENTO: las placas de los patines, la de cortante con sus tornillos y las
    /// soldaduras de las tres placas a la columna.
    /// </summary>
    /// <returns>False si la viga no es una I y no se pudo.</returns>
    private static bool AMomento(
        MarcoExtremo m0, CurveLoop contorno, List<PlanarFace> caras, double lado, OpcionesDetalle o,
        Materiales mat, List<(GeometryObject, string)> piezas, ResultadoDetalles r, string donde, bool conPatines)
    {
        // EL PERFIL SE MIDE DE LA CARA DEL EXTREMO, Y SI NO SALE UNA I, DE CUALQUIER OTRA CARA DE
        // PUNTA DE LA VIGA. Cuando Revit recorta la viga contra la columna -patines despatinados para
        // que entre entre los de la columna-, la cara de ese extremo ya no tiene forma de I y antes la
        // conexion no se ponia. La seccion de la viga es la misma en toda su longitud, asi que la
        // del otro extremo sirve.
        var perfil = MedirI(contorno, m0);

        foreach (var otra in caras)
        {
            if (perfil is not null)
            {
                break;
            }

            if (ContornoExterior(otra) is { } c)
            {
                perfil = MedirI(c, m0);
            }
        }

        if (perfil is null)
        {
            r.Errores.Add($"{donde}: No es un perfil I; la conexion a momento y a cortante son de IR a columna. Usa el filete.");
            return false;
        }

        // El centro del perfil medido, por si la cara del extremo esta recortada y su centro no es
        // el de la seccion.
        var m = m0 with
        {
            Origen = m0.Origen + (m0.U * Unidades.AInternas(perfil.Value.CU)) + (m0.V * Unidades.AInternas(perfil.Value.CV))
        };

        var mc = o.MedidasDeConexion;
        var (placas, tornillos) = Conexion.Momento(perfil.Value, mc, conPatines);

        foreach (var c in placas)
        {
            var local = AInternas(c);
            piezas.Add((Solidos.Caja(m.Origen, m.U, m.V, m.A, local, mat.Acero), c.Que));

            // Cada placa soldada a la columna todo alrededor de la cara que la toca, con SU filete.
            var propio = c.Que.StartsWith("placa del patin", StringComparison.Ordinal)
                ? mc.SoldaduraPatinM
                : mc.SoldaduraCortanteM;
            var filete = propio > 0 ? propio : o.SoldaduraM;

            piezas.Add((Filete(Solidos.CaraInicial(m.Origen, m.U, m.V, m.A, local), m.A,
                    Unidades.AInternas(filete), mat.Soldadura, r, donde),
                $"filete de {Mm(filete)} mm de la {c.Que} a la columna"));

            // La placa de cortante SOLDADA: un filete todo alrededor de la placa, sobre el alma.
            // La cara de la placa que toca el alma es la de U0; el filete crece en el alma y sube
            // por el canto de la placa, hacia +U.
            if (c.Que == "placa de cortante" && mc.CortanteSoldada)
            {
                var alAlma = mc.SoldaduraAlmaM > 0 ? mc.SoldaduraAlmaM : o.SoldaduraM;

                // La de la otra cara toca el alma con su cara de U1 y su filete crece hacia -U.
                var otraCara = c.U1 <= 0;
                var cara = otraCara
                    ? Solidos.CaraEnU1(m.Origen, m.U, m.V, m.A, local)
                    : Solidos.CaraEnU0(m.Origen, m.U, m.V, m.A, local);

                piezas.Add((Filete(cara, otraCara ? m.U.Negate() : m.U,
                        Unidades.AInternas(alAlma), mat.Soldadura, r, donde),
                    $"filete de {Mm(alAlma)} mm de la placa de cortante al alma, todo alrededor"));
            }
        }

        foreach (var t in tornillos)
        {
            var radio = Unidades.AInternas(t.DiametroM / 2);
            var centro = m.Origen + (m.V * Unidades.AInternas(t.V)) + (m.A * Unidades.AInternas(t.A));
            var desde = centro + (m.U * Unidades.AInternas(t.U0));
            var largo = Unidades.AInternas(t.U1 - t.U0);

            piezas.Add((Solidos.Cilindro(desde, m.U, largo, radio, mat.Anclas), $"tornillo de {Mm(t.DiametroM)} mm"));

            // Cabeza de un lado y tuerca del otro, contra la placa y contra el alma.
            var llave = Unidades.AInternas(1.5 * t.DiametroM);
            var alto = Unidades.AInternas(0.7 * t.DiametroM);
            // La tuerca contra el alma o, con placa en las dos caras, contra la otra placa.
            var almaU = Unidades.AInternas(-(perfil.Value.Tw / 2)
                - (o.MedidasDeConexion.CortanteDosCaras ? o.MedidasDeConexion.PlacaCortanteEspesorM : 0));
            var placaU = Unidades.AInternas((perfil.Value.Tw / 2) + o.MedidasDeConexion.PlacaCortanteEspesorM);

            piezas.Add((Solidos.Tuerca(centro + (m.U * placaU), m.U, m.V, llave, alto, radio, mat.Anclas), "cabeza del tornillo"));
            piezas.Add((Solidos.Tuerca(centro + (m.U * almaU), m.U.Negate(), m.V, llave, alto, radio, mat.Anclas), "tuerca del tornillo"));
        }

        return true;
    }

    /// <summary>Las aristas rectas del contorno, como alturas y posiciones, y de ahi la I.</summary>
    private static MedidasI? MedirI(CurveLoop contorno, MarcoExtremo m)
    {
        var horizontales = new List<double>();
        var verticales = new List<double>();

        foreach (var c in contorno)
        {
            if (c is not Line l)
            {
                continue;
            }

            var a = l.GetEndPoint(0) - m.Origen;
            var b = l.GetEndPoint(1) - m.Origen;

            if (Math.Abs(a.DotProduct(m.V) - b.DotProduct(m.V)) < 1e-6)
            {
                horizontales.Add(Unidades.AMetros(a.DotProduct(m.V)));
            }
            else if (Math.Abs(a.DotProduct(m.U) - b.DotProduct(m.U)) < 1e-6)
            {
                verticales.Add(Unidades.AMetros(a.DotProduct(m.U)));
            }
        }

        return Conexion.MedirI(horizontales, verticales);
    }

    private static Solid Filete(
        CurveLoop contorno, XYZ haciaLaPieza, double lado, ElementId material, ResultadoDetalles r, string donde)
    {
        var filete = Solidos.Filete(contorno, haciaLaPieza, lado, material, out var cuadrado);

        if (cuadrado)
        {
            r.Avisos.Add($"{donde}: Soldadura de seccion cuadrada.");
        }

        return filete;
    }

    // ======================================================================
    //  SOLDAR COLUMNAS
    // ======================================================================

    /// <summary>
    /// El filete todo alrededor de la base o de la cabeza de cada columna, sobre lo que tenga: una
    /// placa, una losa, un dado o la columna de abajo.
    /// </summary>
    public static ResultadoDetalles SoldarColumnas(
        Document doc, IReadOnlyList<FamilyInstance> columnas, OpcionesDetalle o)
    {
        return EnTransaccion(doc, "Soldadura de columnas de CadLink", r =>
        {
            var soldadura = Solidos.Soldadura(doc);
            var categoria = Solidos.Categoria(
                doc, BuiltInCategory.OST_StructConnections, BuiltInCategory.OST_GenericModel);
            var lado = Unidades.AInternas(o.SoldaduraM);

            var extremos = o.ExtremosColumna switch
            {
                ExtremosColumna.Base => new[] { true },
                ExtremosColumna.Cabeza => new[] { false },
                _ => new[] { true, false }
            };

            foreach (var col in columnas)
            {
                var nombre = $"columna {col.Id.Value}";
                var hechos = 0;

                foreach (var abajo in extremos)
                {
                    var donde = $"«{nombre}, {(abajo ? "base" : "cabeza")}»";

                    try
                    {
                        var marco = MarcoDeColumna(col, abajo);

                        if (marco is null)
                        {
                            r.Errores.Add($"{donde}: Sin cara plana horizontal.");
                            continue;
                        }

                        // En la base el filete sube por la columna; en la cabeza, baja.
                        var filete = Filete(marco.Value.Contorno, abajo ? XYZ.BasisZ : XYZ.BasisZ.Negate(),
                            lado, soldadura, r, donde);

                        var llave = LlaveDetalle.De(ClaseDetalle.SoldaduraColumna, col.Id.Value, abajo ? 0 : 1);

                        if (Solidos.Borrar(doc, llave) > 0)
                        {
                            r.Reemplazadas++;
                        }

                        Solidos.Forma(doc, categoria, new List<GeometryObject> { filete }, llave,
                            $"CadLink: filete de {Mm(o.SoldaduraM)} mm todo alrededor, {(abajo ? "base" : "cabeza")} de la columna",
                            string.Empty);

                        hechos++;
                    }
                    catch (Exception e)
                    {
                        r.Errores.Add($"{donde}: No se pudo soldar. {e.Message}");
                    }
                }

                if (hechos > 0)
                {
                    r.Hechas++;
                }
            }
        });
    }

    // ======================================================================
    //  ENCAMISADO DE TRABES DE CONCRETO
    // ======================================================================

    /// <summary>
    /// Encamisa cada trabe de concreto con placas, o con angulos y soleras, de cara a cara de
    /// columna.
    /// </summary>
    /// <remarks>
    /// La seccion y el largo se MIDEN del solido que Revit dibujo: asi la trabe ya viene recortada
    /// en las caras de las columnas y bajo la losa, y el acero cubre lo que de verdad queda a la
    /// vista, sea cual sea la familia y como se llamen sus parametros.
    /// </remarks>
    public static ResultadoDetalles Encamisar(
        Document doc, IReadOnlyList<FamilyInstance> trabes, OpcionesEncamisado o)
    {
        return EnTransaccion(doc, "Encamisado de trabes de CadLink", r =>
        {
            var acero = Solidos.Acero(doc);
            var tornilleria = Solidos.Anclas(doc);
            var adhesivo = Solidos.Grout(doc);
            var categoria = Solidos.Categoria(
                doc, BuiltInCategory.OST_StructConnections, BuiltInCategory.OST_GenericModel);

            foreach (var trabe in trabes)
            {
                var nombre = $"trabe {trabe.Id.Value}";

                try
                {
                    if (trabe.Location is not LocationCurve lc || lc.Curve is not Line linea)
                    {
                        r.Errores.Add($"«{nombre}»: Trabe curva. Solo se encamisan trabes rectas.");
                        continue;
                    }

                    var p0 = linea.GetEndPoint(0);
                    var p1 = linea.GetEndPoint(1);
                    var enPlanta = new XYZ(p1.X - p0.X, p1.Y - p0.Y, 0);

                    if (enPlanta.GetLength() < 1e-6 || Math.Abs(p1.Z - p0.Z) / enPlanta.GetLength() > 0.02)
                    {
                        r.Errores.Add($"«{nombre}»: Inclinada. Solo se encamisan trabes horizontales.");
                        continue;
                    }

                    var eje = enPlanta.Normalize();
                    var u = XYZ.BasisZ.CrossProduct(eje).Normalize();
                    var puntos = Geometria.PuntosDelSolido(trabe);

                    if (puntos.Count < 4)
                    {
                        r.Errores.Add($"«{nombre}»: Sin geometria.");
                        continue;
                    }

                    double a0 = double.MaxValue, a1 = double.MinValue, u0 = double.MaxValue, u1 = double.MinValue;
                    double z0 = double.MaxValue, z1 = double.MinValue;

                    foreach (var p in puntos)
                    {
                        var d = p - p0;
                        a0 = Math.Min(a0, d.DotProduct(eje));
                        a1 = Math.Max(a1, d.DotProduct(eje));
                        u0 = Math.Min(u0, d.DotProduct(u));
                        u1 = Math.Max(u1, d.DotProduct(u));
                        z0 = Math.Min(z0, p.Z);
                        z1 = Math.Max(z1, p.Z);
                    }

                    // El cero de la trabe: centro de su cara de abajo, en la cara de la primera columna.
                    var origen = new XYZ(p0.X, p0.Y, z0) + (eje * a0) + (u * ((u0 + u1) / 2));

                    var (piezas, tornillos) = Encamisado.Piezas(
                        Unidades.AMetros(u1 - u0), Unidades.AMetros(z1 - z0), Unidades.AMetros(a1 - a0), o);

                    if (piezas.Count == 0)
                    {
                        r.Errores.Add($"«{nombre}»: Es demasiado corta para encamisarla.");
                        continue;
                    }

                    var acer = new List<GeometryObject>();
                    var pega = new List<GeometryObject>();
                    var torn = new List<GeometryObject>();

                    foreach (var c in piezas)
                    {
                        var solido = Solidos.Caja(origen, u, XYZ.BasisZ, eje, AInternas(c),
                            c.Que == Encamisado.Adhesivo ? adhesivo : acero);
                        (c.Que == Encamisado.Adhesivo ? pega : acer).Add(solido);
                    }

                    foreach (var t in tornillos)
                    {
                        var radio = Unidades.AInternas(t.DiametroM / 2);
                        var desde = origen + (u * Unidades.AInternas(t.U)) + (XYZ.BasisZ * Unidades.AInternas(t.V))
                                    + (eje * Unidades.AInternas(t.A));
                        var dir = ((u * t.DU) + (XYZ.BasisZ * t.DV)).Normalize();
                        var largo = Unidades.AInternas(t.LargoM);
                        var asoma = Unidades.AInternas(t.Asoma);

                        torn.Add(Solidos.Cilindro(desde, dir, largo, radio, tornilleria));

                        // La tuerca contra la cara de fuera de la placa; el pasante, de los dos lados.
                        var plano = Math.Abs(t.DV) > 0.5 ? eje : XYZ.BasisZ;
                        var llave = Unidades.AInternas(1.5 * t.DiametroM);
                        var alto = Unidades.AInternas(0.8 * t.DiametroM);

                        torn.Add(Solidos.Tuerca(desde + (dir * asoma), dir.Negate(), plano, llave, alto, radio, tornilleria));

                        if (t.Pasante)
                        {
                            torn.Add(Solidos.Tuerca(desde + (dir * (largo - asoma)), dir, plano, llave, alto, radio, tornilleria));
                        }
                    }

                    var llaveTrabe = LlaveDetalle.De(ClaseDetalle.Encamisado, trabe.Id.Value);

                    if (Solidos.Borrar(doc, llaveTrabe) > 0)
                    {
                        r.Reemplazadas++;
                    }

                    var que = o.Tipo == TipoEncamisado.Placas
                        ? $"placas de {Mm(o.EspesorM)} mm"
                        : $"angulos de {Mm(o.LadoAnguloM)}x{Mm(o.EspesorM)} mm y soleras de {Mm(o.AnchoSoleraM)}x{Mm(o.EspesorSoleraM)} mm @ {Cm(o.SeparacionM)} cm";

                    Solidos.Forma(doc, categoria, acer, llaveTrabe, $"CadLink: encamisado con {que}", string.Empty);

                    if (pega.Count > 0)
                    {
                        Solidos.Forma(doc, categoria, pega, llaveTrabe + "|adhesivo",
                            $"CadLink: adhesivo epoxico de {Mm(o.AdhesivoM)} mm del encamisado", string.Empty);
                    }

                    if (torn.Count > 0)
                    {
                        Solidos.Forma(doc, categoria, torn, llaveTrabe + "|tornillos",
                            $"CadLink: {tornillos.Count(x => x.Pasante)} tornillos pasantes de {Mm(o.TornilloM)} mm y "
                            + $"{tornillos.Count(x => !x.Pasante)} anclas de {Mm(o.AnclaM)} mm, @ {Cm(o.SeparacionM)} cm"
                            + (o.Tresbolillo ? " en tresbolillo" : string.Empty),
                            string.Empty);
                    }

                    r.Hechas++;
                }
                catch (Exception e)
                {
                    r.Errores.Add($"«{nombre}»: No se pudo encamisar. {e.Message}");
                }
            }
        });
    }

    /// <summary>Los materiales de las conexiones, buscados o creados una sola vez por boton.</summary>
    private sealed class Materiales
    {
        public Materiales(Document doc)
        {
            Acero = Solidos.Acero(doc);
            Anclas = Solidos.Anclas(doc);
            Soldadura = Solidos.Soldadura(doc);
        }

        public ElementId Acero { get; }

        public ElementId Anclas { get; }

        public ElementId Soldadura { get; }
    }

    private static CajaLocal AInternas(CajaLocal c) => c with
    {
        U0 = Unidades.AInternas(c.U0), U1 = Unidades.AInternas(c.U1),
        V0 = Unidades.AInternas(c.V0), V1 = Unidades.AInternas(c.V1),
        A0 = Unidades.AInternas(c.A0), A1 = Unidades.AInternas(c.A1)
    };

    private static V3 V(XYZ p) => new(p.X, p.Y, p.Z);

    private static List<BoundingBoxXYZ> Cajas(IEnumerable<Element> piezas) =>
        piezas.Select(c => c.get_BoundingBox(null)).Where(c => c is not null).Cast<BoundingBoxXYZ>().ToList();

    /// <summary>Las caras planas de la viga cuya normal va a lo largo de su eje.</summary>
    private static List<PlanarFace> CarasDeExtremo(Element viga, XYZ eje)
    {
        var res = new List<PlanarFace>();
        var ejeV = new V3(eje.X, eje.Y, eje.Z);

        foreach (var solido in SolidosDe(viga))
        {
            foreach (var f in solido.Faces)
            {
                if (f is PlanarFace pf
                    && Cordon.EsCaraDeExtremo(new V3(pf.FaceNormal.X, pf.FaceNormal.Y, pf.FaceNormal.Z), ejeV))
                {
                    res.Add(pf);
                }
            }
        }

        return res;
    }

    /// <summary>
    /// La cara del extremo: en el arranque, la que mira hacia atras y queda mas atras; en el
    /// final, la que mira hacia delante y queda mas adelante.
    /// </summary>
    private static PlanarFace? Extremo(List<PlanarFace> caras, XYZ p0, XYZ eje, int extremo)
    {
        var signo = extremo == 0 ? -1.0 : 1.0;
        PlanarFace? mejor = null;
        var mejorT = double.NegativeInfinity;

        foreach (var c in caras)
        {
            if (c.FaceNormal.DotProduct(eje) * signo <= 0)
            {
                continue;
            }

            var t = (c.Origin - p0).DotProduct(eje) * signo;

            if (t > mejorT)
            {
                mejorT = t;
                mejor = c;
            }
        }

        return mejor;
    }

    /// <summary>
    /// Las placas que el acero de Revit no pudo crear, como SOLIDOS: que nunca se quede una sin salir.
    /// </summary>
    private static void Respaldo(Document doc, IReadOnlyList<PlacaNativa> fallidas, ResultadoDetalles r)
    {
        if (fallidas.Count == 0)
        {
            return;
        }

        using var t = new Transaction(doc, "Placas de CadLink (respaldo)");
        t.Start();

        try
        {
            var categoria = Solidos.Categoria(doc, BuiltInCategory.OST_StructConnections, BuiltInCategory.OST_GenericModel);

            foreach (var p in fallidas)
            {
                foreach (var (solido, que) in p.Respaldo)
                {
                    Solidos.Forma(doc, categoria, new List<GeometryObject> { solido }, p.Llave, $"CadLink: {que}", string.Empty);
                }

                r.Avisos.Add($"«{p.Nombre}»: el acero de Revit no se pudo crear; se puso como forma (se ve, pero no se edita en Properties).");
            }

            t.Commit();
        }
        catch (Exception e)
        {
            t.RollBack();
            r.Errores.Add("No se pudieron poner las placas de respaldo: " + e.Message);
        }
    }

    /// <summary>
    /// Lo que mide hacia atras (en -A, unidades internas) el concreto que esta enfrente de la punta, desde
    /// la cara donde va la placa: el ancho del muro, cabezal o castillo. Null si no hay ninguno.
    /// </summary>
    private static double? FondoDetras(List<BoundingBoxXYZ> cajas, MarcoExtremo m)
    {
        double? mejor = null;
        double? fondo = null;

        foreach (var c in cajas)
        {
            if (MasCercanoEnfrente(new List<BoundingBoxXYZ> { c }, m) is not double h || (mejor is not null && h >= mejor))
            {
                continue;
            }

            var a0 = double.MaxValue;

            foreach (var x in new[] { c.Min.X, c.Max.X })
            {
                foreach (var y in new[] { c.Min.Y, c.Max.Y })
                {
                    foreach (var z in new[] { c.Min.Z, c.Max.Z })
                    {
                        a0 = Math.Min(a0, (new XYZ(x, y, z) - m.Origen).DotProduct(m.A));
                    }
                }
            }

            mejor = h;
            fondo = -a0;
        }

        return fondo;
    }

    /// <summary>De las cajas, la que queda enfrente de la punta y mas cerca: su hueco en m, o null.</summary>
    private static double? MasCercanoEnfrente(List<BoundingBoxXYZ> cajas, MarcoExtremo m)
    {
        double? mejor = null;

        foreach (var c in cajas)
        {
            double a0 = double.MaxValue, a1 = double.MinValue, u0 = double.MaxValue, u1 = double.MinValue;
            double v0 = double.MaxValue, v1 = double.MinValue;

            foreach (var x in new[] { c.Min.X, c.Max.X })
            {
                foreach (var y in new[] { c.Min.Y, c.Max.Y })
                {
                    foreach (var z in new[] { c.Min.Z, c.Max.Z })
                    {
                        var d = new XYZ(x, y, z) - m.Origen;
                        a0 = Math.Min(a0, d.DotProduct(m.A));
                        a1 = Math.Max(a1, d.DotProduct(m.A));
                        u0 = Math.Min(u0, d.DotProduct(m.U));
                        u1 = Math.Max(u1, d.DotProduct(m.U));
                        v0 = Math.Min(v0, d.DotProduct(m.V));
                        v1 = Math.Max(v1, d.DotProduct(m.V));
                    }
                }
            }

            double M(double v) => Unidades.AMetros(v);

            var hueco = Conexion.Enfrente(M(a0), M(a1), M(u0), M(u1), M(v0), M(v1),
                M(m.U0), M(m.U1), M(m.V0), M(m.V1));

            if (hueco is double h && (mejor is null || h < mejor))
            {
                mejor = h;
            }
        }

        return mejor;
    }

    /// <summary>¿Algun punto de la cara cae dentro de alguna caja, con holgura? O la cara la cruza.</summary>
    private static bool TocaCara(List<BoundingBoxXYZ> cajas, List<XYZ> puntos, double holgura)
    {
        if (puntos.Count == 0)
        {
            return false;
        }

        var min = new XYZ(puntos.Min(p => p.X), puntos.Min(p => p.Y), puntos.Min(p => p.Z));
        var max = new XYZ(puntos.Max(p => p.X), puntos.Max(p => p.Y), puntos.Max(p => p.Z));

        // Las dos cajas -la de la cara y la del concreto- se enciman en los tres ejes.
        return cajas.Any(c =>
            min.X <= c.Max.X + holgura && max.X >= c.Min.X - holgura
            && min.Y <= c.Max.Y + holgura && max.Y >= c.Min.Y - holgura
            && min.Z <= c.Max.Z + holgura && max.Z >= c.Min.Z - holgura);
    }

    /// <summary>La distancia de la cara al concreto mas cercano, para decirla en el informe.</summary>
    private static double? Hueco(IEnumerable<BoundingBoxXYZ> cajas, List<XYZ> puntos)
    {
        double? mejor = null;

        foreach (var c in cajas)
        {
            foreach (var p in puntos)
            {
                var dx = Math.Max(0, Math.Max(c.Min.X - p.X, p.X - c.Max.X));
                var dy = Math.Max(0, Math.Max(c.Min.Y - p.Y, p.Y - c.Max.Y));
                var dz = Math.Max(0, Math.Max(c.Min.Z - p.Z, p.Z - c.Max.Z));
                var d = Math.Sqrt((dx * dx) + (dy * dy) + (dz * dz));

                if (mejor is null || d < mejor)
                {
                    mejor = d;
                }
            }
        }

        return mejor;
    }

    private static bool Toca(List<BoundingBoxXYZ> cajas, XYZ p, double holgura)
    {
        foreach (var c in cajas)
        {
            if (p.X >= c.Min.X - holgura && p.X <= c.Max.X + holgura
                && p.Y >= c.Min.Y - holgura && p.Y <= c.Max.Y + holgura
                && p.Z >= c.Min.Z - holgura && p.Z <= c.Max.Z + holgura)
            {
                return true;
            }
        }

        return false;
    }

    // ======================================================================
    //  LA COLUMNA, MEDIDA DE SU GEOMETRIA
    // ======================================================================

    /// <summary>
    /// Donde arranca la columna y como esta girada, medido de lo que Revit dibujo.
    /// </summary>
    /// <param name="Centro">El centro del paño, a la cota del arranque.</param>
    /// <param name="Ex">La X de la familia, horizontal y unitaria.</param>
    /// <param name="Ey">La Y de la familia, perpendicular a <paramref name="Ex"/>.</param>
    /// <param name="LadoX">Lo que mide el paño a lo largo de <paramref name="Ex"/>.</param>
    /// <param name="Contorno">El paño de abajo: lo que se suelda a la placa.</param>
    private readonly record struct MarcoColumna(
        XYZ Centro, double BaseZ, XYZ Ex, XYZ Ey, double LadoX, double LadoY, CurveLoop Contorno);

    /// <summary>
    /// El arranque de la columna se toma de su CARA DE ABAJO, no de su nivel y su desfase. Con
    /// <c>abajo</c> en false, lo mismo con la cara de arriba: la cabeza.
    /// </summary>
    /// <remarks>
    /// La cara es lo que de verdad se apoya en la placa. El nivel mas el desfase daria lo mismo en
    /// una columna recta, pero no en una inclinada ni en una familia con el origen en otro sitio, y
    /// ademas la cara trae el CONTORNO, que es lo que hace falta para la soldadura.
    /// </remarks>
    /// <param name="abajo">La cara de abajo -el arranque-; con false, la de arriba -la cabeza-.</param>
    private static MarcoColumna? MarcoDeColumna(FamilyInstance col, bool abajo = true)
    {
        PlanarFace? cara = null;
        var signo = abajo ? -1.0 : 1.0;

        foreach (var solido in SolidosDe(col))
        {
            foreach (var f in solido.Faces)
            {
                if (f is PlanarFace pf && pf.FaceNormal.Z * signo > 0.999
                    && (cara is null || (pf.Origin.Z - cara.Origin.Z) * signo > 1e-6))
                {
                    cara = pf;
                }
            }
        }

        if (cara is null)
        {
            return null;
        }

        var contorno = ContornoExterior(cara);

        if (contorno is null)
        {
            return null;
        }

        var ex = new XYZ(col.HandOrientation.X, col.HandOrientation.Y, 0);
        ex = ex.GetLength() < 1e-9 ? XYZ.BasisX : ex.Normalize();
        var ey = XYZ.BasisZ.CrossProduct(ex).Normalize();

        double minX = double.MaxValue, maxX = double.MinValue, minY = double.MaxValue, maxY = double.MinValue;
        var z = cara.Origin.Z;

        foreach (var curva in contorno)
        {
            foreach (var p in curva.Tessellate())
            {
                var u = p.DotProduct(ex);
                var v = p.DotProduct(ey);
                minX = Math.Min(minX, u);
                maxX = Math.Max(maxX, u);
                minY = Math.Min(minY, v);
                maxY = Math.Max(maxY, v);
            }
        }

        if (minX > maxX)
        {
            return null;
        }

        var centro = (ex * ((minX + maxX) / 2)) + (ey * ((minY + maxY) / 2)) + new XYZ(0, 0, z);

        return new MarcoColumna(centro, z, ex, ey, maxX - minX, maxY - minY, contorno);
    }

    /// <summary>El contorno de fuera de una cara: el mas largo de sus lazos.</summary>
    /// <remarks>En un tubo la cara tiene dos lazos, el de fuera y el del hueco: se suelda el de fuera.</remarks>
    private static CurveLoop? ContornoExterior(Face cara)
    {
        CurveLoop? mejor = null;
        var largo = 0.0;

        foreach (var lazo in cara.GetEdgesAsCurveLoops())
        {
            var l = lazo.GetExactLength();

            if (l > largo)
            {
                largo = l;
                mejor = lazo;
            }
        }

        return mejor;
    }

    /// <summary>Los solidos de la pieza en coordenadas del modelo.</summary>
    private static List<Solid> SolidosDe(Element e)
    {
        var res = new List<Solid>();
        var geo = e.get_Geometry(new Options { DetailLevel = ViewDetailLevel.Fine });

        if (geo is null)
        {
            return res;
        }

        void Juntar(IEnumerable<GeometryObject> objetos)
        {
            foreach (var o in objetos)
            {
                if (o is Solid s && s.Volume > 1e-9)
                {
                    res.Add(s);
                }
                else if (o is GeometryInstance gi)
                {
                    Juntar(gi.GetInstanceGeometry());
                }
            }
        }

        Juntar(geo);

        return res;
    }

    // ======================================================================
    //  LA TRANSACCION Y LOS TEXTOS
    // ======================================================================

    private static ResultadoDetalles EnTransaccion(Document doc, string nombre, Action<ResultadoDetalles> trabajo)
    {
        var r = new ResultadoDetalles();

        using var t = new Transaction(doc, nombre);
        t.Start();

        var manejador = new SinCuadros();
        var opciones = t.GetFailureHandlingOptions();
        opciones.SetFailuresPreprocessor(manejador);
        opciones.SetClearAfterRollback(true);
        t.SetFailureHandlingOptions(opciones);

        try
        {
            trabajo(r);
            t.Commit();
        }
        catch (Exception e)
        {
            t.RollBack();
            r.Hechas = 0;
            r.Reemplazadas = 0;
            r.Detalle = string.Empty;
            r.Errores.Add("Se deshizo todo lo de este boton: " + e.Message);
        }

        return r;
    }

    private static string TextoDeMedidas(PlacaBaseJson p) =>
        $"{Cm(p.LadoXM)}x{Cm(p.LadoYM)} cm, espesor {Mm(p.EspesorM)} mm {p.Acero}".TrimEnd();

    private static string Fc(string fc) =>
        string.IsNullOrWhiteSpace(fc) ? string.Empty : $", f'c {fc.Trim()} kg/cm²";

    private static string Cm(double m) =>
        (m * 100).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);

    private static string Mm(double m) =>
        (m * 1000).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
}
