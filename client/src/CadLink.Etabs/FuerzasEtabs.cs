using System.Globalization;
using CadLink.Diseno.Integracion;

namespace CadLink.Etabs;

// ============================================================================
//  LAS FUERZAS DEL ANÁLISIS DE ETABS AL MODELO NEUTRO DEL DISEÑO (CadLink.Diseno.Integracion)
//
//  Lee del modelo abierto, en una sola pasada y en kgf-cm:
//    - los niveles, la cuadrícula (con su origen y su giro), las barras con su sección, sus nudos,
//      su ángulo y su punto de inserción, y los piers con su geometría;
//    - los casos de carga con su estado y su naturaleza, y las combinaciones con sus términos;
//    - de cada caso o combinación pedida: las fuerzas de todas las barras en sus estaciones, las de
//      los piers y las reacciones de la base.
//  Con el mismo enlace tardío que el resto de CadLink.Etabs (Com.CallConNombres: la firma real de
//  cada método da el tamaño del arreglo y los resultados salen por el nombre del parámetro).
//
//  LAS FIRMAS. Se leyeron por reflexión de la librería de interop de ETABS 2016 (ETABS2016.dll, la
//  del repositorio público bsitler/ETABS_Wrapper): nombres, orden y tipo de los parámetros, y los
//  números de las enumeraciones. La ayuda de CSI (docs.csiamerica.com) no se pudo consultar desde
//  aquí. ETABSv1 (ETABS 17 en adelante) conserva los nombres de los métodos que ya usa EtabsReader
//  (GetAllFrames, GetStories_2, GetGridSys_2…); los de resultados (FrameForce, PierForce, JointReact,
//  GetCaseStatus y Results.Setup) conviene confirmarlos con el ETABS de la empresa:
//    cSapModel.GetPresentUnits() : eUnits;  SetPresentUnits(eUnits Units)        kgf_cm_C = 14
//    cStory.GetStories_2(ref BaseElevation, ref NumberStories, ref StoryNames, ref StoryElevations,
//        ref StoryHeights, …)   y, si no está, GetStories(ref NumberStories, ref StoryNames, …)
//    cGridSys.GetNameList(ref NumberNames, ref MyName)
//    cGridSys.GetGridSys_2(Name, ref Xo, ref Yo, ref RZ, ref GridSysType, ref NumXLines, ref NumYLines,
//        ref GridLineIDX, ref GridLineIDY, ref OrdinateX, ref OrdinateY, ref VisibleX, ref VisibleY,
//        ref BubbleLocX, ref BubbleLocY)
//    cFrameObj.GetAllFrames(ref NumberNames, ref MyName, ref PropName, ref StoryName, ref PointName1,
//        ref PointName2, ref Point1X, ref Point1Y, ref Point1Z, ref Point2X, ref Point2Y, ref Point2Z,
//        ref Angle, ref Offset1X, ref Offset2X, ref Offset1Y, ref Offset2Y, ref Offset1Z, ref Offset2Z,
//        ref CardinalPoint, string csys = "Global")
//    cFrameObj.GetLabelNameList(ref NumberNames, ref MyName, ref MyLabel, ref MyStory)
//    cPropFrame.GetTypeOAPI(Name, ref eFramePropType PropType)        Rectangular = 8, Circle = 9
//    cPropFrame.GetRectangle(Name, ref FileName, ref MatProp, ref T3, ref T2, ref Color, ref Notes, ref GUID)
//    cPropFrame.GetCircle(Name, ref FileName, ref MatProp, ref T3, ref Color, ref Notes, ref GUID)
//    cPierLabel.GetNameList(ref NumberNames, ref MyName)
//    cPierLabel.GetSectionProperties(Name, ref NumberStories, ref StoryName, ref AxisAngle,
//        ref NumAreaObjs, ref NumLineObjs, ref WidthBot, ref ThicknessBot, ref WidthTop, ref ThicknessTop,
//        ref MatProp, ref CGBotX, ref CGBotY, ref CGBotZ, ref CGTopX, ref CGTopY, ref CGTopZ)
//    cLoadCases.GetNameList(ref NumberNames, ref MyName, eLoadCaseType CaseType = 0)
//    cLoadCases.GetTypeOAPI(Name, ref eLoadCaseType CaseType, ref int SubType)   espectro = 4, modal = 3
//    cLoadPatterns.GetNameList(ref NumberNames, ref MyName);  GetLoadType(Name, ref eLoadPatternType MyType)
//    cCombo.GetNameList(ref NumberNames, ref MyName);  cCombo.GetTypeOAPI(name, ref int ComboType)
//    cCombo.GetCaseList(Name, ref NumberItems, ref eCNameType[] CNameType, ref string[] CName, ref double[] SF)
//    cAnalyze.GetCaseStatus(ref NumberItems, ref string[] CaseName, ref int[] Status)
//    cAnalysisResultsSetup.DeselectAllCasesAndCombosForOutput();
//        SetCaseSelectedForOutput(Name, Selected = true);  SetComboSelectedForOutput(Name, Selected = true);
//        GetCaseSelectedForOutput(Name, ref Selected);  GetComboSelectedForOutput(Name, ref Selected)
//    cAnalysisResults.FrameForce(Name, eItemTypeElm ItemTypeElm, ref NumberResults, ref Obj, ref ObjSta,
//        ref Elm, ref ElmSta, ref LoadCase, ref StepType, ref StepNum, ref P, ref V2, ref V3, ref T, ref M2, ref M3)
//    cAnalysisResults.PierForce(ref NumberResults, ref StoryName, ref PierName, ref LoadCase, ref Location,
//        ref P, ref V2, ref V3, ref T, ref M2, ref M3)
//    cAnalysisResults.JointReact(Name, eItemTypeElm ItemTypeElm, ref NumberResults, ref Obj, ref Elm,
//        ref LoadCase, ref StepType, ref StepNum, ref F1, ref F2, ref F3, ref M1, ref M2, ref M3)
//    eItemTypeElm: ObjectElm = 0, Element = 1, GroupElm = 2, SelectionElm = 3.
//
//  LO QUE NO SE REPITE DEL PROGRAMA ORIGINAL (revisión técnica, sección 4.8 y problemas 8 a 14):
//    - GetCaseStatus devuelve TODOS los casos con su estado en dos arreglos paralelos: aquí se
//      arma el diccionario nombre → estado. El original pasaba un caso y leía [2][0], así que todos
//      tomaban el estado del primero del modelo (problema 8).
//    - La cuadrícula se pasa a globales con su origen (Xo, Yo) y su giro RZ (problema 9).
//    - Aquí no se envuelve nada: se guarda cada combinación con sus pasos (problema 10); la
//      envolvente la hace CombinacionesDelModelo, solo con lo elegido y avisando lo que falte.
//    - No hay rutas de ETABS: se usa la conexión de CadLink al ETABS abierto (problema 13).
//    - La naturaleza de un caso sale de su tipo (espectro, patrón Quake, Dead…), nunca del nombre;
//      la dirección del sismo no se deduce (problema 14).
//
//  LAS UNIDADES. Se piden kgf-cm (SetPresentUnits(14)) para que todo llegue en las unidades del
//  motor, y al terminar se dejan las que estaban antes de la lectura (pase lo que pase, en un
//  finally). Las del usuario las devuelve EtabsConnection al cerrarse, como siempre. También se
//  deja la selección de casos de salida como estaba.
//
//  Adaptado de motor/etabs/oapi/extractor_completo.py (_frame_force_lote, _extraer_cargas,
//  _extraer_casos_piers y _reacciones_nudos) de STRUCTURAL DESIGN (© 2026 Luis Maldonado de la
//  Torre, licencia MIT; ver AGRADECIMIENTOS.md).
// ============================================================================

