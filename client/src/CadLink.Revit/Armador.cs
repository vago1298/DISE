using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;
using CadLink.Revit.Nucleo;

namespace CadLink.Revit;

/// <summary>Lo que paso al armar, para el informe.</summary>
public sealed class ResultadoArmado
{
    /// <summary>Piezas que quedaron armadas.</summary>
    public int Piezas { get; set; }

    /// <summary>Varillas creadas, contando cada juego de estribos como uno.</summary>
    public int Varillas { get; set; }

    /// <summary>De esas, los bastones.</summary>
    public int Bastones { get; set; }

    /// <summary>Piezas de CadLink que el archivo no arma: su seccion no tiene fila en la tabla.</summary>
    public int SinArmado { get; set; }

    /// <summary>Tipos de varilla o de gancho que hubo que crear porque no estaban.</summary>
    public List<string> TiposCreados { get; } = new();

    public List<string> Errores { get; } = new();

    public List<string> Avisos { get; } = new();
}

/// <summary>
/// Pone el <b>armado nativo de Revit</b> -<c>Rebar</c>- en las trabes y columnas que el
/// complemento ya modelo, con el armado que exporta CadLink.
/// </summary>
/// <remarks>
/// <para>
/// <b>Que se arma.</b> Las corridas y laterales, los bastones y los estribos por zonas, de las
/// trabes horizontales y las columnas verticales. Es la fase 1: grapas, estribo diamante,
/// zuncho y piezas inclinadas quedan fuera, y se dice.
/// </para>
/// <para>
/// <b>Como reconoce sus piezas.</b> Por la marca de <i>Comentarios</i> que puso el modelado,
/// <c>CadLink|Trabe|B12|Story1</c>, que es la misma llave de la barra en el archivo. El armado
/// creado lleva su propia marca, <c>CadLink|Armado|</c> mas esa llave, y por eso volver a armar
/// <b>rehace</b> el de esa pieza en lugar de duplicarlo. El armado puesto a mano no se toca.
/// </para>
/// <para>
/// Lo que se decide -donde va cada varilla, hacia donde dobla su gancho- vive en el nucleo,
/// <see cref="PlanDeArmado"/>, y tiene pruebas. Aqui solo se llama a la API.
/// </para>
/// </remarks>
internal static class Armador
{
    /// <summary>El principio de la marca del armado que crea CadLink.</summary>
    public const string MarcaArmado = Llave.Prefijo + "|Armado|";

