using System.Security.Cryptography;
using CadLink.Diseno.Concreto.Losas;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Macros;
using ETABSv1;
using Sap = SAP2000v1;

// ============================================================================
//  RONDA 27: «LEER DE ETABS» / «LEER DE SAP2000» DE LA LOSA EN DOS DIRECCIONES Y DE LA NERVADA (CadLinkLosas.bas)
//
//  Con el ETABS y el SAP2000 de prueba:
//    - ETABS: dos pisos; en PISO 1 una cuadrícula de 2 × 2 losas de 6 × 5 m (LOSA13, 13 cm, f'c 250) con el Shell Uniform
//      Load Set ENTREPISO (SCM 150 + CV 190 kg/m²) y, en una, una carga directa de CVMED 80 y otra de «PP» 312 (que no se debe
//      sumar); en PISO 2 una losa de 12 × 10 m dibujada de un trazo sobre dos trabes que la cruzan (se parte en 4), con el
//      conjunto AZOTEA, una losa nervada (NERV30: h 30, firme 6, nervaduras de 15 arriba y 12.5 abajo a cada 62.5) y un muro
//      (no es losa); patrones Dead (peso propio ×1), SCM, CV, CVMED, PP y SX;
//    - lo leído va a la parte de CadLink de la copia (el libro y la plantilla no cambian; el .xlsx sigue sin macros), en m y
//      kgf/m², y ETABS vuelve a sus unidades;
//    - lo que diseña la vista: 8 tableros de losa maciza con sus cargas (los de PISO 1 con CM 150, CV 190 y CV media 80; el peso
//      propio no se suma) y los bordes de la geometría; el suroeste de PISO 1 con los momentos de la hoja LOSA EN DOS DIRECCIONES;
//    - sin GetLoadUniformLoadSet (un ETABS que no lo tiene): las asignaciones por su tabla; una falla de la API en una losa o
//      ETABS cerrado: se dice, sin tronar;
//    - el libro de la nervada: la losa nervada con sus nervaduras;
//    - SAP2000: las losas por su elevación y las cargas por patrón (kip-in).
//  Ronda 28: las escaleras (ESCALERAS en las notas de la propiedad: GetSlab «notes») y la losacero (GetDeck) se leen con lo suyo y no
//  se diseñan; los momentos del modelo: sin análisis no se arma nada (y se dice), con «correr» se corre el análisis; con el modelo
//  analizado la combinación CADLINK_LOSAS (1.3 CM + 1.5 CV máx, o 1.5 / 1.7 en el grupo A) y AreaForceShell en los ejes locales del área
//  (girados 90° en una), que CadLink pasa a los globales; en SAP2000 lo mismo (ejes a 30°, la escalera por sus notas de GetShell_1).
//  Corre con la sección «desplazamientos» (el grupo «conexion modos desplazamientos modo cargas») o sola con «losas».
// ============================================================================