/// <summary>Qué se lee además de las fuerzas de las barras.</summary>
public sealed class OpcionesDeLecturaDeFuerzas
{
    /// <summary>Leer los piers y sus fuerzas.</summary>
    public bool LeerPiers { get; init; } = true;

    /// <summary>Leer las reacciones de la base.</summary>
    public bool LeerReacciones { get; init; } = true;

    /// <summary>El grupo de ETABS con todo el modelo, para leer las fuerzas en una sola llamada.</summary>
    public string Grupo { get; init; } = "All";
}

/// <summary>La lectura de las fuerzas del análisis de ETABS al modelo neutro del diseño.</summary>
public static class FuerzasEtabs
{
    /// <summary>eUnits.kgf_cm_C: kilogramo fuerza, centímetro, grados Celsius.</summary>
    public const int UnidadesKgfCm = 14;

    /// <summary>eItemTypeElm.ObjectElm: el nombre es el de un objeto.</summary>
    private const int PorObjeto = 0;

    /// <summary>eItemTypeElm.GroupElm: el nombre es el de un grupo.</summary>
    private const int PorGrupo = 2;

    /// <summary>eFramePropType.Rectangular.</summary>
    private const int Rectangular = 8;

    /// <summary>eFramePropType.Circle.</summary>
    private const int Circular = 9;

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>
    /// Solo los casos y las combinaciones con su estado y su naturaleza: lo que hace falta para que
    /// el usuario elija con qué diseñar (es rápido: no lee geometría ni resultados).
    /// </summary>
    public static ModeloDeFuerzas LeerCasos(EtabsConnection cx)
    {
        var m = new ModeloDeFuerzas { Archivo = cx.Modelo };
        Casos(cx.SapModel, m);
        Combinaciones(cx.SapModel, m);
        return m;
    }

