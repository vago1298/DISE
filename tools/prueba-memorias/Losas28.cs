using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Text.RegularExpressions;
using CadLink.Diseno.Concreto.Losas;
using CadLink.Diseno.Graficos;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Proyecto;
using CadLink.Memorias.Salida;

namespace CadLink.Pruebas;

// ============================================================================
//  [44] RONDA 28: LAS LOSAS LEIDAS DE ETABS O SAP2000 EN LA MEMORIA, LAS ESCALERAS Y LOS MOMENTOS DEL MODELO
//
//  Con el modelo de [42] (PISO 1 con 25 tableros de 5 × 4 m, PISO 2 con una losa partida en 4) y, además: dos losas de escalera junto
//  a PISO 1 (una con ESCALERAS en las notas de su propiedad, otra con «escalera» en el nombre) y una losacero en PISO 2; y, para el
//  tablero del centro de PISO 1, los momentos de la combinación CADLINK_LOSAS (como los deja la macro: ejes globales, kgf·m/m).
//    1. Las escaleras no se diseñan, no van en los resultados ni cuentan como vecinos (el borde junto a ellas es discontinuo) y se
//       dice cuántas y por qué; la losacero, que no aplica. Si el usuario escoge a mano el papel de la propiedad, manda lo suyo.
//    2. Los momentos: la comparación tabla 3.4.2.1 | modelo | diseño y el mayor en cada lugar (con más acero donde rige el
//       modelo); sin momentos o con la comparación apagada, solo los coeficientes, y se dice.
//    3. La memoria: la planta de cada piso con todos los tableros (numerada, en el índice), el más crítico de cada piso (uno por
//       piso, sin número ni lugar en el índice, del tamaño de dos por hoja con su pie y su texto, junto con ellos: keepNext), su
//       análisis y el resumen de todos como tablas de Word, sin el aviso de los 12 tipos.
//  Nada depende de la fecha.
// ============================================================================