    public static ResultadoArmado Ejecutar(Document doc, ModeloJson modelo)
    {
        var r = new ResultadoArmado();
        _hechas.Clear();
        _ejes.Clear();
        _columnas = null;
        _trabes = null;
        _armadoDe.Clear();
        _queEs.Clear();

        var armados = modelo.Armados
            .GroupBy(a => a.Id, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        // La barra del archivo de cada llave. Solo las que traen armado.
        var barras = new Dictionary<string, BarraJson>(StringComparer.Ordinal);

        foreach (var b in modelo.Barras)
        {
            if (b.Armado is not null)
            {
                barras[Llave.De(b)] = b;
            }
        }

        using var t = new Transaction(doc, "Armado de CadLink");
        t.Start();

        // El mismo manejador que el modelado: que un error de una varilla no tire la
        // transaccion entera desde el cuadro de Revit.
        var manejador = new SinCuadros();
        var opciones = t.GetFailureHandlingOptions();

        opciones.SetFailuresPreprocessor(manejador);
        opciones.SetClearAfterRollback(true);
        t.SetFailureHandlingOptions(opciones);

        try
        {
            var tipos = new TiposDeArmado(doc, r);
            var viejo = ArmadoViejo(doc);

            var piezas = PiezasDeCadLink(doc);

            // La seccion de cada pieza ANTES de armar: la continuidad mira la de la columna de arriba.
            foreach (var inst in piezas)
            {
                var ll = inst.get_Parameter(BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS)?.AsString() ?? string.Empty;

                if (barras.TryGetValue(ll, out var b0) && armados.TryGetValue(b0.Armado!.Id, out var a0))
                {
                    _armadoDe[inst.Id.Value] = a0;
                }
            }

            foreach (var inst in piezas)
            {
                var llave = inst.get_Parameter(BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS)?
                    .AsString() ?? string.Empty;

                if (!barras.TryGetValue(llave, out var barra))
                {
                    r.SinArmado++;
                    continue;
                }

                if (!armados.TryGetValue(barra.Armado!.Id, out var armado))
                {
                    r.Errores.Add($"«{barra.Etiqueta}»: el archivo no trae el armado «{barra.Armado.Id}»");
                    continue;
                }

                ArmarPieza(doc, inst, llave, barra, armado, tipos, viejo, r);
            }

            HaciaDentro(doc, r);
            AlaVista(doc, _hechas, new List<View>());
            _hechas.Clear();

            t.Commit();

            if (manejador.ElementosBorrados > 0)
            {
                r.Errores.Add($"«Revit»: {manejador.ElementosBorrados} varilla(s) se borraron "
                              + "porque Revit dio un error que no se puede ignorar.");
            }

            foreach (var m in manejador.Motivos.Take(4))
            {
                r.Avisos.Add("Revit dijo: " + m);
            }

            QueSon(manejador, r);
        }
        catch (Exception e)
        {
            t.RollBack();
            r.Errores.Add("Se deshizo el armado completo por un fallo general: " + e.Message);
        }

        return r;
    }

    /// <summary>Las trabes y columnas del proyecto que llevan marca de CadLink.</summary>
    private static List<FamilyInstance> PiezasDeCadLink(Document doc)
    {
        var res = new List<FamilyInstance>();

        foreach (var cat in new[]
                 {
                     BuiltInCategory.OST_StructuralFraming,
                     BuiltInCategory.OST_StructuralColumns
                 })
        {
            foreach (var e in new FilteredElementCollector(doc)
                         .OfCategory(cat)
                         .WhereElementIsNotElementType())
            {
                if (e is FamilyInstance fi
                    && Llave.EsNuestra(fi.get_Parameter(
                        BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS)?.AsString()))
                {
                    res.Add(fi);
                }
            }
        }

        return res;
    }

    /// <summary>El armado que CadLink ya habia puesto, agrupado por la llave de su pieza.</summary>
    private static Dictionary<string, List<ElementId>> ArmadoViejo(Document doc)
    {
        var res = new Dictionary<string, List<ElementId>>(StringComparer.Ordinal);

        foreach (var e in new FilteredElementCollector(doc).OfClass(typeof(Rebar)))
        {
            var marca = e.get_Parameter(BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS)?.AsString();

            if (marca is null || !marca.StartsWith(MarcaArmado, StringComparison.Ordinal))
            {
                continue;
            }

            // POR LLAVE Y POR ANFITRION. Solo con la llave, dos piezas con el mismo comentario -una
            // copiada de otra en Revit, que copia el comentario- compartian armado: armar la
            // cadena de desplante borraba las varillas de la contratrabe. Ahora cada pieza solo
            // rehace lo que esta EN ELLA.
            long anfitrion;

            try
            {
                anfitrion = e is Rebar rb ? rb.GetHostId().Value : -1;
            }
            catch (Exception)
            {
                anfitrion = -1;
            }

            var llave = DeLaPieza(marca.Substring(MarcaArmado.Length), anfitrion);

            if (!res.TryGetValue(llave, out var lista))
            {
                lista = new List<ElementId>();
                res[llave] = lista;
            }

            lista.Add(e.Id);
        }

        return res;
    }

    private static void ArmarPieza(
        Document doc, FamilyInstance inst, string llave, BarraJson barra, ArmadoJson armado,
        TiposDeArmado tipos, Dictionary<string, List<ElementId>> viejo, ResultadoArmado r)
    {
        var etiqueta = $"«{barra.Etiqueta}» ({armado.Id})";

        // Con la receta, estribos y bastones se cuentan con el largo DE VERDAD de la pieza (de cara a
        // cara de columna). Con el del eje de ETABS, el baston del extremo derecho caia fuera de la
        // trabe y Revit lo quitaba.
        var hecha = ArmarEn(doc, inst, llave, etiqueta, armado,
            largo => armado.TieneReceta ? RecetaArmado.ParaLargo(armado, largo, barra.Armado!.Por) : barra.Armado!,
            tipos, viejo, r) is not null;

        if (hecha && barra.Armado!.Por == "medidas")
        {
            r.Avisos.Add($"«armada por sus medidas»: {etiqueta}. Su seccion «{barra.Seccion.Nombre}» "
                         + "no se llama como ninguna fila; se uso la unica fila que mide lo mismo");
        }
    }

    // ==================================================================
    //  ARMAR POR TIPO: todas las piezas de un tipo de Revit, de un jalon
    // ==================================================================

    /// <summary>Lo que se le pide a <see cref="EjecutarPorTipo"/>: un tipo, sus piezas y su seccion.</summary>
    public sealed record TrabajoPorTipo(string Tipo, IReadOnlyList<FamilyInstance> Piezas, ArmadoJson Armado);

    /// <summary>
    /// Los tipos de columna y de trabe que tienen piezas en el proyecto, cada uno con cuantas
    /// tiene, cuantas son de concreto y cuantas ya llevan armado de CadLink.
    /// </summary>
    /// <param name="piezas">Las piezas de cada tipo, por el Id del tipo.</param>
    public static List<TipoArmable> TiposArmables(
        Document doc, out Dictionary<long, List<FamilyInstance>> piezas)
    {
        piezas = new Dictionary<long, List<FamilyInstance>>();
        var tipos = new Dictionary<long, TipoArmable>();
        var viejo = ArmadoViejo(doc);

        foreach (var (cat, clase) in new[]
                 {
                     (BuiltInCategory.OST_StructuralColumns, ClasePieza.Columna),
                     (BuiltInCategory.OST_StructuralFraming, ClasePieza.Trabe)
                 })
        {
            foreach (var e in new FilteredElementCollector(doc)
                         .OfCategory(cat)
                         .WhereElementIsNotElementType())
            {
                if (e is not FamilyInstance fi)
                {
                    continue;
                }

                var idTipo = fi.GetTypeId().Value;

                if (!tipos.TryGetValue(idTipo, out var t))
                {
                    t = new TipoArmable { Id = idTipo, Clase = clase };

                    if (doc.GetElement(fi.GetTypeId()) is FamilySymbol s)
                    {
                        t.Familia = s.FamilyName ?? string.Empty;
                        t.Tipo = s.Name ?? string.Empty;
                        (t.AnchoM, t.PeralteM) = LectorDeCatalogo.Medidas(s);
                    }

                    tipos[idTipo] = t;
                    piezas[idTipo] = new List<FamilyInstance>();
                }

                t.Piezas++;
                piezas[idTipo].Add(fi);

                var host = RebarHostData.GetRebarHostData(fi);

                if (host is not null && host.IsValidHost())
                {
                    t.DeConcreto++;
                }

                if (viejo.ContainsKey(DeLaPieza(LlaveDe(fi), fi.Id.Value)))
                {
                    t.YaArmadas++;
                }
            }
        }

        return tipos.Values.ToList();
    }

    /// <summary>
    /// Arma todas las piezas de cada tipo con su seccion, en una sola transaccion: un Ctrl+Z
    /// lo deshace todo. Estribos y bastones se calculan con la longitud de CADA pieza.
    /// </summary>
    /// <param name="tipoDeVarilla">
    /// El tipo de armadura elegido en la tabla para cada varilla, o null -o un null- para que se
    /// busque por diametro como siempre.
    /// </param>
    /// <param name="propiedades">Escribir en cada tipo las propiedades que lee su etiqueta.</param>
    /// <param name="despiece">Crear un corte por seccion, con sus llamadas, en una hoja.</param>
    public static ResultadoArmado EjecutarPorTipo(
        Document doc, IEnumerable<TrabajoPorTipo> trabajo,
        Func<ArmadoJson, VarillaArmada, long?>? tipoDeVarilla = null,
        bool propiedades = false, bool despiece = false, bool traslapeColumnas = true)
    {
        TraslapeColumnas = traslapeColumnas;
        var r = new ResultadoArmado();
        _hechas.Clear();
        _ejes.Clear();
        _columnas = null;
        _trabes = null;
        _armadoDe.Clear();
        _queEs.Clear();

        using var t = new Transaction(doc, "Armado por tipo de CadLink");
        t.Start();

        var manejador = new SinCuadros();
        var opciones = t.GetFailureHandlingOptions();

        opciones.SetFailuresPreprocessor(manejador);
        opciones.SetClearAfterRollback(true);
        t.SetFailureHandlingOptions(opciones);

        try
        {
            var tipos = new TiposDeArmado(doc, r);
            var viejo = ArmadoViejo(doc);

            // Una pieza de cada SECCION para su corte: la primera que quedo armada.
            var cortes = new List<(ArmadoJson, FamilyInstance, MarcoPieza)>();
            var conCorte = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            var trabajos = trabajo.ToList();

            // La seccion de cada pieza ANTES de armar: la continuidad mira la de la columna de arriba.
            foreach (var w in trabajos)
            {
                foreach (var inst in w.Piezas)
                {
                    _armadoDe[inst.Id.Value] = w.Armado;
                }
            }

            foreach (var w in trabajos)
            {
                foreach (var inst in w.Piezas)
                {
                    var etiqueta = $"«{w.Tipo} #{inst.Id.Value}» ({w.Armado.Id})";

                    var marco = ArmarEn(doc, inst, LlaveDe(inst), etiqueta, w.Armado,
                        largo => RecetaArmado.ParaLargo(w.Armado, largo), tipos, viejo, r,
                        tipoDeVarilla is null ? null : v => tipoDeVarilla(w.Armado, v));

                    if (marco is not null && conCorte.Add(w.Armado.Id))
                    {
                        cortes.Add((w.Armado, inst, marco));
                    }
                }

                if (propiedades && w.Piezas.Count > 0)
                {
                    Despiece.Propiedades(doc, w.Piezas[0].GetTypeId(), w.Armado, r);
                }
            }

            // UN CORTE POR SECCION, del modelo: se ve el armado de verdad, el que lleva cada pieza.
            // (Se probo juntarlas en una vista de dibujo 2D y se pidio volver a los cortes.)
            var vistas = despiece ? Despiece.Crear(doc, cortes, r) : new List<View>();

            // Y que el armado se VEA en 3D y en los cortes: solido y sin taparse con el concreto.
            HaciaDentro(doc, r);
            AlaVista(doc, _hechas, vistas);
            _hechas.Clear();

            t.Commit();

            if (manejador.ElementosBorrados > 0)
            {
                r.Errores.Add($"«Revit»: {manejador.ElementosBorrados} varilla(s) se borraron "
                              + "porque Revit dio un error que no se puede ignorar.");
            }

            foreach (var m in manejador.Motivos.Take(4))
            {
                r.Avisos.Add("Revit dijo: " + m);
            }

            QueSon(manejador, r);
        }
        catch (Exception e)
        {
            t.RollBack();
            r.Errores.Add("Se deshizo el armado completo por un fallo general: " + e.Message);
        }

        return r;
    }

    /// <summary>
    /// Cortes nuevos de las secciones que se pidan, con su nombre, SIN volver a armar. Cada uno de
    /// la pieza que se le da. Van en una transaccion: un Ctrl+Z.
    /// </summary>
    public static (ResultadoArmado Resultado, List<View> Vistas) Cortes(
        Document doc, IReadOnlyList<(ArmadoJson Armado, FamilyInstance Pieza, string Nombre)> pedidos,
        bool reemplazar = false)
    {
        var r = new ResultadoArmado();
        var vistas = new List<View>();
        _trabes = null;

        using var t = new Transaction(doc, "Cortes de CadLink");
        t.Start();

        try
        {
            var cortes = new List<(ArmadoJson, FamilyInstance, MarcoPieza)>();
            var nombres = new List<string>();
            var tiposEscritos = new HashSet<long>();

            foreach (var (a, pieza, nombre) in pedidos)
            {
                // Las propiedades de tipo al dia -con el estribo en Comentarios de tipo-, para
                // que la etiqueta del corte salga completa sin volver a armar.
                if (tiposEscritos.Add(pieza.GetTypeId().Value))
                {
                    Despiece.Propiedades(doc, pieza.GetTypeId(), a, r);
                }

                if (Marco(pieza, a, $"«{nombre}»", r) is { } m)
                {
                    cortes.Add((a, pieza, m));
                    nombres.Add(nombre);
                }
            }

            vistas = Despiece.Crear(doc, cortes, r, nombres, false, false, reemplazar);
            t.Commit();
            r.Piezas = vistas.Count;
        }
        catch (Exception e)
        {
            t.RollBack();
            vistas.Clear();
            r.Errores.Add("No se crearon los cortes: " + e.Message);
        }

        return (r, vistas);
    }

    /// <summary>Los tipos de armadura del proyecto, para la tabla de armaduras.</summary>
    public static List<TipoDeVarillaRevit> TiposDeVarilla(Document doc) =>
        new FilteredElementCollector(doc)
            .OfClass(typeof(RebarBarType))
            .OfType<RebarBarType>()
            .Select(b => new TipoDeVarillaRevit
            {
                Id = b.Id.Value,
                Nombre = b.Name ?? string.Empty,
                DiamM = Unidades.AMetros(b.BarNominalDiameter)
            })
            .Where(t => t.Nombre.Length > 0)
            .ToList();

    /// <summary>
    /// La llave con la que se marca el armado de una pieza: la de CadLink si la modelo CadLink,
    /// y si no, la de su Id de Revit. Con ella, volver a armar REHACE en vez de duplicar.
    /// </summary>
    private static string DeLaPieza(string llave, long anfitrion) => llave + "#" + anfitrion;

    private static string LlaveDe(FamilyInstance inst)
    {
        var comentario = inst.get_Parameter(BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS)?.AsString();

        return Llave.EsNuestra(comentario) ? comentario! : "Revit|" + inst.Id.Value;
    }

    /// <summary>
    /// Arma UNA pieza. Lo de lo largo -estribos, bastones- lo da <paramref name="porLargo"/> con
    /// la longitud real de la pieza: del archivo en el modelo de ETABS, de la receta por tipo.
    /// </summary>
    private static MarcoPieza? ArmarEn(
        Document doc, FamilyInstance inst, string llave, string etiqueta, ArmadoJson armado,
        Func<double, ArmadoBarraJson> porLargo,
        TiposDeArmado tipos, Dictionary<string, List<ElementId>> viejo, ResultadoArmado r,
        Func<VarillaArmada, long?>? elegido = null)
    {
        var datosHost = RebarHostData.GetRebarHostData(inst);

        if (datosHost is null || !datosHost.IsValidHost())
        {
            r.Errores.Add($"«no admite armado»: {etiqueta}. Revit solo arma piezas de concreto: "
                          + "revisa el material estructural de su familia");
            return null;
        }

        var marco = Marco(inst, armado, etiqueta, r);

        if (marco is null)
        {
            return null;
        }

        // Lo de la vez anterior de ESTA pieza -su llave y ella como anfitrion-. Se quita al
        // final y solo si salio armado nuevo: si Revit no acepta ninguna varilla, la pieza se queda
        // con el que tenia en vez de quedarse sin nada.
        var suyo = DeLaPieza(llave, inst.Id.Value);
        viejo.TryGetValue(suyo, out var ids);

        // El doblez del estribo lo pone su tipo de armadura de Revit: con el se asientan las
        // varillas de esquina, para que el estribo las abrace como en el plano de AutoCAD.
        var radioEstribo = 0.0;

        if (armado.DiamEstriboCm > 0)
        {
            var sonda = new VarillaArmada(
                armado.ClaveEstribo, armado.DiamEstriboCm / 100, EstiloVarilla.Estribo, new List<V3>(),
                GanchoVarilla.De135, GanchoVarilla.De135, LadoGancho.Izquierda, LadoGancho.Izquierda,
                marco.Eje, 1, 0, "estribo");

            var tipoEstribo = (elegido?.Invoke(sonda) is long idE ? tipos.PorId(idE) : null)
                              ?? tipos.Barra(armado.ClaveEstribo, armado.DiamEstriboCm / 100);

            radioEstribo = tipos.DiametroDeDobleEstribo(tipoEstribo) * 100 / 2;
        }

        // La columna que sigue arriba o abajo: el armado continua con traslape de 40 diametros.
        var continuidad = !armado.EsHorizontal && TraslapeColumnas ? Continuidad(inst, armado, tipos) : null;

        var deEsta = porLargo(marco.LargoM);

        // DONDE LLEGA UNA TRABE SECUNDARIA los estribos se vuelven a juntar, un peralte a cada lado.
        if (armado.EsHorizontal && deEsta.EstribosM.Count > 0)
        {
            var antes = deEsta.EstribosM.Count;
            deEsta.EstribosM = Confinados(inst, armado, marco, deEsta.EstribosM);

            if (deEsta.EstribosM.Count != antes)
            {
                r.Avisos.Add($"«{etiqueta.Replace("«", string.Empty).Replace("»", string.Empty)}»: le llega una trabe secundaria; "
                             + "ahi los estribos se juntaron a la separacion de los extremos, un peralte a cada lado");
            }
        }
        // AL PAÑO: las varillas de la trabe acaban en su paño (a su recubrimiento), no entran en el nodo
        // de la columna ni llegan al eje de la trabe que la recibe. Se pidio asi: el nodo se detalla a
        // mano. (Anclaje() queda por si se vuelve a pedir.)
        Puntas? anclaje = null;
        // LA SECCION REAL: si en Revit la trabe no es rectangular -la cumbrera, a dos aguas arriba y
        // abajo por las losas inclinadas-, el estribo sigue su forma y las varillas se asientan en sus
        // caras (una en cada esquina y en el pico), con los diametros y cuentas de la fila.
        var armadoUsado = armado;

        if (armado.EsHorizontal)
        {
            double M(double i) => Unidades.AMetros(i);
            var aristas = Geometria.AristasDelSolido(inst)
                .Select(x => (new V3(M(x.A.X), M(x.A.Y), M(x.A.Z)), new V3(M(x.B.X), M(x.B.Y), M(x.B.Z))));

            if (SeccionReal.Contorno(aristas, marco) is { } contorno && !SeccionReal.EsRectangulo(contorno))
            {
                if (SeccionReal.Acomodar(armado, deEsta, contorno) is { } ajustada)
                {
                    armadoUsado = ajustada.Armado;
                    deEsta = ajustada.Barra;
                    r.Avisos.Add($"«{etiqueta.Replace("«", string.Empty).Replace("»", string.Empty)}»: no es rectangular en Revit "
                                 + $"({contorno.Count} lados); el estribo sigue su forma y las varillas sus caras");
                }
                else
                {
                    r.Avisos.Add($"«{etiqueta.Replace("«", string.Empty).Replace("»", string.Empty)}»: no es rectangular en Revit "
                                 + $"({contorno.Count} lados) y no se le pudo acomodar el armado; va rectangular");
                }
            }
        }

        var varillas = PlanDeArmado.Armar(armadoUsado, deEsta, marco, radioEstribo, continuidad,
            anclaje is null ? null : (anclaje.IniM, anclaje.FinM));

        // La seccion trae bastones y en esta pieza no salio ninguno: se dice, no se calla.
        if (armado.Bastones.Count > 0 && deEsta.Bastones.Count == 0)
        {
            r.Avisos.Add($"«{etiqueta.Replace("«", string.Empty).Replace("»", string.Empty)}»: la seccion trae bastones "
                         + $"pero en una pieza de {marco.LargoM:0.00} m no cupo ninguno (largo menos recubrimientos)");
        }
        var hechas = 0;
        var abreAbajo = AbreAbajo(armado);
        var avisadas = new HashSet<string>(StringComparer.Ordinal);

        foreach (var v in varillas)
        {
            try
            {
                var idTipo = elegido?.Invoke(v);

                // EL DIAMANTE con su propio tipo de armadura, «VAR #3C ESTRIBOS DIAMANTE», para
                // filtrarlo con otro color. Si en la tabla no se eligio uno, se busca o se crea.
                if (idTipo is null && v.Que == "diamante")
                {
                    var base0 = v.Clave == armado.ClaveEstribo && armado.DiamEstriboCm > 0
                        ? (elegido?.Invoke(v with { Que = "estribo" }) is long idE2 ? tipos.PorId(idE2) : null)
                        : null;
                    idTipo = tipos.Diamante(v.Clave, v.DiamM, base0).Id.Value;
                }

                // Lo que se intenta, en orden. Rebar.CreateFromCurves DEVUELVE NULL -sin error- cuando
                // no puede, y asi se perdian sin aviso las 4 esquinas del dado: ahora, si la varilla
                // del traslape no sale, se reintenta sin el gancho de abajo y luego recta, y se dice.
                var intentos = Intentos(v, marco);
                Exception? ultimo = null;
                var hecho = false;

                for (var k = 0; k < intentos.Count && !hecho; k++)
                {
                    var (cual, como) = intentos[k];

                    try
                    {
                        if (Crear(doc, inst, cual, llave, tipos, idTipo) is { } hecha)
                        {
                            // El eje de la pieza por el centro de su seccion: con el se revisa al final
                            // que cada gancho doble HACIA DENTRO.
                            _ejes.Add((hecha, Punto(marco.En(armado.BaseCm / 2, armado.AlturaCm / 2, 0)), Punto(marco.Eje, false),
                                abreAbajo && v.Estilo == EstiloVarilla.Longitudinal, armado.EsHorizontal));
                            hechas++;
                            hecho = true;

                            if (v.Que == "baston")
                            {
                                r.Bastones++;
                            }
                            _queEs[hecha.Id.Value] = $"{etiqueta} {v.Que} {v.Clave}";

                            if (k > 0 && avisadas.Add(v.Clave + "|" + como))
                            {
                                // UN RENGLON para todas: «pieza»: motivo, que el informe junta por motivo
                                // (antes salia un renglon por varilla, 83 en un proyecto).
                                r.Avisos.Add($"«{etiqueta.Replace("«", string.Empty).Replace("»", string.Empty)}»: "
                                             + (v.Que == "baston"
                                                 ? $"baston(es) {v.Clave} puestos {como}: Revit no los acepto con ganchos"
                                                 : v.Que == "corrida"
                                                     ? $"corrida(s) {v.Clave} puestas {como}: Revit no acepto su desvio en la columna"
                                                     : $"varilla(s) {v.Clave} del traslape puestas {como}: Revit no acepto su desvio"));
                            }
                        }
                    }
                    catch (Exception e)
                    {
                        ultimo = e;
                    }
                }

                if (!hecho)
                {
                    // Agrupado por causa en el informe: una varilla que Revit no acepta suele
                    // fallar igual en todas las piezas.
                    r.Errores.Add($"«{v.Que} {v.Clave}»: {etiqueta}: {ultimo?.Message ?? "Revit no creo la varilla (sin decir por que)"}");
                }
            }
            catch (Exception e)
            {
                r.Errores.Add($"«{v.Que} {v.Clave}»: {etiqueta}: {e.Message}");
            }
        }

        if (hechas > 0)
        {
            r.Piezas++;
            r.Varillas += hechas;

            if (ids is { Count: > 0 })
            {
                doc.Delete(ids);
                viejo.Remove(suyo);
            }
        }
        else if (ids is { Count: > 0 })
        {
            r.Errores.Add($"«sin armado nuevo»: {etiqueta}: no salio ninguna varilla; se dejo el armado que tenia");
        }

        return hechas > 0 ? marco : null;
    }

    /// <summary>
    /// Donde esta la pieza, en metros. Nulo -y dicho- si es de una forma que la fase 1 no arma.
    /// </summary>
    internal static MarcoPieza? Marco(
        FamilyInstance inst, ArmadoJson armado, string etiqueta, ResultadoArmado r)
    {
        var caja = inst.get_BoundingBox(null);

        if (caja is null)
        {
            r.Errores.Add($"«sin geometria»: {etiqueta}");
            return null;
        }

        double M(double internas) => Unidades.AMetros(internas);

        V3 P(XYZ p) => new(M(p.X), M(p.Y), M(p.Z));

        if (armado.EsHorizontal)
        {
            if (inst.Location is not LocationCurve lc || lc.Curve is not Line linea)
            {
                r.Errores.Add($"«trabe sin linea recta»: {etiqueta}");
                return null;
            }

            var p1 = P(linea.GetEndPoint(0));
            var p2 = P(linea.GetEndPoint(1));
            var enPlanta = Math.Sqrt(Math.Pow(p2.X - p1.X, 2) + Math.Pow(p2.Y - p1.Y, 2));

            // INCLINADA: el eje con su pendiente y la seccion acomodada con su solido (la cara de
            // abajo de la caja ya no es la de la seccion). Estribos perpendiculares al eje.
            if (enPlanta < 1e-6 || Math.Abs(p2.Z - p1.Z) / enPlanta > 0.02)
            {
                var inclinada = MarcoPieza.DeTrabeInclinada(p1, p2, Geometria.PuntosDelSolido(inst).Select(P).ToList(), armado.BaseCm);

                if (inclinada is null)
                {
                    r.Avisos.Add($"«inclinada, no se armo»: {etiqueta}. No se pudo medir su solido");
                }

                return inclinada;
            }

            // De cara a cara de columna, no de centro a centro: ver MarcoPieza.AlLargoDe.
            return MarcoPieza.DeTrabe(p1, p2, M(caja.Min.Z), armado.BaseCm)
                .AlLargoDe(Geometria.PuntosDelSolido(inst).Select(P));
        }

        if (inst.Location is not LocationPoint lp)
        {
            r.Avisos.Add($"«columna inclinada, no se armo»: {etiqueta}. La fase 1 arma columnas verticales");
            return null;
        }

        // Orientada por su SOLIDO: su giro y cual lado es la base. Ver MarcoPieza.DeColumnaMedida.
        return MarcoPieza.DeColumnaMedida(
            Geometria.PuntosDelSolido(inst).Select(P).ToList(),
            P(lp.Point), P(inst.HandOrientation), P(inst.FacingOrientation),
            M(caja.Min.Z), M(caja.Max.Z), armado.BaseCm, armado.AlturaCm);
    }

    /// <summary>Crea una varilla, o un juego de estribos, en la pieza.</summary>
    private static Rebar? Crear(
        Document doc, FamilyInstance host, VarillaArmada v, string llave, TiposDeArmado tipos,
        long? idTipo = null)
    {
        // El tipo de armadura que se eligio en la tabla; si no, el de su clave o su diametro.
        var tipo = (idTipo is long id ? tipos.PorId(id) : null) ?? tipos.Barra(v.Clave, v.DiamM);

        var curvas = new List<Curve>();

        for (var i = 1; i < v.Puntos.Count; i++)
        {
            curvas.Add(Line.CreateBound(Punto(v.Puntos[i - 1]), Punto(v.Puntos[i])));
        }

        var estilo = v.Estilo == EstiloVarilla.Estribo ? RebarStyle.StirrupTie : RebarStyle.Standard;

        // POSICIONALES, como todas las llamadas a la Revit API de este complemento: los nombres
        // de sus parametros no se pueden comprobar aqui. Ver validar.py §26.
        var rebar = Rebar.CreateFromCurves(
            doc,
            estilo,
            tipo,
            tipos.Gancho(v.GanchoIni),
            tipos.Gancho(v.GanchoFin),
            host,
            Punto(v.Normal, false),
            curvas,
            Orientacion(v.LadoIni),
            Orientacion(v.LadoFin),
            true,
            true);

        if (rebar is null)
        {
            return null;
        }

        rebar.get_Parameter(BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS)?.Set(MarcaArmado + llave);
        _hechas.Add(rebar);

        if (v.Cuenta > 1 && v.PasoM > 0)
        {
            // El juego se reparte hacia el lado de la normal, que en el estribo es el eje de
            // la pieza: del primero hacia el final.
            rebar.GetShapeDrivenAccessor().SetLayoutAsNumberWithSpacing(
                v.Cuenta, Unidades.AInternas(v.PasoM), true, true, true);
        }

        return rebar;
    }

    /// <summary>Continuar el armado de una columna a la de arriba con traslape de 40 diametros.</summary>
    public static bool TraslapeColumnas { get; set; } = true;

    /// <summary>Las cajas de todas las columnas del proyecto, para saber cual sigue arriba o abajo.</summary>
    private static List<(long Id, BoundingBoxXYZ Caja)>? _columnas;

    /// <summary>La seccion con la que se arma cada pieza de esta corrida, por su Id.</summary>
    private static readonly Dictionary<long, ArmadoJson> _armadoDe = new();

    private static ContinuidadColumna? Continuidad(FamilyInstance inst, ArmadoJson yoArmado, TiposDeArmado tipos)
    {
        var yo = inst.get_BoundingBox(null);

        if (yo is null)
        {
            return null;
        }

        _columnas ??= new FilteredElementCollector(inst.Document)
            .OfCategory(BuiltInCategory.OST_StructuralColumns).WhereElementIsNotElementType()
            .Select(e => (e.Id.Value, e.get_BoundingBox(null)))
            .Where(x => x.Item2 is not null)
            .Select(x => (x.Value, x.Item2!))
            .ToList();

        var cx = (yo.Min.X + yo.Max.X) / 2;
        var cy = (yo.Min.Y + yo.Max.Y) / 2;

        // Que cubra el centro en planta, y que arranque o acabe a menos de 40 cm (la losa entre las dos).
        var hueco = Unidades.AInternas(0.40);
        var tol = Unidades.AInternas(0.05);

        bool EnPlanta(BoundingBoxXYZ c) => c.Min.X - tol <= cx && cx <= c.Max.X + tol && c.Min.Y - tol <= cy && cy <= c.Max.Y + tol;

        var deArriba = _columnas.Where(c => c.Id != inst.Id.Value && EnPlanta(c.Caja)
                                            && c.Caja.Min.Z >= yo.Max.Z - tol && c.Caja.Min.Z <= yo.Max.Z + hueco)
            .Select(c => c.Id).ToList();
        var arriba = deArriba.Count > 0;
        var abajo = _columnas.Any(c => c.Id != inst.Id.Value && EnPlanta(c.Caja)
                                       && c.Caja.Max.Z <= yo.Min.Z + tol && c.Caja.Max.Z >= yo.Min.Z - hueco);

        if (!arriba && !abajo)
        {
            return null;
        }

        return new ContinuidadColumna(arriba, abajo) { BarrasArriba = BarrasDeArriba(inst.Document, deArriba, yoArmado, tipos) };
    }

    /// <summary>
    /// Las varillas de la pieza de arriba, SOLO si su recubrimiento es otro que el de esta (un dado de
    /// 5 cm bajo una columna de 3 cm). Entre columnas con el mismo recubrimiento -el cambio de piso- es
    /// null y el traslape queda como estaba: un diametro hacia dentro.
    /// </summary>
    private static List<(V3 Punto, double DiamM)>? BarrasDeArriba(
        Document doc, List<long> ids, ArmadoJson yo, TiposDeArmado tipos)
    {
        foreach (var id in ids)
        {
            if (!_armadoDe.TryGetValue(id, out var suyo) || doc.GetElement(new ElementId(id)) is not FamilyInstance fi)
            {
                continue;
            }

            if (Math.Abs(suyo.RecubrimientoCm - yo.RecubrimientoCm) < 0.5 || suyo.Varillas.Count == 0)
            {
                return null;
            }

            var marco = Marco(fi, suyo, string.Empty, new ResultadoArmado());

            if (marco is null)
            {
                return null;
            }

            var radio = suyo.DiamEstriboCm > 0
                ? tipos.DiametroDeDobleEstribo(tipos.Barra(suyo.ClaveEstribo, suyo.DiamEstriboCm / 100)) * 100 / 2
                : 0;

            return PlanDeArmado.BarrasEnLaBase(suyo, marco, radio);
        }

        return null;
    }

    /// <summary>Cada varilla creada con el eje de su pieza (un punto del eje y su direccion).</summary>
    /// <remarks>
    /// <c>AbajoAfuera</c>: varilla longitudinal de un CASTILLO o un CABEZAL, cuyo gancho de ABAJO abre
    /// hacia FUERA (el de arriba sigue hacia dentro). <c>Horizontal</c>: la pieza va tendida, y «de
    /// abajo» es la varilla del lecho inferior en vez del extremo de abajo.
    /// </remarks>
    private static readonly List<(Rebar Varilla, XYZ Centro, XYZ Eje, bool AbajoAfuera, bool Horizontal)> _ejes = new();

    /// <summary>
    /// La varilla y, si es la del traslape, lo que se prueba si Revit no la acepta: el mismo desvio
    /// sin gancho abajo, y recta con y sin gancho (en su lugar, hasta la misma altura).
    /// </summary>
    private static List<(VarillaArmada Varilla, string Como)> Intentos(VarillaArmada v, MarcoPieza marco)
    {
        var res = new List<(VarillaArmada, string)> { (v, string.Empty) };

        // El baston que Revit no acepte con sus ganchos va sin ellos: que no se pierda.
        if (v.Que == "baston" && (v.GanchoIni != GanchoVarilla.Ninguno || v.GanchoFin != GanchoVarilla.Ninguno))
        {
            res.Add((v with { GanchoIni = GanchoVarilla.Ninguno, GanchoFin = GanchoVarilla.Ninguno }, "sin ganchos"));
            return res;
        }

        if (v.Que != "traslape" || v.Puntos.Count < 3)
        {
            return res;
        }

        var p0 = v.Puntos[0];
        var eje = marco.Eje.Unitario();
        var recta = new List<V3> { p0, p0 + (eje * (v.Puntos[^1] - p0).Punto(eje)) };

        if (v.GanchoIni != GanchoVarilla.Ninguno)
        {
            res.Add((v with { GanchoIni = GanchoVarilla.Ninguno }, "con desvio y sin gancho abajo"));
        }

        res.Add((v with { Puntos = recta }, "recta"));

        if (v.GanchoIni != GanchoVarilla.Ninguno)
        {
            res.Add((v with { Puntos = recta, GanchoIni = GanchoVarilla.Ninguno }, "recta y sin gancho"));
        }

        return res;
    }

    /// <summary>Que es cada varilla creada en esta corrida, por su Id: para decir a que pieza toca cada aviso de Revit.</summary>
    private static readonly Dictionary<long, string> _queEs = new();

    /// <summary>De los Id que nombro Revit, de que pieza y que varilla son (los primeros de cada aviso).</summary>
    private static void QueSon(SinCuadros manejador, ResultadoArmado r)
    {
        foreach (var (texto, ids) in manejador.MotivosConIds.Take(4))
        {
            var cuales = ids.Take(6).Where(_queEs.ContainsKey).Select(i => $"{i} = {_queEs[i]}").ToList();

            if (cuales.Count > 0)
            {
                var corto = texto.Length > 40 ? texto.Substring(0, 40) + "…" : texto;
                r.Avisos.Add($"«que son los Id de Revit»: «{corto}»: {string.Join("; ", cuales)}");
            }
        }

        _queEs.Clear();
    }

    /// <summary>Las trabes del proyecto (Id, caja y direccion en planta), para los encuentros trabe-trabe.</summary>
    private static List<(long Id, BoundingBoxXYZ Caja, V3 Dir)>? _trabes;

    private static List<(long Id, BoundingBoxXYZ Caja, V3 Dir)> TrabesDe(Document doc) =>
        new FilteredElementCollector(doc)
            .OfCategory(BuiltInCategory.OST_StructuralFraming).WhereElementIsNotElementType()
            .OfType<FamilyInstance>()
            .Where(e => e.get_BoundingBox(null) is not null && e.Location is LocationCurve { Curve: Line })
            .Select(e =>
            {
                var l = (Line)((LocationCurve)e.Location).Curve;
                var d = l.GetEndPoint(1) - l.GetEndPoint(0);
                return (e.Id.Value, e.get_BoundingBox(null)!, new V3(d.X, d.Y, 0).Unitario());
            })
            .ToList();

    /// <summary>
    /// LAS TRABES SECUNDARIAS que llegan de lado a esta, lejos de sus puntas: de que S a que S ocupan a
    /// lo largo (desde su paño de arranque). Ahi se vuelven a juntar los estribos.
    /// </summary>
    internal static List<(double S1, double S2)> Secundarias(FamilyInstance trabe, MarcoPieza m, double anchoM)
    {
        var res = new List<(double, double)>();

        try
        {
            var doc = trabe.Document;
            _trabes ??= TrabesDe(doc);
            var yo = trabe.get_BoundingBox(null);

            if (yo is null)
            {
                return res;
            }

            var tol = Unidades.AInternas(0.05);
            var eje = m.Eje.Unitario();
            var lado = m.Ex.Unitario();
            var yoDir = new V3(eje.X, eje.Y, 0).Unitario();

            foreach (var (id, caja, dir) in _trabes)
            {
                if (id == trabe.Id.Value || Math.Abs(dir.Punto(yoDir)) > 0.7
                    || caja.Max.Z < yo.Min.Z - tol || caja.Min.Z > yo.Max.Z + tol
                    || caja.Max.X < yo.Min.X - tol || caja.Min.X > yo.Max.X + tol
                    || caja.Max.Y < yo.Min.Y - tol || caja.Min.Y > yo.Max.Y + tol
                    || doc.GetElement(new ElementId(id)) is not FamilyInstance otra)
                {
                    continue;
                }

                var pts = Geometria.PuntosDelSolido(otra)
                    .Select(p => new V3(Unidades.AMetros(p.X), Unidades.AMetros(p.Y), Unidades.AMetros(p.Z)))
                    .ToList();

                if (pts.Count < 4)
                {
                    continue;
                }

                var s1 = pts.Min(p => (p - m.Origen).Punto(eje));
                var s2 = pts.Max(p => (p - m.Origen).Punto(eje));
                var l1 = pts.Min(p => (p - m.Origen).Punto(lado));
                var l2 = pts.Max(p => (p - m.Origen).Punto(lado));

                // Que llegue al costado de esta (o la cruce), lejos de las puntas y que sea angosta.
                var llega = l2 >= -0.05 && l1 <= anchoM + 0.05;

                if (llega && s1 > 0.15 && s2 < m.LargoM - 0.15 && s2 - s1 < 1.0)
                {
                    res.Add((s1, s2));
                }
            }
        }
        catch (Exception)
        {
            res.Clear();
        }

        return res;
    }

    /// <summary>
    /// Los estribos de una trabe como van en Revit: los de su receta, juntados junto a cada trabe
    /// secundaria a la separacion de los extremos, un peralte a cada lado.
    /// </summary>
    internal static List<double> Confinados(FamilyInstance trabe, ArmadoJson a, MarcoPieza m, IReadOnlyList<double> estribos)
    {
        if (!a.EsHorizontal || a.SeparacionesCm is not { Count: 3 } sep || estribos.Count == 0)
        {
            return estribos.ToList();
        }

        var secundarias = Secundarias(trabe, m, a.BaseCm / 100);

        return secundarias.Count == 0
            ? estribos.ToList()
            : PlanAlzado.Confinar(estribos, secundarias, sep[0] / 100, a.AlturaCm / 100, m.LargoM);
    }

    /// <summary>Los estribos de la trabe para su alzado: los de su receta con el confinamiento.</summary>
    internal static List<double> EstribosDe(FamilyInstance trabe, ArmadoJson a, MarcoPieza m) =>
        Confinados(trabe, a, m, RecetaArmado.ParaLargo(a, m.LargoM).EstribosM);

    /// <summary>Lo que hace el armado de una trabe en cada punta.</summary>
    /// <param name="IniM">Cuanto pasa del paño de arranque (0 = acaba en su recubrimiento).</param>
    internal sealed record Puntas(double IniM, double FinM);

    /// <summary>
    /// A donde llega el armado de una trabe en cada punta. Con COLUMNA: del paño (donde Revit corta la
    /// trabe) a la cara de atras de la columna menos el recubrimiento. Con otra TRABE que la recibe
    /// (trabe-trabe): hasta el EJE de esa trabe, no al paño. La trabe se modela a eje, pero su solido
    /// acaba en el paño, y el armado se quedaba ahi sin anclar.
    /// </summary>
    private static Puntas? Anclaje(FamilyInstance trabe, MarcoPieza m, double rec, double anchoM)
    {
        try
        {
            var yo = trabe.get_BoundingBox(null);

            if (yo is null)
            {
                return null;
            }

            var doc = trabe.Document;

            _columnas ??= new FilteredElementCollector(doc)
                .OfCategory(BuiltInCategory.OST_StructuralColumns).WhereElementIsNotElementType()
                .Select(e => (e.Id.Value, e.get_BoundingBox(null)))
                .Where(x => x.Item2 is not null)
                .Select(x => (x.Value, x.Item2!))
                .ToList();

            _trabes ??= TrabesDe(doc);

            var tol = Unidades.AInternas(0.02);
            var eje = m.Eje.Unitario();
            var lado = m.Ex.Unitario();
            var yoDir = new V3(eje.X, eje.Y, 0).Unitario();

            // La pieza medida en el marco de ESTA trabe: a lo largo (desde su paño de arranque) y de lado.
            (double SMin, double SMax, double LMin, double LMax)? Medir(long id)
            {
                if (doc.GetElement(new ElementId(id)) is not FamilyInstance otra)
                {
                    return null;
                }

                var pts = Geometria.PuntosDelSolido(otra)
                    .Select(p => new V3(Unidades.AMetros(p.X), Unidades.AMetros(p.Y), Unidades.AMetros(p.Z)))
                    .ToList();

                if (pts.Count < 4)
                {
                    return null;
                }

                return (pts.Min(p => (p - m.Origen).Punto(eje)), pts.Max(p => (p - m.Origen).Punto(eje)),
                        pts.Min(p => (p - m.Origen).Punto(lado)), pts.Max(p => (p - m.Origen).Punto(lado)));
            }

            bool CruzaAltura(BoundingBoxXYZ c) => !(c.Max.Z < yo.Min.Z - tol || c.Min.Z > yo.Max.Z + tol);

            double ini = 0, fin = 0;

            foreach (var (id, caja) in _columnas)
            {
                if (!CruzaAltura(caja) || Medir(id) is not { } k || k.LMax < 0.02 || k.LMin > anchoM - 0.02)
                {
                    continue;
                }

                // Columna en el ARRANQUE: llega al paño (s ~ 0) y queda antes.
                if (Math.Abs(k.SMax) < 0.03 && k.SMin < -0.05 && -k.SMin - rec > ini)
                {
                    ini = -k.SMin - rec;
                }

                // Columna en el FINAL.
                if (Math.Abs(k.SMin - m.LargoM) < 0.03 && k.SMax > m.LargoM + 0.05 && k.SMax - m.LargoM - rec > fin)
                {
                    fin = k.SMax - m.LargoM - rec;
                }
            }

            // TRABE-TRABE: donde no hay columna, la trabe que la recibe de lado. El armado llega a su EJE.
            if (ini <= 0 || fin <= 0)
            {
                foreach (var (id, caja, dir) in _trabes)
                {
                    if (id == trabe.Id.Value || Math.Abs(dir.Punto(yoDir)) > 0.7 || !CruzaAltura(caja)
                        || Medir(id) is not { } k || k.LMax < 0.02 || k.LMin > anchoM - 0.02)
                    {
                        continue;
                    }

                    if (ini <= 0 && Math.Abs(k.SMax) < 0.03 && k.SMin < -0.05)
                    {
                        ini = -(k.SMin + k.SMax) / 2;
                    }

                    if (fin <= 0 && Math.Abs(k.SMin - m.LargoM) < 0.03 && k.SMax > m.LargoM + 0.05)
                    {
                        fin = ((k.SMin + k.SMax) / 2) - m.LargoM;
                    }
                }
            }

            return ini > 0 || fin > 0 ? new Puntas(Math.Max(0, ini), Math.Max(0, fin)) : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>Castillos y cabezales: el gancho de abajo abre hacia fuera.</summary>
    private static bool AbreAbajo(ArmadoJson a)
    {
        var e = (a.Elemento ?? string.Empty).ToUpperInvariant();
        var id = (a.Id ?? string.Empty).Trim().ToUpperInvariant();

        return e.Contains("CASTILLO") || e.Contains("CABEZAL") || id.StartsWith("K-", StringComparison.Ordinal);
    }

    /// <summary>
    /// TODOS LOS GANCHOS HACIA DENTRO. El lado del gancho se pide a Revit con una regla que no se pudo
    /// comprobar, y en algunas varillas (estribos, diamante, grapas, corridas) salia hacia fuera de la
    /// pieza. Aqui se MIDE: con la geometria ya regenerada se ve donde quedo la punta de cada gancho; si
    /// arranca alejandose del eje de la pieza, se voltea. En castillos y cabezales el de ABAJO va al reves: abre hacia fuera.
    /// </summary>
    private static void HaciaDentro(Document doc, ResultadoArmado r)
    {
        if (_ejes.Count == 0)
        {
            return;
        }

        doc.Regenerate();

        // Del punto hacia el eje de la pieza, en el plano de la seccion.
        static XYZ Radial(XYZ p, XYZ c, XYZ e)
        {
            var d = c - p;
            return d - (e * d.DotProduct(e));
        }

        var volteados = 0;

        foreach (var (v, c, e, abajoAfuera, horizontal) in _ejes)
        {
            if (!v.IsValidObject)
            {
                continue;
            }

            try
            {
                var con = v.GetCenterlineCurves(false, false, false, MultiplanarOption.IncludeOnlyPlanarCurves, 0);
                var sin = v.GetCenterlineCurves(false, true, false, MultiplanarOption.IncludeOnlyPlanarCurves, 0);

                if (con.Count == 0 || sin.Count == 0 || con.Count == sin.Count)
                {
                    continue;
                }

                var tol = Unidades.AInternas(0.003);
                var cambio = false;

                // Punta 0: la del arranque. Punta 1: la del final.
                var pares = new[]
                {
                    (Extremo: 0, Gancho: con[0].GetEndPoint(0), Base: sin[0].GetEndPoint(0)),
                    (Extremo: 1, Gancho: con[^1].GetEndPoint(1), Base: sin[^1].GetEndPoint(1))
                };

                foreach (var (ext, gancho, sinG) in pares)
                {
                    if (gancho.DistanceTo(sinG) < tol)
                    {
                        continue;
                    }

                    // POR LA DIRECCION, no por la distancia: en un castillo de 15 cm el gancho de 12
                    // diametros hacia dentro PASA el centro y su punta queda lejos del eje, y la cuenta
                    // por distancia lo volteaba hacia fuera. Hacia dentro = el gancho arranca hacia el eje.
                    var radial = Radial(sinG, c, e);
                    var hacia = gancho - sinG;

                    // CASTILLOS Y CABEZALES: el gancho de ABAJO abre hacia FUERA. De pie, es el del
                    // extremo mas bajo de la varilla; tendido, el de las varillas del lecho de abajo.
                    var otra = ext == 0 ? sin[^1].GetEndPoint(1) : sin[0].GetEndPoint(0);
                    var deAbajo = abajoAfuera && (horizontal ? sinG.Z < c.Z - tol : sinG.Z < otra.Z - tol);
                    var mal = deAbajo ? hacia.DotProduct(radial) > 0 : hacia.DotProduct(radial) < 0;

                    if (radial.GetLength() > tol && mal)
                    {
                        var o = v.GetHookOrientation(ext);
                        v.SetHookOrientation(ext, o == RebarHookOrientation.Left ? RebarHookOrientation.Right : RebarHookOrientation.Left);
                        cambio = true;
                    }
                }

                if (cambio)
                {
                    volteados++;
                }
            }
            catch (Exception)
            {
                // Si no se puede medir, se queda como lo puso Revit.
            }
        }

        if (volteados > 0)
        {
            r.Avisos.Add($"«ganchos»: {volteados} varilla(s) tenian algun gancho al lado equivocado y se voltearon (hacia dentro; en castillos y cabezales, el de abajo hacia fuera).");
        }

        _ejes.Clear();
    }

    /// <summary>Las varillas creadas en esta corrida, para dejarlas a la vista al final.</summary>
    private static readonly List<Rebar> _hechas = new();

    /// <summary>
    /// El armado A LA VISTA: en cada vista 3D se ve SOLIDO («View as Solid») y sin que lo tape el
    /// concreto («View Unobscured»); en los cortes del despiece, sin taparse. Es lo que se hace a
    /// mano en «Visibilidad de elementos de vista» de cada varilla, y por vista.
    /// </summary>
    private static void AlaVista(Document doc, List<Rebar> varillas, List<View> cortes)
    {
        if (varillas.Count == 0)
        {
            return;
        }

        var tres = new FilteredElementCollector(doc).OfClass(typeof(View3D))
            .OfType<View3D>().Where(v => !v.IsTemplate).ToList();

        foreach (var v in varillas.Where(v => v.IsValidObject))
        {
            foreach (var vista in tres)
            {
                // POR NOMBRE: SetSolidInView ya no existe en la Revit API 2026 (no compilaba en la
                // maquina del usuario) y SetUnobscuredInView puede cambiar igual. Si estan, se usan.
                Llamar(v, "SetSolidInView", vista);
                Llamar(v, "SetUnobscuredInView", vista);
            }

            foreach (var vista in cortes)
            {
                Llamar(v, "SetUnobscuredInView", vista);
            }
        }
    }

    /// <summary>
    /// <c>varilla.Metodo(vista, true)</c> si esta version de Revit lo tiene; si no, nada. En 3D, a
    /// detalle Fino, Revit 2023 en adelante ya pinta la varilla solida sin pedirlo.
    /// </summary>
    private static void Llamar(Rebar varilla, string metodo, View vista)
    {
        try
        {
            var m = varilla.GetType().GetMethods()
                .FirstOrDefault(x => x.Name == metodo && x.GetParameters().Length == 2
                                     && x.GetParameters()[0].ParameterType.IsInstanceOfType(vista)
                                     && x.GetParameters()[1].ParameterType == typeof(bool));

            m?.Invoke(varilla, new object[] { vista, true });
        }
        catch (Exception)
        {
            // Una vista que no lo admite se salta.
        }
    }

    private static RebarHookOrientation Orientacion(LadoGancho lado) =>
        lado == LadoGancho.Izquierda ? RebarHookOrientation.Left : RebarHookOrientation.Right;

    /// <summary>Un punto -o un vector, sin convertir- de metros a unidades de Revit.</summary>
    private static XYZ Punto(V3 p, bool esPunto = true) =>
        esPunto
            ? new XYZ(Unidades.AInternas(p.X), Unidades.AInternas(p.Y), Unidades.AInternas(p.Z))
            : new XYZ(p.X, p.Y, p.Z);

    /// <summary>
    /// Los tipos de varilla y de gancho del proyecto, buscados una vez y creados si faltan.
    /// </summary>
    private sealed class TiposDeArmado
    {
        private readonly Document _doc;
        private readonly ResultadoArmado _r;
        private readonly List<RebarBarType> _barras;
        private readonly Dictionary<GanchoVarilla, RebarHookType?> _ganchos = new();

        public TiposDeArmado(Document doc, ResultadoArmado r)
        {
            _doc = doc;
            _r = r;
            _barras = new FilteredElementCollector(doc)
                .OfClass(typeof(RebarBarType))
                .OfType<RebarBarType>()
                .ToList();
        }

        /// <summary>
        /// El «Diametro de curvatura de estribo/tirante» del tipo, en m; cero si no se puede leer.
        /// Por NOMBRE en texto, como las propiedades de tipo: el nombre del enum cambia entre
        /// versiones y uno que no existe tiraba la compilacion.
        /// </summary>
        public double DiametroDeDobleEstribo(RebarBarType t)
        {
            try
            {
                Parameter? p = null;

                foreach (var n in new[] { "REBAR_BAR_STIRRUP_BEND_DIAMETER", "REBAR_STANDARD_STIRRUP_BEND_DIAMETER" })
                {
                    if (p is null && Enum.TryParse<BuiltInParameter>(n, out var bip))
                    {
                        p = t.get_Parameter(bip);
                    }
                }

                foreach (var n in new[]
                         {
                             "Diámetro de curvatura de estribo/tirante", "Stirrup/Tie Bend Diameter",
                             "Diámetro de curvatura de estribo/atadura"
                         })
                {
                    p ??= t.LookupParameter(n);
                }

                return p is not null && p.StorageType == StorageType.Double ? Unidades.AMetros(p.AsDouble()) : 0;
            }
            catch (Exception)
            {
                return 0;
            }
        }

        /// <summary>Un tipo de armadura del proyecto por su Id, o null si ya no esta.</summary>
        public RebarBarType? PorId(long id) => _barras.FirstOrDefault(b => b.Id.Value == id);

        /// <summary>
        /// El tipo de varilla: el que se llame como la clave (<c>#4</c>), o el que tenga ese
        /// diametro con medio milimetro de tolerancia. Si no hay, se crea.
        /// </summary>
        public RebarBarType Barra(string clave, double diamM)
        {
            var porNombre = _barras.FirstOrDefault(b =>
                EmparejarArmado.Normalizar(b.Name) == EmparejarArmado.Normalizar(clave));

            if (porNombre is not null)
            {
                return porNombre;
            }

            var porDiametro = _barras.FirstOrDefault(b =>
                Math.Abs(Unidades.AMetros(b.BarNominalDiameter) - diamM) <= 0.0005);

            if (porDiametro is not null)
            {
                return porDiametro;
            }

            var nuevo = RebarBarType.Create(_doc);
            nuevo.BarNominalDiameter = Unidades.AInternas(diamM);
            nuevo.BarModelDiameter = Unidades.AInternas(diamM);
            nuevo.Name = clave;

            _barras.Add(nuevo);
            _r.TiposCreados.Add($"varilla {clave} ({diamM * 1000:0.#} mm)");

            return nuevo;
        }

        /// <summary>
        /// El tipo del DIAMANTE: el del proyecto que diga DIAMANTE y tenga su numero; si no hay, una
        /// copia del tipo del estribo (o el de su diametro) llamada «VAR #3C ESTRIBOS DIAMANTE».
        /// </summary>
        public RebarBarType Diamante(string clave, double diamM, RebarBarType? delEstribo)
        {
            var hay = _barras.FirstOrDefault(b => NombresDeVarilla.EsDiamanteDe(b.Name, clave));

            if (hay is not null)
            {
                return hay;
            }

            var origen = delEstribo ?? Barra(clave, diamM);
            var nombre = NombresDeVarilla.Diamante(clave);

            if (origen.Duplicate(nombre) is RebarBarType nuevo)
            {
                _barras.Add(nuevo);
                _r.TiposCreados.Add("varilla " + nombre);
                return nuevo;
            }

            return origen;
        }

        /// <summary>
        /// El gancho: <b>los de CadLink</b>, creados una vez con su nombre. Se crean propios en
        /// vez de usar los de la plantilla para que midan lo que miden en el plano: 12
        /// diametros el de 90° y 6 el de 135°, aunque la plantilla traiga otros.
        /// </summary>
        public RebarHookType? Gancho(GanchoVarilla g)
        {
            if (g == GanchoVarilla.Ninguno)
            {
                return null;
            }

            if (_ganchos.TryGetValue(g, out var hecho))
            {
                return hecho;
            }

            var (nombre, grados, multiplo, estilo) = g == GanchoVarilla.De90
                ? ("CadLink - 90° (12 db)", 90.0, 12.0, RebarStyle.Standard)
                : ("CadLink - 135° estribo (6 db)", 135.0, 6.0, RebarStyle.StirrupTie);

            var tipo = new FilteredElementCollector(_doc)
                .OfClass(typeof(RebarHookType))
                .OfType<RebarHookType>()
                .FirstOrDefault(h => h.Name == nombre);

            if (tipo is null)
            {
                tipo = RebarHookType.Create(_doc, grados * Math.PI / 180, multiplo);
                tipo.Name = nombre;
                tipo.Style = estilo;
                _r.TiposCreados.Add("gancho " + nombre);
            }

            _ganchos[g] = tipo;
            return tipo;
        }
    }
}