    /// <summary>
    /// El modelo completo con las fuerzas de los casos y combinaciones pedidos (las de diseño, las de
    /// servicio y la gravitacional de Vg: <c>SeleccionDeCombinaciones.Nombres</c>).
    /// </summary>
    /// <exception cref="EtabsException">Si ETABS no acepta las unidades kgf-cm: sin ellas los números no servirían.</exception>
    public static ModeloDeFuerzas Leer(EtabsConnection cx, IEnumerable<string> nombres, OpcionesDeLecturaDeFuerzas? opciones = null)
    {
        var o = opciones ?? new OpcionesDeLecturaDeFuerzas();
        var sap = cx.SapModel;
        var m = new ModeloDeFuerzas { Archivo = cx.Modelo };
        var antes = UnidadesActuales(sap);

        try
        {
            if (!PonerUnidades(sap, UnidadesKgfCm) || UnidadesActuales(sap) != UnidadesKgfCm)
            {
                throw new EtabsException("ETABS no aceptó las unidades kgf-cm (SetPresentUnits): no se leen las fuerzas para no entregar números en otras unidades.");
            }

            Niveles(sap, m);
            Cuadricula(sap, m);
            Barras(sap, m);

            if (o.LeerPiers)
            {
                Piers(sap, m);
            }

            Casos(sap, m);
            Combinaciones(sap, m);
            Resultados(sap, m, nombres.Where(n => !string.IsNullOrWhiteSpace(n)).Distinct(StringComparer.Ordinal).ToList(), o);
        }
        finally
        {
            if (antes is int u)
            {
                PonerUnidades(sap, u);
            }
            else
            {
                m.Avisos.Add("No se pudieron leer las unidades que tenía ETABS antes de la lectura: quedan en kgf-cm hasta que se cierre la conexión.");
            }
        }

        return m;
    }

    // ------------------------------------------------------------------------------------
    //  Unidades
    // ------------------------------------------------------------------------------------

    private static int? UnidadesActuales(object sap)
    {
        try
        {
            var r = Com.Call(sap, "GetPresentUnits", Array.Empty<object?>());
            return r is null ? null : Convert.ToInt32(r, Inv);
        }
        catch (Exception ex) when (EsFallo(ex))
        {
            return null;
        }
    }

    private static bool PonerUnidades(object sap, int unidades)
    {
        try
        {
            var r = Com.Call(sap, "SetPresentUnits", new object?[] { unidades });
            return r is null || Convert.ToInt32(r, Inv) == 0;
        }
        catch (Exception ex) when (EsFallo(ex))
        {
            return false;
        }
    }

    // ------------------------------------------------------------------------------------
    //  Geometría
    // ------------------------------------------------------------------------------------

    private static void Niveles(object sap, ModeloDeFuerzas m)
    {
        var story = Com.TryGet(sap, "Story");

        if (story is null)
        {
            m.Avisos.Add("El modelo no expone sus pisos (Story).");
            return;
        }

        var r = Llamar(story, "GetStories_2");

        if (r is not { Codigo: 0 })
        {
            r = Llamar(story, "GetStories");
        }

        if (r is not { Codigo: 0 })
        {
            m.Avisos.Add("No se pudieron leer los pisos (GetStories_2 ni GetStories).");
            return;
        }

        var nombres = Textos(r, "StoryNames");
        var cotas = Numeros(r, "StoryElevations");
        var alturas = Numeros(r, "StoryHeights");

        for (var i = 0; i < nombres.Length && i < cotas.Length; i++)
        {
            var altura = i < alturas.Length ? alturas[i] : 0;

            // La base (altura 0 en la cota más baja) no es un entrepiso.
            if (altura <= 0 && cotas[i] <= cotas.Min() + 1e-6)
            {
                continue;
            }

            m.Niveles.Add(new NivelDelModelo(nombres[i], cotas[i], altura));
        }

        m.Niveles.Sort((a, b) => a.Elevacion.CompareTo(b.Elevacion));
    }

    private static void Cuadricula(object sap, ModeloDeFuerzas m)
    {
        var grid = Com.TryGet(sap, "GridSys");

        if (grid is null)
        {
            return;
        }

        var lista = Llamar(grid, "GetNameList");

        foreach (var sistema in lista is { Codigo: 0 } ? Textos(lista, "MyName") : Array.Empty<string>())
        {
            var r = Llamar(grid, "GetGridSys_2", ("Name", 0, sistema));

            if (r is not { Codigo: 0 })
            {
                m.Avisos.Add($"No se pudo leer el sistema de ejes «{sistema}» (GetGridSys_2).");
                continue;
            }

            var tipo = Texto(r, "GridSysType");

            if (tipo.Length > 0 && !tipo.StartsWith("Cartesian", StringComparison.OrdinalIgnoreCase))
            {
                m.Avisos.Add($"El sistema de ejes «{sistema}» es {tipo}: solo se leen los cartesianos.");
                continue;
            }

            var (xo, yo, rz) = (Numero(r, "Xo"), Numero(r, "Yo"), Numero(r, "RZ"));

            foreach (var (ids, ordenadas, visibles, lineaX) in new[]
                     {
                         (Textos(r, "GridLineIDX"), Numeros(r, "OrdinateX"), Banderas(r, "VisibleX"), true),
                         (Textos(r, "GridLineIDY"), Numeros(r, "OrdinateY"), Banderas(r, "VisibleY"), false)
                     })
            {
                for (var i = 0; i < ordenadas.Length; i++)
                {
                    // Un eje apagado en el modelo no es un eje del plano (EtabsReader hace lo mismo).
                    if (i < visibles.Length && !visibles[i] && visibles.Any(v => v))
                    {
                        continue;
                    }

                    var id = i < ids.Length && ids[i].Trim().Length > 0 ? ids[i].Trim() : (i + 1).ToString(Inv);
                    m.Ejes.Add(EjeDeCuadricula.DeSistema(id, lineaX, ordenadas[i], xo, yo, rz, sistema));
                }
            }
        }
    }