internal static class PruebaLosas28
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static string _salida = string.Empty;

    private static void Check(string que, bool ok, string detalle = "") => _check("[44] " + que, ok, detalle);

    /// <summary>El tablero del centro de PISO 1 (área 13: de (10, 8) a (15, 12)): su claro corto es el de Y.</summary>
    private const string Centro = "PISO 1/13";

    /// <summary>El modelo de [42] con las escaleras, la losacero y, si se pide, los momentos del modelo en el área 13.</summary>
    internal static LosasDelModelo Modelo(bool conMomentos = true)
    {
        var m = PruebaLosas27.Modelo();
        var areas = m.Areas.ToList();
        // Junto al borde este de PISO 1 (x = 25): el área 27 (y de 0 a 4) y la 28 (y de 4 a 8).
        areas.Add(new AreaLeida("27", "F27", "PISO 1", "LOSA15-E", new[] { 25.0, 28, 28, 25 }, new[] { 0.0, 0, 4, 4 }, new[] { 3.0, 3, 3, 3 }));
        areas.Add(new AreaLeida("28", "F28", "PISO 1", "escalera-1", new[] { 25.0, 28, 28, 25 }, new[] { 4.0, 4, 8, 8 }, new[] { 3.0, 3, 3, 3 }));
        // Una losacero en PISO 2, al este de la losa partida.
        areas.Add(new AreaLeida("29", "F29", "PISO 2", "DECK", new[] { 10.0, 14, 14, 10 }, new[] { 0.0, 0, 4, 4 }, new[] { 6.0, 6, 6, 6 }));
        var momentos = new List<MomentoLeido>();

        if (conMomentos)
        {
            // Una malla de 0.5 m en el área 13: en la franja central un positivo de 3000 kg·m/m en Y (el claro corto), 50 en X; en los bordes
            // un negativo chico (−100), menor que el de la tabla.
            for (var x = 10.0; x <= 15.0 + 1e-9; x += 0.5)
            {
                for (var y = 8.0; y <= 12.0 + 1e-9; y += 0.5)
                {
                    var enCentro = Math.Abs(x - 12.5) <= 1.25 && Math.Abs(y - 10) <= 1.0;
                    var enBorde = x < 10.1 || x > 14.9 || y < 8.1 || y > 11.9;
                    momentos.Add(new MomentoLeido("13", x, y, enBorde ? -100 : 50, enBorde ? -100 : enCentro ? 3000 : 200, 0));
                }
            }
        }

        return new LosasDelModelo
        {
            Programa = m.Programa, Version = m.Version, Archivo = m.Archivo, Leido = m.Leido, Hoja = m.Hoja, Pisos = m.Pisos, Areas = areas,
            Propiedades = m.Propiedades.Concat(new[]
            {
                new PropiedadLeida("LOSA15-E", "losa", 0.15, "C250", 250, Notas: "Losa de las ESCALERAS del núcleo"),
                new PropiedadLeida("escalera-1", "losa", 0.15, "C250", 250),
                new PropiedadLeida("DECK", "losacero", 0.11, "C250", 250),
            }).ToList(),
            Patrones = m.Patrones, Cargas = m.Cargas, Conjuntos = m.Conjuntos,
            Asignados = areas.ToDictionary(a => a.Nombre, a => a.Piso == "PISO 1" ? "ENTREPISO" : "AZOTEA", StringComparer.Ordinal),
            Apoyos = m.Apoyos,
            Momentos = momentos,
            Combinacion = conMomentos ? "CADLINK_LOSAS = 1.3 (Dead + SCM) + 1.5 (CV)" : string.Empty,
            EstadoDeMomentos = conMomentos ? "leidos" : "sin-analisis",
        };
    }

    private static LosasApp Calcular(LosasDelModelo m, AjustesDeLosas? a = null) =>
        LosasEnLaVista.Calcular(m, a ?? new AjustesDeLosas(), false, Array.Empty<SistemaDeCargas>(), LosasEnLaVista.HojaDosDirecciones);

    public static void Todo(string carpetaHojas, string salida, Action<string, bool, string> check)
    {
        _check = check;

        if (Directory.Exists(salida))
        {
            Directory.Delete(salida, true);
        }

        Directory.CreateDirectory(salida);
        _salida = salida;
        var plantilla = Path.Combine(carpetaHojas, "LOSA EN DOS DIRECCIONES - NTC 2023.xlsx");
        var antes = File.ReadAllBytes(plantilla);
        LasEscaleras();
        LosMomentos();
        LaMemoria(carpetaHojas, Path.Combine(salida, "memoria"));
        Check("la plantilla de la losa en dos direcciones no cambió (byte a byte)", File.ReadAllBytes(plantilla).AsSpan().SequenceEqual(antes));
    }

    // ------------------------------------------------------------------------------------ 1. las escaleras

    private static void LasEscaleras()
    {
        Check("«ESCALERA» sin importar mayúsculas ni acentos, en el nombre o en las notas (también ESCALERAS)",
            LosasEnLaVista.EsEscalera("escalera-1", null) && LosasEnLaVista.EsEscalera("L15", "Losa de ESCALERAS") && LosasEnLaVista.EsEscalera("ESCÁLERA", null)
            && !LosasEnLaVista.EsEscalera("LOSA12", "entrepiso") && !LosasEnLaVista.EsEscalera(null, null));
        var app = Calcular(Modelo());
        Check("las dos escaleras y la losacero no se diseñan: siguen los 29 tableros y van 3 losas excluidas con su motivo",
            app.Tableros.Count == 29 && app.Tableros.All(t => t.Planta.Areas.All(a => a is not ("27" or "28" or "29"))) && app.Excluidas.Count == 3
            && app.Excluidas.Single(x => x.Area == "27").Motivo.Contains("notas", StringComparison.Ordinal)
            && app.Excluidas.Single(x => x.Area == "28").Motivo.Contains("nombre", StringComparison.Ordinal)
            && app.Excluidas.Single(x => x.Area == "29").Motivo.StartsWith("losacero", StringComparison.Ordinal),
            string.Join(" | ", app.Excluidas));
        var junto = app.Tableros.Where(t => t.Planta.Piso == "PISO 1" && Math.Abs(t.Planta.X1 - 25) < 1e-9 && t.Planta.Y1 <= 8 + 1e-9).ToList();
        Check("para la continuidad no cuentan: el borde este de los tableros junto a las escaleras es discontinuo y sin vecino",
            junto.Count == 2 && junto.All(t => t.Bordes[LadoEnPlanta.Este] is { Discontinuo: true, Vecino: null }));
        Check("la vista dice cuántas se excluyeron y por qué (y que la losacero no aplica)",
            app.Avisos.Any(a => a.StartsWith("Se excluyeron 1 losa (propiedad «LOSA15-E»: 27) por ESCALERA en las notas", StringComparison.Ordinal))
            && app.Avisos.Any(a => a.Contains("«escalera-1»", StringComparison.Ordinal) && a.Contains("el borde de un tablero junto a ellas cuenta como discontinuo", StringComparison.Ordinal))
            && app.Avisos.Any(a => a.Contains("losacero", StringComparison.Ordinal) && a.Contains("no aplica", StringComparison.Ordinal)),
            string.Join(" | ", app.Avisos));
        Check("la propiedad de la escalera dice en la tabla de propiedades que no se diseña",
            app.Propiedades.Any(p => p.Nombre == "LOSA15-E" && p.Papel == LosasEnLaVista.PapelNinguno && p.Tipo.Contains("ESCALERA: no se diseña", StringComparison.Ordinal)));
        var html = GeneradorApp.Html(AppDeVista(app), "Losa", new[] { LosasEnLaVista.HojaDosDirecciones }, false);
        Check("la planta de la vista las pinta rayadas con su rótulo", Regex.Matches(html, "<rect class=\"fuera\"").Count == 3 && html.Contains(">ESCALERA</text>", StringComparison.Ordinal));

        var a = AjustesDeLosas.Leer("{\"map\":{\"prop:escalera-1\":\"maciza\"}}");
        var conEsa = Calcular(Modelo(), a);
        Check("si el usuario escoge a mano «losa maciza» para esa propiedad, manda lo suyo: 30 tableros y su vecino ya es continuo",
            conEsa.Tableros.Count == 30 && conEsa.Excluidas.Count == 2
            && conEsa.Tableros.Single(t => t.Planta.Piso == "PISO 1" && Math.Abs(t.Planta.X1 - 25) < 1e-9 && Math.Abs(t.Planta.Y0 - 4) < 1e-9).Bordes[LadoEnPlanta.Este].Discontinuo == false);
    }

    private static AppDeHoja AppDeVista(LosasApp app)
    {
        var bloques = new List<BloqueApp>();
        LosasEnLaVista.Poner(bloques, app);
        return new AppDeHoja("losa.xlsx", app.Hoja, bloques);
    }

    // ------------------------------------------------------------------------------------ 2. los momentos

    private static void LosMomentos()
    {
        var con = Calcular(Modelo());
        var sin = Calcular(Modelo(conMomentos: false));
        var t = con.Tableros.Single(x => x.Clave == Centro);
        var t0 = sin.Tableros.Single(x => x.Clave == Centro);
        var c = t.Comparacion;
        var corto = c.First(x => x.Lugar.StartsWith("M+ claro corto", StringComparison.Ordinal));
        var largo = c.First(x => x.Lugar.StartsWith("M+ claro largo", StringComparison.Ordinal));
        Check("la comparación: seis lugares (dos positivos y el negativo de cada borde), en kg·m/m, con la tabla, el modelo y el de diseño",
            c.Count == 6 && c.All(x => x.Modelo is not null) && con.ConMomentosDelModelo, string.Join(" | ", c));
        Check("el positivo corto del modelo (3000 kg·m/m en la franja central) pasa al de la tabla: se diseña con el del modelo",
            Math.Abs(corto.Modelo!.Value - 3000) < 1e-6 && corto.Tabla < 3000 && Math.Abs(corto.Diseno - 3000) < 1e-6 && corto.GobiernaElModelo,
            corto.ToString());
        Check("donde el modelo da menos (el positivo largo, 200, y los negativos, 100), se queda el de la tabla",
            Math.Abs(largo.Diseno - largo.Tabla) < 1e-6 && !largo.GobiernaElModelo && c.Where(x => x.Lugar.StartsWith("M−", StringComparison.Ordinal)).All(x => Math.Abs(x.Diseno - x.Tabla) < 1e-6 && Math.Abs(x.Modelo!.Value - 100) < 1e-6),
            string.Join(" | ", c));
        Check("los de la tabla son los mismos con y sin el modelo (la tabla 3.4.2.1 con la distribución entre vecinos)",
            c.Zip(t0.Comparacion).All(x => Math.Abs(x.First.Tabla - x.Second.Tabla) < 1e-6) && t0.Comparacion.All(x => x.Modelo is null));
        Check("con el momento mayor el lecho inferior corto lleva más acero que sin el modelo",
            t.Maciza!.Resultado.Armado.InferiorCorto.AceroPorMetro > t0.Maciza!.Resultado.Armado.InferiorCorto.AceroPorMetro + 0.5,
            t.Maciza.Resultado.Armado.InferiorCorto.Texto + " vs " + t0.Maciza.Resultado.Armado.InferiorCorto.Texto);
        Check("y el origen de los momentos lo dice (se diseña con el mayor en cada lugar)",
            t.Maciza.Resultado.Momentos.Origen.Contains("se diseña con el mayor", StringComparison.Ordinal) && t.Maciza.Resultado.Avisos.Any(x => x.Contains("positivo corto", StringComparison.Ordinal)));
        Check("un tablero sin momentos del modelo en su rectángulo se queda con la tabla", con.Tableros.Single(x => x.Clave == "PISO 1/1").Maciza!.MomentosDelModelo is null);
        Check("la vista dice con qué combinación se leyeron", con.Avisos.Any(a => a.Contains("CADLINK_LOSAS = 1.3 (Dead + SCM) + 1.5 (CV)", StringComparison.Ordinal)));
        Check("sin momentos (el modelo no estaba analizado): solo los coeficientes, y lo dice", sin.Avisos.Any(a => a.StartsWith("El modelo no está analizado", StringComparison.Ordinal)) && !sin.ConMomentosDelModelo);
        var apagado = Calcular(Modelo(), AjustesDeLosas.Leer("{\"modelo\":false}"));
        Check("con la comparación apagada: solo los coeficientes, y lo dice",
            apagado.Tableros.Single(x => x.Clave == Centro).Maciza!.MomentosDelModelo is null && apagado.Avisos.Any(a => a.Contains("está apagada", StringComparison.Ordinal)));
        var html = GeneradorApp.Html(AppDeVista(con), "Losa", new[] { LosasEnLaVista.HojaDosDirecciones }, false);
        File.WriteAllText(Path.Combine(_salida, "vista.html"), html);
        Check("la vista: al abrir el renglón, la tabla de la comparación; en los parámetros, comparar con el modelo y correr el análisis (por omisión no)",
            html.Contains("<table class=\"ls-comp\">", StringComparison.Ordinal) && html.Contains("data-ls=\"modelo\" checked", StringComparison.Ordinal)
            && html.Contains("data-ls=\"correr\">", StringComparison.Ordinal) && html.Contains("3000 (ETABS)", StringComparison.Ordinal));

        var crit = con.Criticos;
        Check("el más crítico de cada piso: uno por piso, el de mayor D/C",
            crit.Count == 2 && crit.All(x => con.Elegidos.Where(y => y.Planta.Piso == x.Planta.Piso).All(y => Math.Min(y.DemandaCapacidad, 99) <= Math.Min(x.DemandaCapacidad, 99) + 1e-9)),
            string.Join(", ", crit.Select(x => x.Nombre + " " + x.DemandaCapacidad.ToString("0.000", Inv))));
    }

    // ------------------------------------------------------------------------------------ 3. la memoria

    private static void LaMemoria(string carpetaHojas, string carpeta)
    {
        Directory.CreateDirectory(carpeta);
        var p = EditorMemoria.Nueva(new DatosMemoria { Proyecto = "EDIFICIO DE LOSAS" });
        var e = CatalogoMemoria.Buscar("losa-dos-direcciones")!;
        var rel = ExportadorExcel.CopiarPlantilla(Path.Combine(carpetaHojas, e.Archivo), carpeta);
        var ruta = ArchivoMemoria.Absoluta(carpeta, rel);
        var calc = LibroCalculo.Abrir(ruta);
        calc.PonerLosas(Modelo());
        calc.Guardar(ruta);
        var fmt = LibroConFormato.Abrir(ruta);
        EditorMemoria.AgregarHoja(p, e, rel, CatalogoMemoria.HojasPropuestas(e, fmt.Hojas.Select(h => (h.Nombre, h.Oculta)).ToList()), e.Titulo, e.Capitulo);
        var doc = new ArmadorMemoria(carpeta).Armar(p);
        var dibujos = doc.Cuerpo.OfType<BloqueDibujo>().Where(b => b.Figura.Huella.Contains("|planta|", StringComparison.Ordinal) || b.Figura.Huella.Contains("|tablero|", StringComparison.Ordinal)
                                                                   || b.Figura.Huella.Contains("|detalle|", StringComparison.Ordinal) || b.Figura.Huella.Contains("|tabla|", StringComparison.Ordinal)).ToList();
        var plantas = dibujos.Where(x => x.Figura.Huella.Contains("|planta|", StringComparison.Ordinal)).ToList();
        var tableros = dibujos.Where(x => x.Figura.Huella.Contains("|tablero|", StringComparison.Ordinal)).ToList();
        var detalles = dibujos.Where(x => x.Figura.Huella.Contains("|detalle|", StringComparison.Ordinal)).ToList();
        var resumen = dibujos.Where(x => x.Figura.Huella.Contains("|tabla|", StringComparison.Ordinal)).ToList();
        var app = Calcular(Modelo());

        Check("en orden: las dos plantas, el tablero más crítico de cada piso, el análisis de cada uno y el resumen",
            plantas.Count == 2 && tableros.Count == 2 && detalles.Count == 2 && resumen.Count == 1
            && doc.Cuerpo.IndexOf(plantas[1]) < doc.Cuerpo.IndexOf(tableros[0]) && doc.Cuerpo.IndexOf(tableros[1]) < doc.Cuerpo.IndexOf(detalles[0])
            && doc.Cuerpo.IndexOf(detalles[1]) < doc.Cuerpo.IndexOf(resumen[0]),
            string.Join(" | ", dibujos.Select(x => x.Numero + " " + x.Pie)));
        Check("los tableros son los más críticos de cada piso (uno por piso), con su D/C en el pie",
            tableros.Select(x => x.Figura.Huella.Split('|')[^1]).SequenceEqual(app.Criticos.Select(t => t.Clave))
            && tableros.Zip(app.Criticos).All(x => x.First.Pie.StartsWith($"Tablero {x.Second.Nombre}, el más crítico de {x.Second.Planta.Piso} (D/C ", StringComparison.Ordinal)),
            string.Join(" | ", tableros.Select(x => x.Pie)));
        Check("las plantas y el resumen van numerados en el índice; los tableros y su análisis no (sin número)",
            plantas.Concat(resumen).All(x => x.Numero.Length > 0 && doc.Figuras.Contains(x)) && tableros.Concat(detalles).All(x => x.Numero.Length == 0 && !doc.Figuras.Contains(x))
            && !doc.Figuras.Any(f => f.Pie.StartsWith("Tablero ", StringComparison.Ordinal)));
        Check("sin el aviso de los 12 tipos (ya no hay tope)", !doc.Avisos.Any(a => a.Contains("tipos de tablero van dibujados", StringComparison.Ordinal)), string.Join(" | ", doc.Avisos));

        // Las tablas de Word.
        var iRes = doc.Cuerpo.IndexOf(resumen[0]);
        var tablaRes = doc.Cuerpo[iRes + 1] as BloqueTabla;
        Check("el resumen es una tabla de Word (no una imagen) con los 29 tableros, el más crítico de cada piso en negritas, y sus notas debajo",
            resumen[0].Figura.Escenas.Count == 0 && tablaRes is not null && tablaRes.Tabla.Filas.Count == 30
            && tablaRes.Tabla.Filas.Skip(1).Count(f => f.Celdas[0]!.Estilo.Negrita) == 2
            && doc.Cuerpo.Skip(iRes + 2).Take(resumen[0].Figura.Notas.Count).All(b => b is BloqueParrafo)
            && resumen[0].Figura.Notas.Any(n => n.Contains("«LOSA15-E»", StringComparison.Ordinal) && n.Contains("escaleras", StringComparison.Ordinal))
            && resumen[0].Figura.Notas.Any(n => n.StartsWith("Losacero", StringComparison.Ordinal)), $"{tablaRes?.Tabla.Filas.Count}");
        var detCentro = detalles.Select(d => (d, t: doc.Cuerpo[doc.Cuerpo.IndexOf(d) + 1] as BloqueTabla)).ToList();
        string Textos(TablaMemoria t) => string.Join(" | ", t.Filas.SelectMany(f => f.Celdas.OfType<CeldaTabla>().Select(c => c.Texto)));
        Check("el análisis de cada uno es una tabla de Word: sus datos, la comparación (tabla 3.4.2.1 | ETABS | diseño | rige) y sus revisiones",
            detCentro.All(x => x.t is not null && Textos(x.t.Tabla).Contains("Tabla 3.4.2.1 | ETABS", StringComparison.Ordinal) && Textos(x.t.Tabla).Contains("| Diseño | Rige", StringComparison.Ordinal)
                                && Textos(x.t.Tabla).Contains("Revisión (NTC-Concreto 2023)", StringComparison.Ordinal) && Textos(x.t.Tabla).Contains("wu = ", StringComparison.Ordinal)),
            detCentro.Count > 0 && detCentro[0].t is { } t0 ? Textos(t0.Tabla)[..Math.Min(400, Textos(t0.Tabla).Length)] : "-");

        if (app.Criticos.FirstOrDefault(t => t.Clave == Centro) is not null)
        {
            var x = detCentro.First(d => d.d.Figura.Huella.EndsWith(Centro, StringComparison.Ordinal));
            Check("el del centro de PISO 1 dice 3000 kg·m/m de ETABS en el positivo corto y que rige ETABS", Textos(x.t!.Tabla).Contains("3000 | 3000 | ETABS", StringComparison.Ordinal), Textos(x.t.Tabla));
        }

        // Dos por hoja con su pie y su texto.
        var fijo = DosPorHoja.FijoPorFiguraPt;
        var d0 = tableros.Select(x => DibujosDeLaMemoria.Disposicion(x.Figura, DosPorHoja.AnchoUtilPt)).ToList();
        var altos = tableros.Zip(d0).Select(x => x.Second.AltoPt + fijo + (DosPorHoja.Renglones(x.First.Pie) * DosPorHoja.RenglonDelPiePt) + DosPorHoja.AltoDeNotas(x.First.Figura.Notas)).ToList();
        Check("los dos tableros (PISO 1 y PISO 2), cada uno con su pie y su texto, caben en una hoja",
            tableros.All(x => x.Figura.DosPorHoja && x.Figura.Notas.Count >= 1) && altos.Sum() <= ArmadorMemoria.AltoUtilPt - DosPorHoja.HolguraPt + 0.5,
            string.Join(" + ", altos.Select(a => a.ToString("0.0", Inv))) + $" de {ArmadorMemoria.AltoUtilPt}");
        var d1 = plantas.Select(x => DibujosDeLaMemoria.Disposicion(x.Figura, DosPorHoja.AnchoUtilPt)).ToList();
        Check("y las dos plantas, con su pie, también", plantas.Zip(d1).Sum(x => x.Second.AltoPt + fijo + (DosPorHoja.Renglones(x.First.Pie) * DosPorHoja.RenglonDelPiePt)) <= ArmadorMemoria.AltoUtilPt - DosPorHoja.HolguraPt + 0.5);
        var planta = plantas[0].Figura.Escenas[0];
        Check("la planta de PISO 1 lleva los 25 tableros, el más crítico con su marco y las escaleras rayadas con su rótulo, y la leyenda de los dos",
            planta.Primitivas.Count(pr => pr.Capa == "tableros") == 25 && planta.Primitivas.Count(pr => pr.Capa == "critico") == 1
            && planta.Primitivas.OfType<Texto>().Count(x => x.Cadena == "ESCALERA") == 2
            && planta.Primitivas.OfType<Texto>().Any(x => x.Cadena == "Más crítico (detallado)") && planta.Primitivas.OfType<Texto>().Any(x => x.Cadena == "No se diseña"));

        // La vista previa y el Word.
        var html = GeneradorHtml.Escribir(doc, GeneradorWord.AnchoUtilPt(), encabezados: GeneradorWord.Encabezados());
        File.WriteAllText(Path.Combine(carpeta, "memoria.html"), html);
        var h = WebUtility.HtmlDecode(html);
        Check("en la vista previa: los tableros con su pie sin «Fig.» y el índice sin ellos",
            tableros.All(x => h.Contains("<figcaption>" + x.Pie + "</figcaption>", StringComparison.Ordinal)) && !Regex.IsMatch(h, "Fig\\. [0-9.]+ Tablero T-")
            && plantas.All(x => h.Contains("Fig. " + x.Numero + " " + x.Pie, StringComparison.Ordinal)));
        var docx = Path.Combine(carpeta, "memoria.docx");
        GeneradorWord.Escribir(doc, docx);
        string w;

        using (var z = ZipFile.OpenRead(docx))
        {
            w = new StreamReader(z.GetEntry("word/document.xml")!.Open()).ReadToEnd();
        }

        var iIndice = w.IndexOf("TOC \\h \\z \\c \"Fig\"", StringComparison.Ordinal);
        var fin = iIndice < 0 ? -1 : w.IndexOf("fldCharType=\"end\"", iIndice, StringComparison.Ordinal);
        var indice = iIndice < 0 || fin < 0 ? string.Empty : w[iIndice..fin];
        Check("en el Word: el índice de figuras trae las plantas y el resumen y no los tableros",
            indice.Length > 0 && !indice.Contains("Tablero T-", StringComparison.Ordinal) && indice.Contains("Planta de PISO 1", StringComparison.Ordinal)
            && indice.Contains("Resultados del diseño de los tableros", StringComparison.Ordinal), indice.Length.ToString(Inv));
        var pies = tableros.Select(x => Regex.Match(w, "<w:p><w:pPr>(?:<w:pStyle w:val=\"[^\"]+\"/>)?(<w:keepNext/>)?<w:spacing[^>]*/><w:jc w:val=\"center\"/></w:pPr>(?:(?!</w:p>).)*?" + Regex.Escape(x.Pie), RegexOptions.Singleline)).ToList();
        Check("en el Word: el pie de cada tablero sin «Fig.» ni SEQ y pegado a su texto (keepNext), en una tabla de Word el resumen",
            pies.All(m => m.Success && m.Groups[1].Success && !m.Value.Contains("SEQ Fig", StringComparison.Ordinal))
            && Regex.Matches(w, "<w:tbl>").Count >= 3, string.Join(" | ", pies.Select(m => m.Success ? m.Value[..Math.Min(160, m.Value.Length)] : "no")));

        foreach (var x in plantas.Concat(tableros))
        {
            File.WriteAllText(Path.Combine(carpeta, (x.Figura.Huella.Contains("|planta|", StringComparison.Ordinal) ? "planta-" : "tablero-") + x.Figura.Huella.Split('|')[^1].Replace('/', '_').Replace(' ', '_') + ".svg"),
                SvgDeEscena.Escribir(x.Figura.Escenas[0]));
        }
    }

    /// <summary>«dotnet run -- losas28-demo CARPETA»: la memoria y las figuras para mirarlas.</summary>
    public static int Demo(string carpetaHojas, string carpeta)
    {
        Todo(carpetaHojas, carpeta, (q, ok, d) => Console.WriteLine((ok ? "  OK    " : "  FALLA ") + q + (ok || d.Length == 0 ? string.Empty : "  -> " + d)));
        Console.WriteLine(" Salida en " + carpeta);
        return 0;
    }
}