internal static class PruebaLosas
{
    private const string LibroDosDirecciones = "LOSA EN DOS DIRECCIONES - NTC 2023.xlsx";
    private const string LibroNervada = "LOSA NERVADA 2D SIN CAPITEL - NTC 2023.xlsx";

    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    private static string Hash(string ruta) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(ruta)));

    private sealed record Corrida(string Copia, LibroCalculo Calculo, EstadoMacro Estado, string Mensaje, List<string> Mensajes);

    private static Corrida Correr(string plantilla, string salida, string nombre, string macro, string hoja, string? ajustes = null)
    {
        var copia = Path.Combine(salida, nombre);
        File.Copy(plantilla, copia, overwrite: true);

        if (ajustes is not null)
        {
            var previa = LibroCalculo.Abrir(copia);
            previa.Escribir(hoja, LibroCalculo.FilaDeDatos, AjustesDeLosas.Columna, ajustes, out _);
            previa.Guardar(copia);
        }

        var calc = LibroCalculo.Abrir(copia);
        var fmt = LibroConFormato.Abrir(copia);
        var macros = MacrosDelLibro.Leer(copia);
        var host = new Anfitrion();
        var r = macros.Correr(macro, calc, fmt, copia, host, hoja);
        calc.Guardar(copia);
        return new Corrida(copia, LibroCalculo.Abrir(copia), r.Estado, (r.Mensaje ?? string.Empty) + " " + (r.Donde ?? string.Empty), host.Mensajes);
    }

    /// <summary>El modelo de ETABS de la prueba (ver el encabezado), en kgf-cm.</summary>
    private static void ModeloEnEtabs()
    {
        Simulador.Reiniciar();
        ModeloFalsoDeFuerzas.Reiniciar();
        ModeloFalsoDeMuros.Reiniciar();
        ModeloFalsoDeCargas.Reiniciar();
        ModeloFalsoDeLosas.Reiniciar();
        Simulador.Bloqueado = false;
        Simulador.Unidades = eUnits.kgf_cm_C;
        ModeloFalsoDeFuerzas.Pisos.Add(("PISO 1", 300, 300));
        ModeloFalsoDeFuerzas.Pisos.Add(("PISO 2", 600, 300));
        var n = 0;

        string Nudo(double x, double y, double z)
        {
            var ya = ModeloFalsoDeFuerzas.Puntos.FirstOrDefault(p => Math.Abs(p.Value.X - (x * 100)) < 1e-6 && Math.Abs(p.Value.Y - (y * 100)) < 1e-6 && Math.Abs(p.Value.Z - (z * 100)) < 1e-6);

            if (ya.Key is not null)
            {
                return ya.Key;
            }

            var nombre = (++n).ToString(System.Globalization.CultureInfo.InvariantCulture);
            ModeloFalsoDeFuerzas.Puntos[nombre] = (x * 100, y * 100, z * 100);
            return nombre;
        }

        void Losa(string nombre, string piso, string seccion, double z, double x0, double y0, double x1, double y1) =>
            ModeloFalsoDeMuros.Pano(nombre, "F" + nombre, piso, seccion, "None", "None", Nudo(x0, y0, z), Nudo(x1, y0, z), Nudo(x1, y1, z), Nudo(x0, y1, z));

        ModeloFalsoDeMuros.Secciones.Add(new ModeloFalsoDeMuros.SeccionDeArea("LOSA13", false, 13, "C250"));
        ModeloFalsoDeMuros.Secciones.Add(new ModeloFalsoDeMuros.SeccionDeArea("NERV30", false, 30, "C250"));
        ModeloFalsoDeMuros.Secciones.Add(new ModeloFalsoDeMuros.SeccionDeArea("MURO15", true, 15, "C250"));
        ModeloFalsoDeMuros.Materiales.Add(new ModeloFalsoDeMuros.Material("C250", eMatType.Concrete, 250));
        ModeloFalsoDeLosas.Tipos["NERV30"] = eSlabType.Ribbed;
        ModeloFalsoDeLosas.Nervaduras["NERV30"] = (30, 6, 15, 12.5, 62.5, 62.5);

        Losa("1", "PISO 1", "LOSA13", 3, 0, 0, 6, 5);
        Losa("2", "PISO 1", "LOSA13", 3, 6, 0, 12, 5);
        Losa("3", "PISO 1", "LOSA13", 3, 0, 5, 6, 10);
        Losa("4", "PISO 1", "LOSA13", 3, 6, 5, 12, 10);
        Losa("5", "PISO 2", "LOSA13", 6, 0, 0, 12, 10);
        Losa("6", "PISO 2", "NERV30", 6, 12, 0, 20, 8);
        // Un muro de PISO 2 en x = 0 (de y 0 a 10): vertical, no es losa; su cara de arriba es un apoyo.
        ModeloFalsoDeMuros.Pano("7", "W1", "PISO 2", "MURO15", "None", "None", Nudo(0, 0, 3), Nudo(0, 10, 3), Nudo(0, 10, 6), Nudo(0, 0, 6));

        // Las trabes de PISO 2 que cruzan la losa 5: x = 6 y y = 5.
        void Trabe(string nombre, double x1, double y1, double x2, double y2) =>
            ModeloFalsoDeFuerzas.Barras.Add(new ModeloFalsoDeFuerzas.Barra(nombre, nombre, "PISO 2", "T25X50", Nudo(x1, y1, 6), Nudo(x2, y2, 6), x1 * 100, y1 * 100, 600, x2 * 100, y2 * 100, 600));

        Trabe("B1", 6, 0, 6, 10);
        Trabe("B2", 0, 5, 12, 5);

        ModeloFalsoDeFuerzas.Patrones.AddRange(new[]
        {
            ("Dead", eLoadPatternType.Dead), ("SCM", eLoadPatternType.SuperDead), ("CV", eLoadPatternType.Live), ("CVMED", eLoadPatternType.Live),
            ("PP", eLoadPatternType.Dead), ("SX", eLoadPatternType.Quake),
        });
        ModeloFalsoDeFuerzas.PesoPropio["Dead"] = 1;
        ModeloFalsoDeCargas.Activo = true;
        ModeloFalsoDeCargas.LoadSets.AddRange(new[] { ("ENTREPISO", "SCM", 150.0), ("ENTREPISO", "CV", 190.0), ("AZOTEA", "SCM", 250.0), ("AZOTEA", "CV", 100.0) });

        foreach (var a in new[] { "1", "2", "3", "4" })
        {
            ModeloFalsoDeCargas.Asignaciones[a] = "ENTREPISO";
        }

        ModeloFalsoDeCargas.Asignaciones["5"] = "AZOTEA";
        ModeloFalsoDeCargas.Asignaciones["6"] = "AZOTEA";
        ModeloFalsoDeLosas.Cargas.Add(("1", "CVMED", 10, 80));
        ModeloFalsoDeLosas.Cargas.Add(("1", "PP", 10, 312));
        // En la 3, la CV media en el eje Z global (hacia arriba positivo): −80.
        ModeloFalsoDeLosas.Cargas.Add(("3", "CVMED", 6, -80));
    }

    public static void Todo(string hojas, string salida, Action<string, bool, string> comprobar)
    {
        _check = comprobar;
        salida = Path.Combine(salida, "losas");
        Directory.CreateDirectory(salida);
        var plantilla = Path.Combine(hojas, LibroDosDirecciones);
        var plantillaNervada = Path.Combine(hojas, LibroNervada);
        var hash = Hash(plantilla);

        Console.WriteLine("[losas] el módulo de CadLink va en memoria en la losa en dos direcciones y en la nervada, y en ningún otro libro");
        var con = Directory.GetFiles(hojas).Where(f => f.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".xlsm", StringComparison.OrdinalIgnoreCase)).OrderBy(f => f)
            .Where(f => MacrosDelLibro.Leer(f).Modulos.Any(m => m.Nombre == MacrosDeCadLink.ModuloLosas)).Select(Path.GetFileName).ToList();
        Check($"de los libros de Plantillas/Hojas solo la losa en dos direcciones y la nervada traen CadLinkLosas ({string.Join(" · ", con)})",
            con.SequenceEqual(new[] { LibroDosDirecciones, LibroNervada }));
        var macros = MacrosDelLibro.Leer(plantilla);
        Check("CadLink corre las dos macros completas (Revisar no encuentra nada que pida Excel)",
            macros.Revisar(MacrosDeCadLink.LeerLosasEtabs) is null && macros.Revisar(MacrosDeCadLink.LeerLosasSap2000) is null,
            (macros.Revisar(MacrosDeCadLink.LeerLosasEtabs) ?? string.Empty) + " / " + (macros.Revisar(MacrosDeCadLink.LeerLosasSap2000) ?? string.Empty));
        Check("no agregan botones a las hojas (van en la vista)", MacrosDeCadLink.Botones(ProyectoVba.Leer(plantilla), LosasEnLaVista.HojaDosDirecciones, null).Count == 0);

        // ------------------------------------------------------------ ETABS
        Console.WriteLine("[losas] ETABS: 6 losas en dos pisos, Shell Uniform Load Sets, cargas directas, trabes y un muro");
        ModeloEnEtabs();
        var e = Correr(plantilla, salida, "etabs.xlsx", MacrosDeCadLink.LeerLosasEtabs, LosasEnLaVista.HojaDosDirecciones);
        var msg = e.Mensajes.LastOrDefault() ?? string.Empty;
        Check($"la macro terminó y dijo lo que leyó: {msg.Split('\n')[0]}", e.Estado == EstadoMacro.Terminada && e.Mensajes.Count == 1
            && msg.Contains("6 losas en 2 pisos", StringComparison.Ordinal) && msg.Contains("2 conjuntos de cargas (Shell Uniform Load Sets) y 6 losas con su conjunto", StringComparison.Ordinal),
            e.Estado + " " + e.Mensaje + " · " + msg);
        Check("ETABS volvió a sus unidades (kgf-cm)", Simulador.Unidades == eUnits.kgf_cm_C, Simulador.Unidades.ToString());
        var l = e.Calculo.LosasLeidas();
        Check("lo leído quedó en la parte de CadLink de la copia", l is not null && l.Hoja == LosasEnLaVista.HojaDosDirecciones && l.Programa == "ETABS");

        if (l is null)
        {
            return;
        }

        Check("6 áreas de losa (el muro no), con su piso y su etiqueta", l.Areas.Count == 6 && l.Areas.All(a => a.Nombre != "7")
                                                                         && l.Areas.First(a => a.Nombre == "5").Piso == "PISO 2" && l.Areas.First(a => a.Nombre == "1").Etiqueta == "F1");
        Check("en m: la losa 1 va de (0, 0) a (6, 5) a 3 m", l.Areas.First(a => a.Nombre == "1") is { } a1 && a1.Xs.Max() == 6 && a1.Ys.Max() == 5 && a1.Zs.All(z => Math.Abs(z - 3) < 1e-9));
        var losa13 = l.Propiedad("LOSA13");
        var nerv = l.Propiedad("NERV30");
        Check("LOSA13: losa de 0.13 m con f'c = 250 kg/cm² de su material", losa13 is { Tipo: "losa" } && Math.Abs(losa13.Espesor - 0.13) < 1e-9 && Math.Abs(losa13.Fc - 250) < 1e-6,
            losa13?.ToString() ?? "null");
        Check("NERV30: nervada de 0.30 m, firme 0.06, nervaduras de 0.15 y 0.125 a cada 0.625 (GetSlabRibbed)",
            nerv is { Tipo: "nervada" } && Math.Abs(nerv.Peralte - 0.30) < 1e-9 && Math.Abs(nerv.Firme - 0.06) < 1e-9 && Math.Abs(nerv.NervaduraAbajo - 0.125) < 1e-9
            && Math.Abs(nerv.Separacion1 - 0.625) < 1e-9, nerv?.ToString() ?? "null");
        Check("los 6 patrones con su tipo y el peso propio ×1 de Dead", l.Patrones.Count == 6 && l.Patrones.First(p => p.Nombre == "Dead") is { Tipo: 1, PesoPropio: 1 }
                                                                        && l.Patrones.First(p => p.Nombre == "CV").Tipo == 3);
        Check("las cargas directas en kgf/m² hacia abajo (la del eje Z con el signo cambiado)",
            l.Cargas.Count == 3 && l.Cargas.Where(c => c.Patron == "CVMED").All(c => Math.Abs(c.Valor - 80) < 1e-6) && l.Cargas.Any(c => c.Patron == "PP" && Math.Abs(c.Valor - 312) < 1e-6),
            string.Join(", ", l.Cargas));
        Check("los Shell Uniform Load Sets de la tabla (en kgf/m²) y el conjunto de cada losa (GetLoadUniformLoadSet)",
            l.Conjuntos.Count == 4 && l.Conjuntos.Any(c => c is { Conjunto: "ENTREPISO", Patron: "CV" } && Math.Abs(c.Valor - 190) < 1e-6)
            && l.Asignados.Count == 6 && l.Asignados["5"] == "AZOTEA", string.Join(", ", l.Conjuntos) + " · " + string.Join(", ", l.Asignados));
        Check("las dos trabes y la cara de arriba del muro son apoyos a 6 m",
            l.Apoyos.Count(p => Math.Abs(p.Z - 6) < 1e-9) == 3, string.Join(", ", l.Apoyos));
        Check("el libro sigue como estaba: la plantilla no cambió y la copia no tiene macros", Hash(plantilla) == hash && ProyectoVba.Leer(e.Copia).Modulos.Count == 0);

        // ------------------------------------------------------------ lo que diseña la vista
        var app = LosasEnLaVista.Calcular(l, new AjustesDeLosas { Lote = new ParametrosDeLaVista { AnchoDeApoyos = 25 } }, false, Array.Empty<SistemaDeCargas>(), LosasEnLaVista.HojaDosDirecciones);
        Check("8 tableros de losa maciza: 4 de PISO 1 y la de PISO 2 partida en 4 por sus trabes (la nervada no)",
            app.Tableros.Count == 8 && app.Tableros.Count(t => t.Planta.Piso == "PISO 2") == 4 && app.Tableros.All(t => t.Planta.Propiedad == "LOSA13"),
            string.Join(", ", app.Tableros.Select(t => t.Clave)));
        var t1 = app.Tableros.First(t => t.Clave == "PISO 1/1");
        Check("la losa 1: CM 150 y CV máx 190 del conjunto ENTREPISO, CV media 80 directa; el «PP» de 312 no se suma",
            Math.Abs(t1.Cargas.CM - 150) < 1e-6 && Math.Abs(t1.Cargas.CVMax - 190) < 1e-6 && Math.Abs(t1.Cargas.CVMed - 80) < 1e-6
            && t1.Cargas.Detalle.Any(d => d.Contains("no se suma", StringComparison.Ordinal)), string.Join("; ", t1.Cargas.Detalle));
        Check("la losa 3: su CV media de −80 en Z global cuenta como 80 hacia abajo", Math.Abs(app.Tableros.First(t => t.Clave == "PISO 1/3").Cargas.CVMed - 80) < 1e-6);
        Check("sus bordes por la geometría: sur y oeste discontinuos, norte y este continuos",
            t1.Bordes[LadoEnPlanta.Sur].Discontinuo && t1.Bordes[LadoEnPlanta.Oeste].Discontinuo && !t1.Bordes[LadoEnPlanta.Norte].Discontinuo && !t1.Bordes[LadoEnPlanta.Este].Discontinuo);
        var m = t1.Maciza!.Resultado.Momentos;
        Check("y sus momentos son los de la hoja LOSA EN DOS DIRECCIONES (C173: 0.658690 y C175: 1.287233 t-m/m)",
            Math.Abs((m.PositivoCorto / 1e5) - 0.6586895465217392) < 1e-9 && Math.Abs((m.NegativoLargoSuperior / 1e5) - 1.287233317173913) < 1e-9,
            m.PositivoCorto + " " + m.NegativoLargoSuperior);
        var t5 = app.Tableros.First(t => t.Clave.StartsWith("PISO 2/5-", StringComparison.Ordinal));
        Check("en PISO 2: CM 250 y CV 100 del conjunto AZOTEA; el oeste de la losa 5 (sobre el muro) es discontinuo",
            Math.Abs(t5.Cargas.CM - 250) < 1e-6 && Math.Abs(t5.Cargas.CVMax - 100) < 1e-6
            && app.Tableros.Where(t => t.Planta.Piso == "PISO 2" && t.Planta.X0 < 0.01).All(t => t.Bordes[LadoEnPlanta.Oeste].Discontinuo));
        var sistema = new SistemaDeCargas("ENTREPISO", "ANALISIS DE CARGAS.xlsx", 180, 250, 100, 180);
        var conSistema = LosasEnLaVista.Calcular(l, new AjustesDeLosas(), false, new[] { sistema }, LosasEnLaVista.HojaDosDirecciones);
        Check("con un análisis de cargas con el sistema ENTREPISO, el conjunto ENTREPISO lo toma solo (CM 180, CV 250)",
            conSistema.Tableros.First(t => t.Clave == "PISO 1/1").Cargas is { CM: 180, CVMax: 250 } && conSistema.Mapeo.First(x => x.Clave == "set:ENTREPISO").Escogido == "sistema:ENTREPISO");
        var soloPiso = LosasEnLaVista.Calcular(l, new AjustesDeLosas { Seleccion = new SeleccionDeLosas { Modo = "piso", Piso = "PISO 2" } }, false, Array.Empty<SistemaDeCargas>(), LosasEnLaVista.HojaDosDirecciones);
        Check("«los de un piso»: se escogen los 4 de PISO 2", soloPiso.Elegidos.Count() == 4 && soloPiso.Elegidos.All(t => t.Planta.Piso == "PISO 2"));

        // ------------------------------------------------------------ otros ETABS
        Console.WriteLine("[losas] ETABS sin GetLoadUniformLoadSet, con una falla en una losa y cerrado");
        ModeloEnEtabs();
        ModeloFalsoDeLosas.FallarLoadSet = true;
        ModeloFalsoDeCargas.MostrarAsignaciones = true;
        var sin = Correr(plantilla, salida, "etabs-sin-loadset.xlsx", MacrosDeCadLink.LeerLosasEtabs, LosasEnLaVista.HojaDosDirecciones);
        Check("sin GetLoadUniformLoadSet, el conjunto de cada losa sale de la tabla «Area Load Assignments - Uniform Load Sets»",
            sin.Estado == EstadoMacro.Terminada && sin.Calculo.LosasLeidas()?.Asignados.Count == 6 && ModeloFalsoDeLosas.Llamadas.Count(x => x.StartsWith("AreaObj.GetLoadUniformLoadSet", StringComparison.Ordinal)) == 1,
            string.Join(" | ", sin.Mensajes) + " · " + string.Join(", ", ModeloFalsoDeLosas.Llamadas.Take(8)));

        ModeloEnEtabs();
        ModeloFalsoDeLosas.TruenaEn = "2";
        var falla = Correr(plantilla, salida, "etabs-falla.xlsx", MacrosDeCadLink.LeerLosasEtabs, LosasEnLaVista.HojaDosDirecciones);
        Check("una falla de la API en las cargas de una losa no detiene la lectura: las demás se leen",
            falla.Estado == EstadoMacro.Terminada && falla.Calculo.LosasLeidas()?.Areas.Count == 6 && Simulador.Unidades == eUnits.kgf_cm_C, string.Join(" | ", falla.Mensajes));

        ModeloEnEtabs();
        Simulador.Cerrado = true;
        var cerrado = Correr(plantilla, salida, "etabs-cerrado.xlsx", MacrosDeCadLink.LeerLosasEtabs, LosasEnLaVista.HojaDosDirecciones);
        Check("con ETABS cerrado lo dice y no guarda nada", cerrado.Estado == EstadoMacro.Terminada && cerrado.Calculo.LosasLeidas() is null
                                                            && (cerrado.Mensajes.LastOrDefault() ?? string.Empty).StartsWith("No se encontró ETABS abierto", StringComparison.Ordinal),
            string.Join(" | ", cerrado.Mensajes));
        Simulador.Cerrado = false;

        // ------------------------------------------------------------ la nervada
        Console.WriteLine("[losas] el libro de la losa nervada: la losa NERV30");
        ModeloEnEtabs();
        var n = Correr(plantillaNervada, salida, "nervada.xlsx", MacrosDeCadLink.LeerLosasEtabs, LosasEnLaVista.HojaNervada);
        var ln = n.Calculo.LosasLeidas();
        Check("en el libro de la nervada lo leído es de su hoja RESUMEN", n.Estado == EstadoMacro.Terminada && ln?.Hoja == LosasEnLaVista.HojaNervada, string.Join(" | ", n.Mensajes));

        if (ln is not null)
        {
            var an = LosasEnLaVista.Leer(n.Calculo, LosasEnLaVista.HojaNervada)!;
            var tn = an.Tableros.SingleOrDefault();
            Check("un tablero nervado de 8 × 8 m con h 30, firme 6, bw 12.5 (el menor de la nervadura) y s 62.5",
                tn?.DatosNervada is { L1: 8, L2: 8, Peralte: 30, Firme: 6, AnchoNervadura: 12.5, Separacion: 62.5 }, tn?.DatosNervada?.ToString() ?? "ninguno");
            // Solo, con sus cuatro bordes discontinuos, no es un tablero del método directo: las 30 del libro y esa, que no cumple.
            Check("con las cargas de AZOTEA, diseñado con el libro (30 revisiones) y, solo, con la del método directo que no cumple",
                tn is { Cargas.CM: 250, Cargas.CVMax: 100 } && tn.Nervada?.Revisiones.Count == 31 && !tn.Cumple
                && tn.Nervada.Revisiones[^1].Concepto.Contains("método directo", StringComparison.Ordinal), tn?.Nervada?.Revisiones.Count.ToString() ?? "-");
        }

        // ------------------------------------------------------------ SAP2000
        Console.WriteLine("[losas] SAP2000: dos losas a 3 m, cargas por patrón, en kip-in");
        Sap.SimuladorSap.Reiniciar();
        Sap.SimuladorSapDeCargas.Reiniciar();
        Sap.SimuladorSapDeLosas.Reiniciar();
        Sap.SimuladorSap.Abierto = true;
        Sap.SimuladorSap.Unidades = Sap.eUnits.kip_in_F;
        var k = 0;

        foreach (var (x, y) in new[] { (0.0, 0.0), (5.0, 0.0), (10.0, 0.0), (10.0, 4.0), (5.0, 4.0), (0.0, 4.0) })
        {
            Sap.SimuladorSap.Nudos.Add(((++k).ToString(System.Globalization.CultureInfo.InvariantCulture), x, y, 3.0));
        }

        Sap.SimuladorSap.Areas.Add(("L1", new[] { "1", "2", "5", "6" }));
        Sap.SimuladorSap.Areas.Add(("L2", new[] { "2", "3", "4", "5" }));
        Sap.SimuladorSapDeLosas.Propiedades["L1"] = "LOSA12";
        Sap.SimuladorSapDeLosas.Propiedades["L2"] = "LOSA12";
        Sap.SimuladorSapDeLosas.Espesores["LOSA12"] = 0.12;
        Sap.SimuladorSapDeCargas.Patrones.AddRange(new[] { ("DEAD", Sap.eLoadPatternType.Dead, 1.0), ("CM", Sap.eLoadPatternType.SuperDead, 0.0), ("CV", Sap.eLoadPatternType.Live, 0.0) });

        foreach (var a in new[] { "L1", "L2" })
        {
            Sap.SimuladorSapDeLosas.Cargas.Add((a, "CM", 10, 160));
            Sap.SimuladorSapDeLosas.Cargas.Add((a, "CV", 10, 170));
        }

        var s = Correr(plantilla, salida, "sap.xlsx", MacrosDeCadLink.LeerLosasSap2000, LosasEnLaVista.HojaDosDirecciones);
        var ls = s.Calculo.LosasLeidas();
        Check("SAP2000: 2 losas en un «piso» por su elevación (Z = 3.00 m), de 0.12 m, con CM 160 y CV 170 por patrón",
            s.Estado == EstadoMacro.Terminada && ls is { Programa: "SAP2000" } && ls.Areas.Count == 2 && ls.Areas.All(a => a.Piso == "Z = 3.00 m")
            && Math.Abs(ls.Propiedad("LOSA12")!.Espesor - 0.12) < 1e-9 && ls.Cargas.Count == 4 && ls.Cargas.All(c => Math.Abs(c.Valor - (c.Patron == "CM" ? 160 : 170)) < 1e-6),
            string.Join(" | ", s.Mensajes) + " · " + string.Join(", ", ls?.Cargas ?? new()));
        Check("y SAP2000 volvió a sus unidades (kip-in)", Sap.SimuladorSap.Unidades == Sap.eUnits.kip_in_F, Sap.SimuladorSap.Unidades.ToString());

        if (ls is not null)
        {
            var sa = LosasEnLaVista.Calcular(ls, new AjustesDeLosas(), false, Array.Empty<SistemaDeCargas>(), LosasEnLaVista.HojaDosDirecciones);
            Check("las dos losas de SAP2000 se diseñan con su borde común continuo",
                sa.Tableros.Count == 2 && !sa.Tableros[0].Bordes.Values.All(b => b.Discontinuo) && sa.Tableros.All(t => t.Cargas is { CM: 160, CVMax: 170 }));
        }

        Ronda28(plantilla, salida);

        Sap.SimuladorSap.Reiniciar();
        Sap.SimuladorSapDeCargas.Reiniciar();
        Sap.SimuladorSapDeLosas.Reiniciar();
        Sap.ModeloSapDeAcero.Reiniciar();
        ModeloFalsoDeLosas.Reiniciar();
        ModeloFalsoDeCargas.Reiniciar();
        ModeloFalsoDeMuros.Reiniciar();
        ModeloFalsoDeFuerzas.Reiniciar();
        Simulador.Reiniciar();
    }

    /// <summary>El modelo de siempre y, ronda 28: una escalera (LOSA-ESC, «ESCALERAS» en sus notas), una losacero y los campos de momentos.</summary>
    private static void ModeloConMomentos()
    {
        ModeloEnEtabs();
        ModeloFalsoSismico.Reiniciar();
        ModeloFalsoDeMuros.Secciones.Add(new ModeloFalsoDeMuros.SeccionDeArea("LOSA-ESC", false, 15, "C250", "Rampa de ESCALERAS"));
        ModeloFalsoDeMomentos.Decks["DECK6"] = (11, string.Empty);
        var n = ModeloFalsoDeFuerzas.Puntos.Count;

        string Nudo(double x, double y, double z)
        {
            var nombre = "E" + (++n).ToString(System.Globalization.CultureInfo.InvariantCulture);
            ModeloFalsoDeFuerzas.Puntos[nombre] = (x * 100, y * 100, z * 100);
            return nombre;
        }

        // La escalera al este de la losa 2 (x de 12 a 15, y de 0 a 5) y la losacero al este de la 4.
        ModeloFalsoDeMuros.Pano("8", "F8", "PISO 1", "LOSA-ESC", "None", "None", Nudo(12, 0, 3), Nudo(15, 0, 3), Nudo(15, 5, 3), Nudo(12, 5, 3));
        ModeloFalsoDeMuros.Pano("9", "F9", "PISO 1", "DECK6", "None", "None", Nudo(12, 5, 3), Nudo(15, 5, 3), Nudo(15, 10, 3), Nudo(12, 10, 3));
        ModeloFalsoDeCargas.Asignaciones["8"] = "ENTREPISO";

        // Los momentos de la losa 1 (de (0, 0) a (6, 5)): por cada kg/m² de CV un positivo en Y (el claro corto) de campana, máximo 1000
        // kgf·m/m al centro, y un negativo de −400 en X junto a los bordes; «Dead» lo mismo a la mitad. Sus ejes locales giran 90°.
        (double, double, double) Campo(double x, double y, double k)
        {
            var campana = Math.Sin(Math.PI * x / 6) * Math.Sin(Math.PI * y / 5);
            var borde = x < 0.2 || x > 5.8;
            return (borde ? -400 * k : 100 * k, 1000 * k * campana, 30 * k);
        }

        ModeloFalsoDeMomentos.CamposDeMomento[("1", "CV")] = (x, y) => Campo(x, y, 1);
        ModeloFalsoDeMomentos.CamposDeMomento[("1", "Dead")] = (x, y) => Campo(x, y, 0.5);
        ModeloFalsoDeMomentos.Angulos["1"] = 90;
    }

    private static void Ronda28(string plantilla, string salida)
    {
        Console.WriteLine("[losas] ronda 28: escaleras, losacero y los momentos del modelo (CADLINK_LOSAS)");
        var inv = System.Globalization.CultureInfo.InvariantCulture;

        // Sin análisis (el modelo sin bloquear): no se arma la combinación ni se corre nada.
        ModeloConMomentos();
        var sin = Correr(plantilla, salida, "etabs-r28-sin-analisis.xlsx", MacrosDeCadLink.LeerLosasEtabs, LosasEnLaVista.HojaDosDirecciones);
        var ls = sin.Calculo.LosasLeidas();
        var msg = sin.Mensajes.LastOrDefault() ?? string.Empty;
        Check("la escalera se lee con sus notas (GetSlab) y la losacero con GetDeck", ls?.Propiedad("LOSA-ESC") is { Notas: "Rampa de ESCALERAS" } && ls.Propiedad("DECK6") is { Tipo: "losacero" },
            string.Join(", ", ls?.Propiedades ?? new()));
        Check("con el modelo sin analizar no se crea la combinación ni se corre el análisis; lo dice y los momentos van por coeficientes",
            ls is { EstadoDeMomentos: "sin-analisis", Momentos.Count: 0 } && ModeloFalsoSismico.Analisis == 0
            && !ModeloFalsoDeLosas.Llamadas.Any(x => x.StartsWith("RespCombo", StringComparison.Ordinal)) && msg.Contains("El modelo no está analizado", StringComparison.Ordinal), msg);

        if (ls is not null)
        {
            var app = LosasEnLaVista.Calcular(ls, new AjustesDeLosas(), false, Array.Empty<SistemaDeCargas>(), LosasEnLaVista.HojaDosDirecciones);
            Check("la escalera y la losacero no se diseñan (los 8 tableros de siempre) y se dice por qué",
                app.Tableros.Count == 8 && app.Excluidas.Select(x => x.Area).OrderBy(x => x).SequenceEqual(new[] { "8", "9" })
                && app.Avisos.Any(a => a.Contains("ESCALERA en las notas de la propiedad", StringComparison.Ordinal)) && app.Avisos.Any(a => a.Contains("losacero", StringComparison.Ordinal)));
            Check("el borde este de la losa 2 (junto a la escalera) es discontinuo", app.Tableros.First(t => t.Clave == "PISO 1/2").Bordes[LadoEnPlanta.Este].Discontinuo);
        }

        // Con el modelo analizado: la combinación y los momentos.
        ModeloConMomentos();
        Simulador.Bloqueado = true;
        var con = Correr(plantilla, salida, "etabs-r28.xlsx", MacrosDeCadLink.LeerLosasEtabs, LosasEnLaVista.HojaDosDirecciones);
        var lc = con.Calculo.LosasLeidas();
        var combo = ModeloFalsoDeFuerzas.Combinaciones.FirstOrDefault(c => c.Nombre == LosasVba.NombreDeLaCombinacion);
        string Terminos(List<(eCNameType Tipo, string Nombre, double Factor)>? t) => t is null ? "-" : string.Join(" + ", t.OrderBy(x => x.Nombre, StringComparer.Ordinal).Select(x => x.Factor.ToString("0.0#", inv) + " " + x.Nombre));
        Check("con el modelo analizado: CADLINK_LOSAS = 1.3 (Dead, SCM y PP) + 1.5 CV, casos del mismo nombre, lineal (grupo B)",
            combo.Nombre is not null && combo.Tipo == 0 && Terminos(combo.Terminos) == "1.5 CV + 1.3 Dead + 1.3 PP + 1.3 SCM" && combo.Terminos.All(t => t.Tipo == eCNameType.LoadCase),
            Terminos(combo.Terminos));
        Check("sin correr el análisis (el modelo ya tenía resultados) y con solo CADLINK_LOSAS para la salida",
            ModeloFalsoSismico.Analisis == 0 && ModeloFalsoDeFuerzas.Seleccionados.SetEquals(new[] { LosasVba.NombreDeLaCombinacion }));
        Check("los momentos de las losas que se diseñan (la escalera y la losacero no), en m y kgf·m/m, con la combinación",
            lc is { EstadoDeMomentos: "leidos" } && lc.Momentos.Count > 0 && lc.Momentos.All(m => m.Area is not ("8" or "9"))
            && lc.Combinacion == "CADLINK_LOSAS = 1.3 (Dead + SCM + PP) + 1.5 (CV)" && !ModeloFalsoDeLosas.Llamadas.Contains("Results.AreaForceShell(8)"),
            lc is null ? "-" : lc.EstadoDeMomentos + " " + lc.Momentos.Count + " " + lc.Combinacion);

        if (lc is not null)
        {
            // Al centro de la losa 1: Myy = (1.5 + 1.3 × 0.5) × 1000 = 2150 kgf·m/m; en el borde oeste Mxx = −(1.5 + 0.65) × 400 = −860.
            var centro = lc.Momentos.Where(m => m.Area == "1").MaxBy(m => m.Myy)!;
            var oeste = lc.Momentos.Where(m => m.Area == "1" && m.X < 0.01).MinBy(m => m.Mxx)!;
            Check("con los ejes locales de la losa 1 girados 90°, CadLink los regresa a los globales: Myy = 2150 al centro y Mxx = −860 en el borde oeste",
                Math.Abs(centro.Myy - 2150) < 0.5 && Math.Abs(centro.X - 3) < 0.01 && Math.Abs(centro.Y - 2.5) < 0.01 && Math.Abs(oeste.Mxx + 860) < 0.5 && Math.Abs(centro.Mxy - 64.5) < 0.5,
                centro + " · " + oeste);
            var app = LosasEnLaVista.Calcular(lc, new AjustesDeLosas { Lote = new ParametrosDeLaVista { AnchoDeApoyos = 25 } }, false, Array.Empty<SistemaDeCargas>(), LosasEnLaVista.HojaDosDirecciones);
            var t1 = app.Tableros.First(t => t.Clave == "PISO 1/1");
            var corto = t1.Comparacion.First(c => c.Lugar.StartsWith("M+ claro corto", StringComparison.Ordinal));
            var oesteC = t1.Comparacion.First(c => c.Lugar.StartsWith("M− borde oeste", StringComparison.Ordinal));
            Check("la losa 1 compara sus momentos con ETABS y se diseña con el mayor (el positivo corto de ETABS, 2150, pasa al de la tabla)",
                corto.Modelo is double mc && Math.Abs(mc - 2150) < 0.5 && corto.Diseno >= corto.Tabla && Math.Abs(corto.Diseno - Math.Max(corto.Tabla, 2150)) < 0.5
                && oesteC.Modelo is double mo && Math.Abs(mo - 860) < 0.5 && Math.Abs(oesteC.Diseno - Math.Max(oesteC.Tabla, 860)) < 0.5,
                string.Join(" | ", t1.Comparacion));
        }

        // El grupo A: 1.5 / 1.7.
        ModeloConMomentos();
        Simulador.Bloqueado = true;
        Correr(plantilla, salida, "etabs-r28-grupo-a.xlsx", MacrosDeCadLink.LeerLosasEtabs, LosasEnLaVista.HojaDosDirecciones, "{\"g\":{\"grupo\":\"A\"}}");
        var comboA = ModeloFalsoDeFuerzas.Combinaciones.FirstOrDefault(c => c.Nombre == LosasVba.NombreDeLaCombinacion);
        Check("en el grupo A: CADLINK_LOSAS = 1.5 CM + 1.7 CV máx", Terminos(comboA.Terminos) == "1.7 CV + 1.5 Dead + 1.5 PP + 1.5 SCM", Terminos(comboA.Terminos));

        // Con la CV media como CV máx (el mapeo de la vista): entra a la combinación.
        ModeloConMomentos();
        Simulador.Bloqueado = true;
        Correr(plantilla, salida, "etabs-r28-mapeo.xlsx", MacrosDeCadLink.LeerLosasEtabs, LosasEnLaVista.HojaDosDirecciones, "{\"map\":{\"patron:CVMED\":\"CVMAX\",\"patron:PP\":\"NO\"}}");
        var comboM = ModeloFalsoDeFuerzas.Combinaciones.FirstOrDefault(c => c.Nombre == LosasVba.NombreDeLaCombinacion);
        Check("la combinación sigue lo que es CM y CV máx en la vista (CVMED como CV máx, PP fuera)", Terminos(comboM.Terminos) == "1.5 CV + 1.5 CVMED + 1.3 Dead + 1.3 SCM", Terminos(comboM.Terminos));

        // «Correr el análisis»: con el modelo sin analizar, la macro lo corre.
        ModeloConMomentos();
        var corre = Correr(plantilla, salida, "etabs-r28-correr.xlsx", MacrosDeCadLink.LeerLosasEtabs, LosasEnLaVista.HojaDosDirecciones, "{\"correr\":true}");
        Check("con «Correr el análisis» prendido y el modelo sin analizar: arma la combinación, corre el análisis una vez y lee los momentos",
            ModeloFalsoSismico.Analisis == 1 && corre.Calculo.LosasLeidas() is { EstadoDeMomentos: "leidos", Momentos.Count: > 0 }
            && ModeloFalsoDeLosas.Llamadas.FindIndex(x => x.StartsWith("RespCombo.Add", StringComparison.Ordinal)) >= 0, string.Join(" | ", corre.Mensajes));

        // Apagado: ni combinación ni resultados.
        ModeloConMomentos();
        Simulador.Bloqueado = true;
        var apagado = Correr(plantilla, salida, "etabs-r28-apagado.xlsx", MacrosDeCadLink.LeerLosasEtabs, LosasEnLaVista.HojaDosDirecciones, "{\"modelo\":false}");
        Check("con la comparación apagada no toca el modelo", apagado.Calculo.LosasLeidas() is { EstadoDeMomentos: "apagado", Momentos.Count: 0 }
                                                                && !ModeloFalsoDeLosas.Llamadas.Any(x => x.StartsWith("RespCombo", StringComparison.Ordinal)));
        Check("ETABS volvió a sus unidades (kgf-cm)", Simulador.Unidades == eUnits.kgf_cm_C, Simulador.Unidades.ToString());

        // SAP2000: dos losas con sus momentos (ejes a 30°) y una escalera por sus notas.
        Sap.SimuladorSap.Reiniciar();
        Sap.SimuladorSapDeCargas.Reiniciar();
        Sap.SimuladorSapDeLosas.Reiniciar();
        Sap.ModeloSapDeAcero.Reiniciar();
        Sap.SimuladorSap.Abierto = true;
        Sap.SimuladorSap.Unidades = Sap.eUnits.kip_in_F;
        var k = 0;

        foreach (var (x, y) in new[] { (0.0, 0.0), (5.0, 0.0), (10.0, 0.0), (10.0, 4.0), (5.0, 4.0), (0.0, 4.0), (13.0, 0.0), (13.0, 4.0) })
        {
            Sap.SimuladorSap.Nudos.Add(((++k).ToString(inv), x, y, 3.0));
        }

        Sap.SimuladorSap.Areas.Add(("L1", new[] { "1", "2", "5", "6" }));
        Sap.SimuladorSap.Areas.Add(("L2", new[] { "2", "3", "4", "5" }));
        Sap.SimuladorSap.Areas.Add(("L3", new[] { "3", "7", "8", "4" }));
        Sap.SimuladorSapDeLosas.Propiedades["L1"] = "LOSA12";
        Sap.SimuladorSapDeLosas.Propiedades["L2"] = "LOSA12";
        Sap.SimuladorSapDeLosas.Propiedades["L3"] = "LESC";
        Sap.SimuladorSapDeLosas.Espesores["LOSA12"] = 0.12;
        Sap.SimuladorSapDeLosas.Espesores["LESC"] = 0.15;
        Sap.SimuladorSapDeLosas.Notas["LESC"] = "escalera de servicio";
        Sap.SimuladorSapDeCargas.Patrones.AddRange(new[] { ("DEAD", Sap.eLoadPatternType.Dead, 1.0), ("CM", Sap.eLoadPatternType.SuperDead, 0.0), ("CV", Sap.eLoadPatternType.Live, 0.0) });

        foreach (var a in new[] { "L1", "L2", "L3" })
        {
            Sap.SimuladorSapDeLosas.Cargas.Add((a, "CM", 10, 160));
            Sap.SimuladorSapDeLosas.Cargas.Add((a, "CV", 10, 170));
        }

        // En L1 (de (0, 0) a (5, 4)), por cada kg/m² de CV, Myy = 800 de campana; ejes locales a 30°.
        Sap.SimuladorSapDeLosas.CamposDeMomento[("L1", "CV")] = (x, y) => (50, 800 * Math.Sin(Math.PI * x / 5) * Math.Sin(Math.PI * y / 4), 0);
        Sap.SimuladorSapDeLosas.Angulos["L1"] = 30;
        var s = Correr(plantilla, salida, "sap-r28.xlsx", MacrosDeCadLink.LeerLosasSap2000, LosasEnLaVista.HojaDosDirecciones);
        var lsap = s.Calculo.LosasLeidas();
        var cs = Sap.SimuladorSapDeCargas.Combinaciones.TryGetValue(LosasVba.NombreDeLaCombinacion, out var csap)
            ? csap.Terminos.Select(t => ((eCNameType)(int)t.Tipo, t.Nombre, t.Factor)).ToList()
            : null;
        Check("SAP2000 (ya analizado): CADLINK_LOSAS = 1.3 (DEAD y CM) + 1.5 CV y sin correr el análisis", Terminos(cs) == "1.3 CM + 1.5 CV + 1.3 DEAD" && Sap.SimuladorSapDeLosas.Analisis == 0, Terminos(cs));
        var centroSap = lsap?.Momentos.Where(m => m.Area == "L1").MaxBy(m => m.Myy);
        Check("SAP2000: los momentos de L1 de sus ejes a 30° a los globales (Myy = 1.5 × 800 = 1200 al centro, Mxx = 75) y la escalera sin leer",
            centroSap is not null && Math.Abs(centroSap.Myy - 1200) < 0.5 && Math.Abs(centroSap.Mxx - 75) < 0.5 && lsap!.Momentos.All(m => m.Area != "L3")
            && lsap.Propiedad("LESC") is { Notas: "escalera de servicio" }, centroSap?.ToString() ?? string.Join(" | ", s.Mensajes));

        if (lsap is not null)
        {
            var sa = LosasEnLaVista.Calcular(lsap, new AjustesDeLosas(), false, Array.Empty<SistemaDeCargas>(), LosasEnLaVista.HojaDosDirecciones);
            Check("SAP2000: la escalera L3 no se diseña y la L1 compara sus momentos con los de SAP2000",
                sa.Tableros.Count == 2 && sa.Excluidas.Single().Area == "L3" && sa.Tableros.First(t => t.Planta.Areas.Contains("L1")).Comparacion.Any(c => c.Modelo is > 1199));
        }

        Check("y SAP2000 volvió a sus unidades (kip-in)", Sap.SimuladorSap.Unidades == Sap.eUnits.kip_in_F, Sap.SimuladorSap.Unidades.ToString());
    }
}