    private static void Barras(object sap, ModeloDeFuerzas m)
    {
        var frameObj = Com.TryGet(sap, "FrameObj");
        var propFrame = Com.TryGet(sap, "PropFrame");

        if (frameObj is null)
        {
            m.Avisos.Add("El modelo no expone sus barras (FrameObj).");
            return;
        }

        var r = Llamar(frameObj, "GetAllFrames");

        if (r is not { Codigo: 0 })
        {
            m.Avisos.Add("No se pudieron leer las barras con FrameObj.GetAllFrames.");
            return;
        }

        var nombres = Textos(r, "MyName");
        var props = Textos(r, "PropName");
        var pisos = Textos(r, "StoryName");
        var (p1, p2) = (Textos(r, "PointName1"), Textos(r, "PointName2"));
        var (x1, y1, z1) = (Numeros(r, "Point1X"), Numeros(r, "Point1Y"), Numeros(r, "Point1Z"));
        var (x2, y2, z2) = (Numeros(r, "Point2X"), Numeros(r, "Point2Y"), Numeros(r, "Point2Z"));
        var angulos = Numeros(r, "Angle");
        var (o1x, o2x, o1y, o2y, o1z, o2z) = (Numeros(r, "Offset1X"), Numeros(r, "Offset2X"), Numeros(r, "Offset1Y"),
            Numeros(r, "Offset2Y"), Numeros(r, "Offset1Z"), Numeros(r, "Offset2Z"));
        var cardinales = Enteros(Valor(r, "CardinalPoint"));

        var etiquetas = new Dictionary<string, string>(StringComparer.Ordinal);
        var l = Llamar(frameObj, "GetLabelNameList");

        if (l is { Codigo: 0 })
        {
            var ns = Textos(l, "MyName");
            var ls = Textos(l, "MyLabel");

            for (var i = 0; i < ns.Length && i < ls.Length; i++)
            {
                etiquetas[ns[i]] = ls[i];
            }
        }

        var secciones = new Dictionary<string, SeccionDeBarra>(StringComparer.Ordinal);

        for (var i = 0; i < nombres.Length; i++)
        {
            var prop = En(props, i);

            if (!secciones.TryGetValue(prop, out var sec))
            {
                sec = Seccion(propFrame, prop, m);
                secciones[prop] = sec;
            }

            var pi = new PuntoDelModelo(En(x1, i), En(y1, i), En(z1, i));
            var pj = new PuntoDelModelo(En(x2, i), En(y2, i), En(z2, i));
            var angulo = En(angulos, i);
            var (dx, dy) = (0.0, 0.0);

            // El centro real de una columna en planta: su punto cardinal y los desplazamientos de sus
            // nudos (en globales: GetAllFrames los da en el sistema que se pide, «Global» por omisión).
            if (Math.Sqrt(((pj.X - pi.X) * (pj.X - pi.X)) + ((pj.Y - pi.Y) * (pj.Y - pi.Y))) <= BarraDelModelo.DesplomeDeColumna)
            {
                var desplazamiento = new[] { (En(o1x, i) + En(o2x, i)) / 2, (En(o1y, i) + En(o2y, i)) / 2, (En(o1z, i) + En(o2z, i)) / 2 };
                var cardinal = i < cardinales.Length ? cardinales[i] : PuntoDeInsercion.Centroide;
                (dx, dy) = PuntoDeInsercion.EnPlanta(true, 0, 0, angulo, desplazamiento, false, cardinal, sec.T3, sec.T2);
            }

            var b0 = new BarraDelModelo
            {
                Nombre = nombres[i],
                Etiqueta = etiquetas.TryGetValue(nombres[i], out var et) ? et : string.Empty,
                Nivel = En(pisos, i),
                Seccion = sec,
                I = pi,
                J = pj,
                NudoI = En(p1, i),
                NudoJ = En(p2, i),
                Angulo = angulo,
                CorrimientoX = dx,
                CorrimientoY = dy
            };

            m.Barras.Add(b0);
        }
    }

    private static SeccionDeBarra Seccion(object? propFrame, string nombre, ModeloDeFuerzas m)
    {
        if (propFrame is null || nombre.Length == 0)
        {
            return new SeccionDeBarra(nombre, FormaDeSeccion.Otra, 0, 0);
        }

        var tipo = Llamar(propFrame, "GetTypeOAPI", ("Name", 0, nombre));
        var t = tipo is { Codigo: 0 } ? Convert.ToInt32(Valor(tipo, "PropType") ?? 0, Inv) : 0;

        if (t == Rectangular && Llamar(propFrame, "GetRectangle", ("Name", 0, nombre)) is { Codigo: 0 } rect)
        {
            return new SeccionDeBarra(nombre, FormaDeSeccion.Rectangular, Numero(rect, "T3"), Numero(rect, "T2"), Texto(rect, "MatProp"));
        }

        if (t == Circular && Llamar(propFrame, "GetCircle", ("Name", 0, nombre)) is { Codigo: 0 } circ)
        {
            var d = Numero(circ, "T3");
            return new SeccionDeBarra(nombre, FormaDeSeccion.Circular, d, d, Texto(circ, "MatProp"));
        }

        m.Avisos.Add($"La sección «{nombre}» no es rectangular ni circular (tipo {t} de ETABS): sus barras no se diseñan.");
        return new SeccionDeBarra(nombre, FormaDeSeccion.Otra, 0, 0);
    }

    private static void Piers(object sap, ModeloDeFuerzas m)
    {
        var pierLabel = Com.TryGet(sap, "PierLabel");

        if (pierLabel is null)
        {
            return;
        }

        var lista = Llamar(pierLabel, "GetNameList");

        foreach (var nombre in lista is { Codigo: 0 } ? Textos(lista, "MyName") : Array.Empty<string>())
        {
            var r = Llamar(pierLabel, "GetSectionProperties", ("Name", 0, nombre));

            if (r is not { Codigo: 0 })
            {
                m.Avisos.Add($"No se pudo leer la geometría del pier «{nombre}» (GetSectionProperties).");
                continue;
            }

            var pisos = Textos(r, "StoryName");
            var (angulo, lb, tb, lt, tt) = (Numeros(r, "AxisAngle"), Numeros(r, "WidthBot"), Numeros(r, "ThicknessBot"), Numeros(r, "WidthTop"), Numeros(r, "ThicknessTop"));
            var materiales = Textos(r, "MatProp");
            var (bx, by, bz) = (Numeros(r, "CGBotX"), Numeros(r, "CGBotY"), Numeros(r, "CGBotZ"));
            var (tx, ty, tz) = (Numeros(r, "CGTopX"), Numeros(r, "CGTopY"), Numeros(r, "CGTopZ"));

            for (var i = 0; i < pisos.Length; i++)
            {
                m.Piers.Add(new PierDelModelo
                {
                    Nombre = nombre,
                    Nivel = pisos[i],
                    Angulo = En(angulo, i),
                    LongitudInferior = En(lb, i),
                    EspesorInferior = En(tb, i),
                    LongitudSuperior = En(lt, i),
                    EspesorSuperior = En(tt, i),
                    CentroInferior = new PuntoDelModelo(En(bx, i), En(by, i), En(bz, i)),
                    CentroSuperior = new PuntoDelModelo(En(tx, i), En(ty, i), En(tz, i)),
                    Material = En(materiales, i)
                });
            }
        }
    }

    // ------------------------------------------------------------------------------------
    //  Casos y combinaciones
    // ------------------------------------------------------------------------------------

    private static void Casos(object sap, ModeloDeFuerzas m)
    {
        var loadCases = Com.TryGet(sap, "LoadCases");

        if (loadCases is null)
        {
            m.Avisos.Add("El modelo no expone sus casos de carga (LoadCases).");
            return;
        }

        var lista = Llamar(loadCases, "GetNameList");
        var nombres = lista is { Codigo: 0 } ? Textos(lista, "MyName") : Array.Empty<string>();

        // Los patrones de carga, para la naturaleza de los casos estáticos que ETABS crea con su mismo nombre.
        var patrones = new Dictionary<string, int>(StringComparer.Ordinal);

        if (Com.TryGet(sap, "LoadPatterns") is { } loadPatterns && Llamar(loadPatterns, "GetNameList") is { Codigo: 0 } lp)
        {
            foreach (var p in Textos(lp, "MyName"))
            {
                if (Llamar(loadPatterns, "GetLoadType", ("Name", 0, p)) is { Codigo: 0 } t)
                {
                    patrones[p] = Convert.ToInt32(Valor(t, "MyType") ?? 0, Inv);
                }
            }
        }

        // El estado de TODOS los casos en una llamada: dos arreglos paralelos, nombre y estado.
        var estados = new Dictionary<string, EstadoDelCaso>(StringComparer.Ordinal);

        if (Com.TryGet(sap, "Analyze") is { } analyze && Llamar(analyze, "GetCaseStatus") is { Codigo: 0 } st)
        {
            var casos = Textos(st, "CaseName");
            var valores = Enteros(Valor(st, "Status"));

            for (var i = 0; i < casos.Length && i < valores.Length; i++)
            {
                estados[casos[i]] = valores[i] is >= 1 and <= 4 ? (EstadoDelCaso)valores[i] : EstadoDelCaso.Desconocido;
            }
        }
        else
        {
            m.Avisos.Add("No se pudo leer el estado de los casos (Analyze.GetCaseStatus): se toman como de estado desconocido.");
        }

        foreach (var n in nombres)
        {
            var tipo = Llamar(loadCases, "GetTypeOAPI", ("Name", 0, n)) is { Codigo: 0 } t ? Convert.ToInt32(Valor(t, "CaseType") ?? 0, Inv) : 0;
            m.Casos.Add(new CasoDeCarga(n, tipo, estados.TryGetValue(n, out var e) ? e : EstadoDelCaso.Desconocido, Naturaleza(tipo, patrones, n)));
        }
    }

    /// <summary>
    /// Qué carga es un caso, por su tipo (eLoadCaseType) y, en uno estático, por el tipo del patrón
    /// del mismo nombre (eLoadPatternType: Dead 1, SuperDead 2, Live 3, ReduceLive 4, Quake 5, Wind 6,
    /// RoofLive 11). Nunca por el texto del nombre.
    /// </summary>
    private static NaturalezaDeCarga Naturaleza(int tipoDeCaso, Dictionary<string, int> patrones, string nombre)
    {
        if (tipoDeCaso == CasoDeCarga.Espectral)
        {
            return NaturalezaDeCarga.Sismo;
        }

        if (tipoDeCaso == 3)
        {
            return NaturalezaDeCarga.Otra;
        }

        if (!patrones.TryGetValue(nombre, out var p))
        {
            return NaturalezaDeCarga.Desconocida;
        }

        return p switch
        {
            1 or 2 => NaturalezaDeCarga.Muerta,
            3 or 4 or 11 => NaturalezaDeCarga.Viva,
            5 => NaturalezaDeCarga.Sismo,
            6 => NaturalezaDeCarga.Viento,
            _ => NaturalezaDeCarga.Otra
        };
    }

    private static void Combinaciones(object sap, ModeloDeFuerzas m)
    {
        var combo = Com.TryGet(sap, "RespCombo");

        if (combo is null)
        {
            return;
        }

        var lista = Llamar(combo, "GetNameList");

        foreach (var n in lista is { Codigo: 0 } ? Textos(lista, "MyName") : Array.Empty<string>())
        {
            var tipo = Llamar(combo, "GetTypeOAPI", ("name", 0, n)) is { Codigo: 0 } t ? Convert.ToInt32(Valor(t, "ComboType") ?? -1, Inv) : -1;
            var partes = new List<ParteDeCombinacion>();

            if (Llamar(combo, "GetCaseList", ("Name", 0, n)) is { Codigo: 0 } cl)
            {
                var tipos = Enteros(Valor(cl, "CNameType"));
                var nombres = Textos(cl, "CName");
                var factores = Numeros(cl, "SF");

                for (var i = 0; i < nombres.Length; i++)
                {
                    partes.Add(new ParteDeCombinacion(nombres[i], i < tipos.Length && tipos[i] == 1, En(factores, i)));
                }
            }
            else
            {
                m.Avisos.Add($"No se pudieron leer los términos de la combinación «{n}» (GetCaseList).");
            }

            m.Combinaciones.Add(new CombinacionDeCargas(n, tipo is >= 0 and <= 4 ? (TipoDeCombinacion)tipo : TipoDeCombinacion.Desconocido, partes));
        }
    }

    // ------------------------------------------------------------------------------------
    //  Resultados
    // ------------------------------------------------------------------------------------

    private static void Resultados(object sap, ModeloDeFuerzas m, IReadOnlyList<string> nombres, OpcionesDeLecturaDeFuerzas o)
    {
        if (nombres.Count == 0)
        {
            return;
        }

        var results = Com.TryGet(sap, "Results");
        var setup = results is null ? null : Com.TryGet(results, "Setup");

        if (results is null || setup is null)
        {
            m.Avisos.Add("El modelo no expone sus resultados (Results.Setup): no se leyeron fuerzas.");
            return;
        }

        var grupo = Grupo(sap, o.Grupo);

        if (grupo is null)
        {
            m.Avisos.Add($"El modelo no tiene el grupo «{o.Grupo}»: las fuerzas se piden barra por barra (tarda más).");
        }

        var seleccion = SeleccionDeSalida(setup, m);
        var barras = new Dictionary<string, BarraDelModelo>(StringComparer.Ordinal);

        foreach (var b in m.Barras)
        {
            barras.TryAdd(b.Nombre, b);
        }

        var piers = new Dictionary<(string Nivel, string Nombre), PierDelModelo>();

        foreach (var p in m.Piers)
        {
            piers.TryAdd((p.Nivel, p.Nombre), p);
        }

        var apoyos = new Dictionary<string, ApoyoDelModelo>(StringComparer.Ordinal);
        var puntos = new Dictionary<string, PuntoDelModelo>(StringComparer.Ordinal);

        foreach (var b in m.Barras)
        {
            puntos.TryAdd(b.NudoI, b.I);
            puntos.TryAdd(b.NudoJ, b.J);
        }

        try
        {
            foreach (var nombre in nombres)
            {
                var esCombo = m.Combinacion(nombre) is not null;

                if (!esCombo && m.Caso(nombre) is null)
                {
                    m.Avisos.Add($"«{nombre}» no es un caso ni una combinación del modelo: no se lee.");
                    continue;
                }

                if (!Seleccionar(setup, nombre, esCombo))
                {
                    m.Avisos.Add($"ETABS no dejó seleccionar «{nombre}» para la salida: no se leen sus resultados.");
                    continue;
                }

                var renglones = FuerzasDeBarras(results, grupo, barras, m);

                if (renglones == 0)
                {
                    m.Avisos.Add($"«{nombre}» no dio fuerzas de barras: ¿está analizado el modelo? ({CombinacionesDelModelo.Estado(m.EstadoDe(nombre))}).");
                    continue;
                }

                m.Leidas.Add(nombre);

                if (o.LeerPiers && m.Piers.Count > 0)
                {
                    FuerzasDePiers(results, piers, m);
                }

                if (o.LeerReacciones)
                {
                    Reacciones(sap, results, grupo, apoyos, puntos, m);
                }
            }
        }
        finally
        {
            RestaurarSeleccion(setup, seleccion);
        }

        m.Apoyos.AddRange(apoyos.Values.OrderBy(a => a.Nudo, StringComparer.Ordinal));
    }

    /// <summary>El nombre del grupo con todo el modelo, como lo tiene el modelo («All»), o null.</summary>
    private static string? Grupo(object sap, string buscado)
    {
        var groupDef = Com.TryGet(sap, "GroupDef");

        if (groupDef is null || Llamar(groupDef, "GetNameList") is not { Codigo: 0 } r)
        {
            return null;
        }

        return Textos(r, "MyName").FirstOrDefault(g => string.Equals(g, buscado, StringComparison.OrdinalIgnoreCase));
    }

    private static bool Seleccionar(object setup, string nombre, bool esCombo)
    {
        try
        {
            Com.Call(setup, "DeselectAllCasesAndCombosForOutput", Array.Empty<object?>());
            var r = Com.Call(setup, esCombo ? "SetComboSelectedForOutput" : "SetCaseSelectedForOutput", new object?[] { nombre, true });
            return r is null || Convert.ToInt32(r, Inv) == 0;
        }
        catch (Exception ex) when (EsFallo(ex))
        {
            return false;
        }
    }

    /// <summary>Lo que el usuario tenía seleccionado para la salida, para dejarlo igual al terminar.</summary>
    private static List<(string Nombre, bool EsCombo)> SeleccionDeSalida(object setup, ModeloDeFuerzas m)
    {
        var seleccion = new List<(string, bool)>();

        foreach (var (n, esCombo) in m.Casos.Select(c => (c.Nombre, false)).Concat(m.Combinaciones.Select(c => (c.Nombre, true))))
        {
            var r = Llamar(setup, esCombo ? "GetComboSelectedForOutput" : "GetCaseSelectedForOutput", ("Name", 0, n));

            if (r is { Codigo: 0 } && Valor(r, "Selected") is bool b && b)
            {
                seleccion.Add((n, esCombo));
            }
        }

        return seleccion;
    }

    private static void RestaurarSeleccion(object setup, List<(string Nombre, bool EsCombo)> seleccion)
    {
        try
        {
            Com.Call(setup, "DeselectAllCasesAndCombosForOutput", Array.Empty<object?>());

            foreach (var (n, esCombo) in seleccion)
            {
                Com.Call(setup, esCombo ? "SetComboSelectedForOutput" : "SetCaseSelectedForOutput", new object?[] { n, true });
            }
        }
        catch (Exception ex) when (EsFallo(ex))
        {
            // Dejar la selección como estaba es cortesía: si falla, los resultados ya se leyeron.
        }
    }

    /// <summary>Las fuerzas de todas las barras con lo seleccionado: en una llamada con el grupo o, si no, barra por barra.</summary>
    private static int FuerzasDeBarras(object results, string? grupo, Dictionary<string, BarraDelModelo> barras, ModeloDeFuerzas m)
    {
        if (grupo is not null && Llamar(results, "FrameForce", ("Name", 0, grupo), ("ItemTypeElm", 1, PorGrupo)) is { Codigo: 0 } r)
        {
            return AgregarFuerzas(r, barras);
        }

        var total = 0;

        foreach (var b in barras.Values)
        {
            if (Llamar(results, "FrameForce", ("Name", 0, b.Nombre), ("ItemTypeElm", 1, PorObjeto)) is { Codigo: 0 } rb)
            {
                total += AgregarFuerzas(rb, barras);
            }
        }

        if (grupo is not null && total > 0)
        {
            m.Avisos.Add($"FrameForce con el grupo «{grupo}» no respondió: se pidieron barra por barra.");
        }

        return total;
    }

    private static int AgregarFuerzas(RespuestaOapi r, Dictionary<string, BarraDelModelo> barras)
    {
        var obj = Textos(r, "Obj");
        var sta = Numeros(r, "ObjSta");
        var casos = Textos(r, "LoadCase");
        var pasos = Textos(r, "StepType");
        var (p, v2, v3, t, m2, m3) = (Numeros(r, "P"), Numeros(r, "V2"), Numeros(r, "V3"), Numeros(r, "T"), Numeros(r, "M2"), Numeros(r, "M3"));
        var n = 0;

        for (var i = 0; i < obj.Length; i++)
        {
            if (!barras.TryGetValue(obj[i], out var b))
            {
                continue;
            }

            b.Agregar(En(casos, i), new FuerzaEnEstacion(En(sta, i), En(pasos, i), En(p, i), En(v2, i), En(v3, i), En(t, i), En(m2, i), En(m3, i)));
            n++;
        }

        return n;
    }

    private static void FuerzasDePiers(object results, Dictionary<(string Nivel, string Nombre), PierDelModelo> piers, ModeloDeFuerzas m)
    {
        var r = Llamar(results, "PierForce");

        if (r is not { Codigo: 0 })
        {
            m.Avisos.Add("No se pudieron leer las fuerzas de los piers (PierForce).");
            return;
        }

        var pisos = Textos(r, "StoryName");
        var nombres = Textos(r, "PierName");
        var casos = Textos(r, "LoadCase");
        var ubicaciones = Textos(r, "Location");
        var (p, v2, v3, t, m2, m3) = (Numeros(r, "P"), Numeros(r, "V2"), Numeros(r, "V3"), Numeros(r, "T"), Numeros(r, "M2"), Numeros(r, "M3"));

        for (var i = 0; i < nombres.Length; i++)
        {
            if (piers.TryGetValue((En(pisos, i), nombres[i]), out var pier))
            {
                pier.Agregar(En(casos, i), new FuerzaDePier(En(ubicaciones, i), En(p, i), En(v2, i), En(v3, i), En(t, i), En(m2, i), En(m3, i)));
            }
        }
    }

    private static void Reacciones(
        object sap, object results, string? grupo, Dictionary<string, ApoyoDelModelo> apoyos, Dictionary<string, PuntoDelModelo> puntos, ModeloDeFuerzas m)
    {
        // Con el grupo, una llamada; sin él, nudo por nudo (los que no tienen apoyo no dan renglones).
        var respuestas = new List<RespuestaOapi>();

        if (grupo is not null && Llamar(results, "JointReact", ("Name", 0, grupo), ("ItemTypeElm", 1, PorGrupo)) is { Codigo: 0 } todas)
        {
            respuestas.Add(todas);
        }
        else
        {
            foreach (var nudo in puntos.Keys.Where(k => k.Length > 0))
            {
                if (Llamar(results, "JointReact", ("Name", 0, nudo), ("ItemTypeElm", 1, PorObjeto)) is { Codigo: 0 } una)
                {
                    respuestas.Add(una);
                }
            }
        }

        if (respuestas.Count == 0)
        {
            m.Avisos.Add("No se pudieron leer las reacciones de la base (JointReact).");
            return;
        }

        foreach (var r in respuestas)
        {
            AgregarReacciones(sap, r, apoyos, puntos);
        }
    }

    private static void AgregarReacciones(object sap, RespuestaOapi r, Dictionary<string, ApoyoDelModelo> apoyos, Dictionary<string, PuntoDelModelo> puntos)
    {
        var obj = Textos(r, "Obj");
        var casos = Textos(r, "LoadCase");
        var pasos = Textos(r, "StepType");
        var (f1, f2, f3, m1, m2, m3) = (Numeros(r, "F1"), Numeros(r, "F2"), Numeros(r, "F3"), Numeros(r, "M1"), Numeros(r, "M2"), Numeros(r, "M3"));
        var pointObj = Com.TryGet(sap, "PointObj");

        for (var i = 0; i < obj.Length; i++)
        {
            if (!apoyos.TryGetValue(obj[i], out var a))
            {
                if (!puntos.TryGetValue(obj[i], out var pos) && pointObj is not null
                    && Llamar(pointObj, "GetCoordCartesian", ("Name", 0, obj[i])) is { Codigo: 0 } c)
                {
                    pos = new PuntoDelModelo(Numero(c, "X"), Numero(c, "Y"), Numero(c, "Z"));
                }

                a = new ApoyoDelModelo { Nudo = obj[i], Posicion = pos };
                apoyos[obj[i]] = a;
            }

            a.Agregar(En(casos, i), new ReaccionEnApoyo(En(pasos, i), En(f1, i), En(f2, i), En(f3, i), En(m1, i), En(m2, i), En(m3, i)));
        }
    }

    // ------------------------------------------------------------------------------------
    //  Ayudantes del enlace tardío
    // ------------------------------------------------------------------------------------

    private static RespuestaOapi? Llamar(object objetivo, string metodo, params (string Nombre, int Posicion, object? Valor)[] entradas) =>
        Com.CallConNombres(objetivo, metodo, entradas);

    private static object? Valor(RespuestaOapi r, string nombre) => r.Salidas.TryGetValue(nombre, out var v) ? v : null;

    private static string[] Textos(RespuestaOapi r, string nombre) => Com.AsStrings(Valor(r, nombre));

    private static double[] Numeros(RespuestaOapi r, string nombre) => Com.AsDoubles(Valor(r, nombre));

    private static string Texto(RespuestaOapi r, string nombre) => Valor(r, nombre)?.ToString() ?? string.Empty;

    private static double Numero(RespuestaOapi r, string nombre) => Valor(r, nombre) is { } v ? Convert.ToDouble(v, Inv) : 0.0;

    /// <summary>Un arreglo de enteros o de enumeraciones (int[], eCNameType[]…) como enteros.</summary>
    private static int[] Enteros(object? v) => v switch
    {
        int[] e => e,
        System.Array a => a.Cast<object?>().Select(x => x is null ? 0 : Convert.ToInt32(x, Inv)).ToArray(),
        _ => Array.Empty<int>()
    };

    private static bool[] Banderas(RespuestaOapi r, string nombre) => Valor(r, nombre) switch
    {
        bool[] b => b,
        System.Array a => a.Cast<object?>().Select(x => x is bool b && b).ToArray(),
        _ => Array.Empty<bool>()
    };

    private static double En(double[] v, int i) => i < v.Length ? v[i] : 0.0;

    private static string En(string[] v, int i) => i < v.Length ? v[i] ?? string.Empty : string.Empty;

    private static bool EsFallo(Exception ex) =>
        ex is System.Runtime.InteropServices.COMException
            or MissingMemberException
            or System.Reflection.TargetException
            or System.Reflection.TargetInvocationException
            or InvalidCastException
            or ArgumentException
            or FormatException
            or OverflowException
            or EtabsException;
}
