using System.Globalization;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.Json;
using CadLink.Memorias.Calculo;

namespace CadLink.Memorias.Salida;

// ============================================================================
//  EL RECUADRO DEL ANALISIS SISMICO EN LA VISTA DE LA HOJA DE ESPECTRO (Calculo/SismoDeHoja)
//
//  Va al principio del apartado de la zona sismica (sin titulo: el de la hoja, «VALORES QUE MODIFICAN EL ESPECTRO», ya no
//  sale) y trae, en este orden:
//
//    - el mapa de Mexico con las zonas A, B, C y D (Sismo/mapa-zonas-sismicas.json: los estados de Natural
//      Earth y las zonas digitalizadas de la figura 1.2 del MDOC CFE 2015), la de la hoja resaltada; con el
//      raton encima dice el estado y la zona; pulsar una zona (en el mapa o en la leyenda) la escribe en la
//      celda de la zona con {f, c, v}, como escribir la celda; rueda, arrastre, doble clic y + − para
//      acercar y mover. Las zonas son aproximadas y el mapa lo dice: la que vale es la de la hoja;
//    - la ficha del sitio: la zona, la a0r de PRODISIS, la zona que le toca a la a0r por la tabla 1.3 (si no
//      es la de la hoja, se dice y se puede usar con un boton) y el terreno. Los demas parametros de la hoja
//      (a0, c, Q, Ro, ρ, α, los coeficientes...) ya no van aqui: desde la ronda 10 salen abajo, en la hoja,
//      cada uno en su renglon y en su apartado (Calculo/FormularioDeEspectro), con su nota y su «¿de donde
//      sale?»; repetirlos en la ficha era tener dos veces lo mismo. Siguen en el estado (E.p) para la grafica;
//    - en ER, la respuesta en roca (RespuestaEnRocaDeHoja): la longitud y la latitud del sitio (se marcan en el mapa
//      al escribirlas, y debajo del mapa sale «El sitio: <estado>, zona <z>» con la zona de la a0r) y, con PRODISIS
//      incluido (RespuestaEnRocaDeHoja.ConProdisisIncluido), «Calcular con PRODISIS»: manda un solo dato de CadLink
//      ({f: 0, c: 8, v: "longitud;latitud"}) y CadLink escribe a0r, c, Tr, v y d. Las cajas de a0r, c, Tr, v y d
//      tambien se escriben a mano. «Calcular con PRODISIS» escribe tambien la zona de la a0r (tabla 1.3); FRes y FSit van
//      siempre como PRODISIS (ya no hay control «como PRODISIS / como la tabla de la hoja»);
//    - la grafica del espectro con los valores de la tabla de la hoja: Sa, servicio, ax y ay contra T, con
//      Ta, Tb y Tc y los periodos del modelo (Te0X y Te0Y) sobre su curva; el cursor da T y las ordenadas. Desde la ronda 18
//      va fuera del recuadro (Grafica), justo abajo de los coeficientes para el analisis estatico (FormularioDeEspectro).
//
//  Los pasos del analisis (1 Tipo de estructura · 2 Espectro · ... · 7 Segundo orden, con las hojas de cada uno) ya no van
//  (ronda 18: «todos esos titulos quitalos de las vistas porque en la parte izquierda ya hay un menu en donde uno se puede
//  desplazar»). SismoApp.Pasos se sigue leyendo; la pagina no los recibe.
//
//  El cortante basal (V0 contra sus minimos) ya no va aqui: lo pidio el usuario en la ronda 15 («elimina esa parte
//  de cortante basal en la pestaña de la creacion del espectro porque ahi aun no se necesita»); esta en las hojas
//  CORTANTE BASAL X y Y, que no cambian.
//
//  Todo con los valores de la hoja. La pagina recibe el estado completo en window.__sismo y, cuando cambia,
//  en cadlink({sismo: ...}) (GeneradorApp.Valores); el script de este archivo envuelve window.cadlink como
//  los de los otros recuadros y vuelve a pintar lo que cambio.
//
//  Escrito desde cero para CadLink.
// ============================================================================

public static class SismoHtml
{
    /// <summary>El id del recuadro en la pagina y la clave de su estado en cadlink({...}).</summary>
    public const string Id = "sismo";

    public const string Clave = "sismo";

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static string H(string? s) => WebUtility.HtmlEncode(s ?? string.Empty);

    private static readonly Lazy<string> MapaGuardado = new(() =>
    {
        using var s = typeof(SismoHtml).Assembly.GetManifestResourceStream("CadLink.Memorias.Sismo.mapa-zonas-sismicas.json")
                      ?? throw new InvalidOperationException("Falta el recurso del mapa de las zonas sísmicas.");
        using var r = new StreamReader(s, Encoding.UTF8);
        return r.ReadToEnd();
    });

    /// <summary>El mapa (JSON): los estados con sus zonas, las regiones «zona ≥ B», «≥ C», «≥ D» y lo que cubre la figura.</summary>
    public static string Mapa => MapaGuardado.Value;

    /// <summary>
    /// Los colores de las zonas y de las curvas en el tema de la pagina. Los de las zonas siguen los de la figura 1.2 (A verde, B
    /// amarillo, C naranja, D rojo); los tenues, para las zonas que no son la de la hoja, son el color a la mitad con el fondo.
    /// </summary>
    public static IReadOnlyDictionary<string, string> Colores(bool oscuro) => oscuro
        ? new Dictionary<string, string>
        {
            ["A"] = "#6f9f3c", ["B"] = "#b9a134", ["C"] = "#c27432", ["D"] = "#b8463b",
            ["At"] = "#425c2d", ["Bt"] = "#675d29", ["Ct"] = "#6b4629", ["Dt"] = "#662f2c",
            ["sin"] = "#2c333c", ["borde"] = "#7d8794", ["sel"] = "#e3e7ec", ["punto"] = "#ffffff",
            ["sa"] = "#4cc068", ["sv"] = "#98a2ae", ["ax"] = "#5b86c4", ["ay"] = "#38bdf8", ["per"] = "#f87171", ["t"] = "#6b7686",
        }
        : new Dictionary<string, string>
        {
            ["A"] = "#9ccc5a", ["B"] = "#f2cf3f", ["C"] = "#f2994a", ["D"] = "#e0533f",
            ["At"] = "#dcebc6", ["Bt"] = "#f8eebb", ["Ct"] = "#f8d6b8", ["Dt"] = "#f3bfb6",
            ["sin"] = "#e5e7eb", ["borde"] = "#4b5563", ["sel"] = "#1c3557", ["punto"] = "#1f2328",
            ["sa"] = "#2e9d4a", ["sv"] = "#6b7280", ["ax"] = "#1c3557", ["ay"] = "#0f9ed5", ["per"] = "#dc2626", ["t"] = "#9aa1ab",
        };

    /// <summary>Lo que no cambia con los datos: el recuadro con sus lugares (los llena el script).</summary>
    public static string Bloque(SismoApp s)
    {
        var sb = new StringBuilder(4096);
        sb.Append("<div class=\"sismo\" id=\"").Append(Id).Append("\">");
        // Ronda 19: hasta arriba, el espectro que va a ETABS y a la revision del cortante basal (ER o EPR: 'CORTANTE BASAL X'!M8). Lo
        // pinta el script con E.ec (EspectroDelCortante).
        if (s.Espectro is not null)
        {
            sb.Append("<div class=\"sz-espectro\" id=\"sz-espectro\"></div>");
        }

        // El mapa se ve (el usuario: «el mapa de México sí debe estar»), y el sitio de «Respuesta en roca» se marca en el.
        var conProdisis = s.RespuestaEnRoca is { ConProdisis: true };
        sb.Append("<div class=\"sz-fila\"><div class=\"sz-mapa-caja\">")
          .Append("<div class=\"sz-titulo\">Regionalización sísmica de la República Mexicana (MDOC CFE 2015, figura 1.2)</div>")
          .Append("<div class=\"sz-mapa\" id=\"sz-mapa\"><div class=\"sz-lienzo\" id=\"sz-lienzo\"></div>")
          .Append("<div class=\"sz-zoom\"><button type=\"button\" data-zoom=\"mas\" title=\"Acercar (también con la rueda)\">+</button>")
          .Append("<button type=\"button\" data-zoom=\"menos\" title=\"Alejar\">−</button>")
          .Append("<button type=\"button\" data-zoom=\"todo\" title=\"Todo el país (también con doble clic)\">País</button></div>")
          .Append("<div class=\"sz-globo\" id=\"sz-globo\" hidden></div></div>")
          .Append("<div class=\"sz-leyenda\" id=\"sz-leyenda\"></div>")
          .Append("<div class=\"sz-sitio\" id=\"sz-sitio-txt\"></div>")
          .Append("<p class=\"sz-aviso-mapa\">Zonas aproximadas, de referencia: la zona que vale es la que se escribe en la hoja ")
          .Append("(tabla 1.3 del MDOC con la a0r de PRODISIS del sitio).</p>")
          .Append("<p class=\"sz-fuente\">Estados: Natural Earth (dominio público). Zonas: digitalizadas de la figura 1.2 del MDOC CFE 2015. ")
          .Append(conProdisis
              ? "La longitud y la latitud del sitio que escribas abajo, en «Respuesta en roca», se marcan en el mapa; pulsar un punto del mapa las toma. Al calcular con PRODISIS la zona se pone sola (tabla 1.3 con su a0r); se puede cambiar en la leyenda. Arrastra para mover, rueda para acercar.</p>"
              : "Pulsa una zona para escribirla en la hoja (la a0r no cambia: es la de PRODISIS, abajo en «Respuesta en roca»). La longitud y la latitud del sitio que escribas abajo se marcan en el mapa. Arrastra para mover, rueda para acercar.</p>")
          .Append("</div><div class=\"sz-ficha\"><div id=\"sz-ficha\"></div>")
          // El cuadro «Respuesta en roca» como el de PRODISIS (lo llena el script con E.pr): junto al mapa, con el Tr del EPR.
          .Append(conProdisis ? "<div class=\"sz-rr\" id=\"sz-rr\"></div>" : string.Empty)
          .Append("</div></div>");

        // La respuesta en roca de PRODISIS (la calcula CadLink con PRODISIS o la captura el usuario) y FRes y FSit como PRODISIS
        // (RespuestaEnRocaDeHoja).
        if (s.RespuestaEnRoca is not null)
        {
            sb.Append("<div class=\"sz-pr\" id=\"sz-prodisis\"></div>");
        }

        if (!s.GraficaAparte)
        {
            sb.Append(Grafica(false));
        }

        sb.Append("</div>");
        return sb.ToString();
    }

    /// <summary>
    /// La grafica del espectro y las notas del recuadro (las llena el mismo script). «aparte»: va fuera del recuadro, abajo de los
    /// coeficientes para el analisis estatico (GraficaDelSismoApp), con los colores del recuadro.
    /// </summary>
    public static string Grafica(bool aparte) =>
        (aparte ? "<div class=\"sismo sz-aparte\">" : string.Empty)
        + "<div class=\"sz-grafica\" id=\"sz-grafica\"></div><div class=\"sz-notas\" id=\"sz-notas\"></div>"
        + (aparte ? "</div>" : string.Empty);

    /// <summary>Los datos de la pagina: window.__sismo = {e: estado, m: mapa, c: colores}.</summary>
    public static string Datos(AppDeHoja app, SismoApp s, bool oscuro) =>
        "{\"e\":" + Estado(app, s) + ",\"m\":" + Mapa + ",\"c\":" + JsonSerializer.Serialize(Colores(oscuro))
        // Los estados y municipios de PRODISIS (para escoger el sitio por municipio), solo con «Calcular con PRODISIS».
        + (s.RespuestaEnRoca is { ConProdisis: true } ? ",\"mu\":" + Sismo.Municipios.Json : string.Empty) + "}";

    /// <summary>
    /// El estado del recuadro (lo que cambia con los datos), en JSON: la zona, el terreno, la a0r, los
    /// parametros, la curva, los periodos, la respuesta en roca y las notas.
    /// </summary>
    public static string Estado(AppDeHoja app, SismoApp s)
    {
        var enLaApp = new HashSet<(int, int)>(app.Celdas.Select(c => (c.Fila, c.Columna)));
        string? IdEnLaApp(string hoja, int f, int c) =>
            hoja == app.Hoja && enLaApp.Contains((f, c)) ? "v" + f.ToString(Inv) + "_" + c.ToString(Inv) : null;
        string Celda(string hoja, int f, int c) => hoja + "!" + Excel.LibroConFormato.NombreColumna(c) + f.ToString(Inv);

        var curva = s.Curva;
        double?[] Serie(string k) => curva.Series.TryGetValue(k, out var l) ? l.Select(x => x is { } d ? (double?)Redondo(d) : null).ToArray() : Array.Empty<double?>();

        var e = new Dictionary<string, object?>
        {
            ["h"] = s.Hoja,
            ["z"] = s.Zona,
            ["ze"] = s.ZonaEditable,
            ["zh"] = s.HojaDeLaZona,
            ["zf"] = s.Fila,
            ["zc"] = s.Columna,
            ["zo"] = s.OpcionesDeZona,
            ["zt"] = s.ZonaPorA0r,
            ["t"] = s.Terreno,
            ["te"] = s.TerrenoEditable,
            ["tf"] = s.FilaTerreno,
            ["tc"] = s.ColumnaTerreno,
            ["to"] = s.OpcionesDeTerreno,
            ["a0r"] = s.A0r is { } a ? Redondo(a) : null,
            ["af"] = s.FilaA0r,
            ["ac"] = s.ColumnaA0r,
            ["acel"] = s.FilaA0r is { } fa && s.ColumnaA0r is { } ca ? Celda(s.Hoja, fa, ca) : null,
            ["p"] = s.Parametros.Select(p => new Dictionary<string, object?>
            {
                ["k"] = p.Clave, ["n"] = p.Nombre, ["t"] = p.Texto, ["u"] = p.Unidad, ["v"] = p.Valor is { } v ? Redondo(v) : null,
                ["d"] = p.DeDonde, ["c"] = Celda(p.Hoja, p.Fila, p.Columna), ["id"] = IdEnLaApp(p.Hoja, p.Fila, p.Columna),
            }).ToList(),
            ["cu"] = new Dictionary<string, object?>
            {
                ["f"] = curva.PrimeraFila,
                ["T"] = curva.T.Select(Redondo).ToArray(),
                ["sa"] = Serie("sa (g)"),
                ["sv"] = Serie("sa servicio (g)"),
                ["ax"] = Serie("ax (g)"),
                ["ay"] = Serie("ay (g)"),
                ["qx"] = Serie("q' x"),
                ["qy"] = Serie("q' y"),
                ["r"] = Serie("r"),
            },
            ["pe"] = s.Periodos.Select(p => new Dictionary<string, object?>
            {
                ["n"] = p.Nombre, ["d"] = p.Direccion, ["v"] = Redondo(p.Valor), ["h"] = p.Hoja, ["c"] = Celda(p.Hoja, p.Fila, p.Columna),
            }).ToList(),
            ["no"] = s.Notas,
            ["pr"] = s.RespuestaEnRoca is { } pr ? EstadoDeRespuestaEnRoca(pr) : null,
            // El boton de arriba: lo que tiene la celda, la celda y el dato del renglon 0 que la escribe (EspectroDelCortante).
            ["ec"] = s.Espectro is { } ec ? new Dictionary<string, object?>
            {
                ["v"] = ec.Actual, ["cel"] = ec.Nombre, ["f"] = LibroCalculo.FilaDeDatos,
                ["c"] = DatosDeHoja.Todos.First(d => d.Nombre == EspectroDelCortante.Dato).Columna, ["o"] = EspectroDelCortante.Opciones,
            } : null,
        };
        return JsonSerializer.Serialize(e, new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
    }

    /// <summary>
    /// La respuesta en roca para la pagina: lo capturado (con la celda donde se escribe: V8 y Q11 de la hoja; la c, v y d en el
    /// renglon 0, los datos de CadLink, LibroCalculo.Datos.cs), lo que calcula CadLink como PRODISIS con su «¿de donde sale?», lo que
    /// tiene la hoja con su celda, y el control.
    /// </summary>
    private static Dictionary<string, object?> EstadoDeRespuestaEnRoca(RespuestaEnRocaApp r)
    {
        var s = r.Celdas;
        string Cel((int Fila, int Columna) c) => Excel.LibroConFormato.NombreColumna(c.Columna) + c.Fila.ToString(Inv);
        object? Num(double? v) => v is { } x ? Redondo(x) : null;
        Dictionary<string, object?> Dato(string nombre) => new()
        {
            ["f"] = LibroCalculo.FilaDeDatos, ["c"] = DatosDeHoja.Todos.First(d => d.Nombre == nombre).Columna,
        };
        var f = r.Calculo;
        Dictionary<string, object?> Fila(string clave, string nombre, object? cadlink, object? hoja, (int Fila, int Columna)? celda, string? dd, int dec) => new()
        {
            ["k"] = clave, ["n"] = nombre, ["cl"] = cadlink, ["h"] = hoja, ["c"] = celda is { } c ? Cel(c) : null, ["dd"] = dd, ["d"] = dec,
        };

        return new Dictionary<string, object?>
        {
            ["a0r"] = new Dictionary<string, object?> { ["f"] = s.A0r.Fila, ["c"] = s.A0r.Columna, ["v"] = Num(r.A0r), ["cel"] = Cel(s.A0r) },
            ["tr"] = s.Tr is { } tr ? new Dictionary<string, object?> { ["f"] = tr.Fila, ["c"] = tr.Columna, ["v"] = Num(r.Tr), ["cel"] = Cel(tr) } : null,
            ["cc"] = Dato(RespuestaEnRocaDeHoja.DatoC).Concat(new[] { new KeyValuePair<string, object?>("v", Num(r.C)) }).ToDictionary(x => x.Key, x => x.Value),
            ["vm"] = Dato(RespuestaEnRocaDeHoja.DatoV).Concat(new[] { new KeyValuePair<string, object?>("v", Num(r.V)) }).ToDictionary(x => x.Key, x => x.Value),
            ["dm"] = Dato(RespuestaEnRocaDeHoja.DatoD).Concat(new[] { new KeyValuePair<string, object?>("v", Num(r.D)) }).ToDictionary(x => x.Key, x => x.Value),
            ["t"] = r.Terreno,
            ["fie"] = Num(r.Fie),
            ["como"] = r.ComoProdisis,
            ["puestos"] = r.Puestos,
            ["falta"] = r.Falta,
            ["zt"] = f?.Zona,
            ["filas"] = new List<Dictionary<string, object?>>
            {
                Fila("zona", "Zona sísmica", f?.Zona, r.ZonaHoja, s.Zona, f is null ? null : FactoresDeSitioMdoc.DeDondeZona(f) +
                    " La hoja usa la zona de su celda para Ta, Tb, Tc, k y r (tabla 1.12) y, en terreno II y III, para escoger FSit y FRes de su tabla.", 0),
                Fila("fsit", "FSit, factor de sitio", f is null ? null : Redondo(f.FSit), Num(r.FSitHoja), s.FSit, f is null ? null : FactoresDeSitioMdoc.DeDondeFSit(f), 4),
                Fila("fres", "FRes, factor de respuesta", f is null ? null : Redondo(f.FRes), Num(r.FResHoja), s.FRes, f is null ? null : FactoresDeSitioMdoc.DeDondeFRes(f), 4),
                Fila("a0", "a0 de diseño (cm/s²)", f is null ? null : Redondo(f.A0), Num(r.A0Hoja), s.A0, f is null ? null : FactoresDeSitioMdoc.DeDondeA0(f), 2),
                Fila("c", "c de diseño (cm/s²)", f is null ? null : Redondo(f.CDiseno), Num(r.CHoja), s.C, f is null ? null : FactoresDeSitioMdoc.DeDondeC(f), 2),
            },
            ["nota"] = r.NotaDeLaVista,
            ["origen"] = r.Origen,
            // Los valores de ahora los calculo CadLink con PRODISIS (para el mensaje en verde y «El sitio» del mapa).
            ["dePr"] = RespuestaEnRocaDeHoja.EsDeProdisis(r.Origen),
            // EPR: la respuesta en roca del periodo de retorno de la hoja (sin FRes ni FSit: salen de ER).
            ["ep"] = r.DelPeriodo,
            ["zs"] = r.ZonaPorA0r,
            // La longitud y la latitud del sitio (datos de CadLink de la copia, columnas del renglon 0): la pagina las marca en el mapa. A
            // mano se escriben cada una en su dato; con PRODISIS van juntas en «Calcular con PRODISIS».
            ["lon"] = Dato(RespuestaEnRocaDeHoja.DatoLongitud).Concat(new[] { new KeyValuePair<string, object?>("v", r.Longitud) }).ToDictionary(x => x.Key, x => x.Value),
            ["lat"] = Dato(RespuestaEnRocaDeHoja.DatoLatitud).Concat(new[] { new KeyValuePair<string, object?>("v", r.Latitud) }).ToDictionary(x => x.Key, x => x.Value),
            ["pp"] = r.ConProdisis ? EstadoDeProdisis() : null,
            // El cuadro «Respuesta en roca» como el de PRODISIS (en ER): lo de la hoja EPR y a donde se manda su Tr.
            ["rp"] = r.Periodo is { } pe ? new Dictionary<string, object?>
            {
                ["h"] = pe.Hoja.Trim(), ["a0r"] = Num(pe.A0r), ["c"] = Num(pe.C), ["tr"] = Num(pe.Tr), ["v"] = Num(pe.V), ["d"] = Num(pe.D), ["dePr"] = pe.DeProdisis,
                ["f"] = LibroCalculo.FilaDeDatos, ["col"] = DatosDeHoja.Todos.First(d => d.Nombre == RespuestaEnRocaDeHoja.DatoCalcularEpr).Columna,
            } : null,
        };
    }

    /// <summary>
    /// «Calcular con PRODISIS» (solo si CadLink lo trae): el texto del boton, el dato del renglon 0 al que se manda «longitud;latitud» y la
    /// malla de PRODISIS (para avisar en la pagina, sin mandar nada, que un sitio queda fuera; CadLink lo vuelve a revisar).
    /// </summary>
    private static Dictionary<string, object?> EstadoDeProdisis()
    {
        var m = Sismo.Prodisis.Malla;
        return new Dictionary<string, object?>
        {
            ["b"] = RespuestaEnRocaDeHoja.Boton,
            ["f"] = LibroCalculo.FilaDeDatos,
            ["c"] = DatosDeHoja.Todos.First(d => d.Nombre == RespuestaEnRocaDeHoja.DatoCalcular).Columna,
            ["malla"] = new[] { m.LonMin, m.LonMax, m.LatMin, m.LatMax },
        };
    }

    /// <summary>
    /// El estado para cadlink({sismo: ...}), solo si cambio (con «anteriores», lo que ya tiene la pagina).
    /// </summary>
    public static void Valores(AppDeHoja app, SismoApp s, IDictionary<string, object> res, Dictionary<string, string>? anteriores)
    {
        var estado = Estado(app, s);

        if (anteriores is not null)
        {
            if (anteriores.TryGetValue(Clave, out var ya) && ya == estado)
            {
                return;
            }

            anteriores[Clave] = estado;
        }

        res[Clave] = JsonDocument.Parse(estado).RootElement.Clone();
    }

    private static double Redondo(double v) =>
        v == 0 || !double.IsFinite(v) ? 0 : double.Parse(v.ToString("G6", Inv), Inv);

    /// <summary>El CSS del recuadro, con la paleta de STRUCTURAL DESIGN del tema de la pagina.</summary>
    public static string Css(bool oscuro)
    {
        var tarjeta = oscuro ? "#15191e" : "#ffffff";        // --sb-bg
        var panel = oscuro ? "#1c2128" : "#fbfbfb";          // --sb-panel
        var texto = oscuro ? "#e3e7ec" : "#1f2328";          // --sb-text
        var tenue = oscuro ? "#98a2ae" : "#6b7280";          // --sb-text-dim
        var borde = oscuro ? "#343b45" : "#dcdfe3";          // --sb-border
        var encima = oscuro ? "#2c333c" : "#e8ebef";         // --sb-hover-ui
        var marca = oscuro ? "#5b86c4" : "#1c3557";          // --sb-brand
        var ambar = oscuro ? "#3a3020" : "#fff4d6";
        var ambarBorde = oscuro ? "#8a6d2a" : "#e3b54a";
        var c = Colores(oscuro);
        return $$"""

.sismo{border:1px solid {{borde}};border-radius:8px;padding:10px 12px;margin:4px 0 14px 0;background:{{panel}};color:{{texto}};}
.sismo.calculando{opacity:.75;}
.sismo.sz-aparte{border:0;padding:0;margin:8px 0 0 0;background:transparent;}
.sz-ir{border:1px solid {{borde}};background:transparent;color:{{texto}};border-radius:4px;padding:1px 5px;font-size:11.5px;cursor:pointer;display:inline-flex;align-items:center;gap:4px;}
.sz-ir:hover{background:{{encima}};}
.sz-ir.aqui{border-color:{{marca}};cursor:default;font-weight:600;}
.sz-fila{display:flex;flex-wrap:wrap;gap:14px;align-items:flex-start;}
.sz-mapa-caja{flex:1 1 430px;min-width:300px;}
.sz-ficha{flex:1 1 320px;min-width:280px;}
.sz-titulo{font-weight:600;color:{{marca}};font-size:12.5px;margin:0 0 4px 0;}
.sz-mapa{position:relative;border:1px solid {{borde}};border-radius:6px;background:{{tarjeta}};overflow:hidden;touch-action:none;user-select:none;}
.sz-lienzo svg{display:block;width:100%;height:auto;cursor:crosshair;}
.sz-lienzo svg.arrastrando{cursor:grabbing;}
.sz-edo{fill:transparent;stroke:{{c["borde"]}};stroke-width:.7;vector-effect:non-scaling-stroke;}
.sz-edo.encima{stroke:{{c["sel"]}};stroke-width:2;}
.sz-linea{fill:none;stroke:{{c["sel"]}};stroke-width:2.2;vector-effect:non-scaling-stroke;}
.sz-zoom{position:absolute;right:6px;top:6px;display:flex;flex-direction:column;gap:3px;}
.sz-zoom button{min-width:24px;height:24px;border:1px solid {{borde}};border-radius:4px;background:{{tarjeta}};color:{{texto}};cursor:pointer;font-size:13px;line-height:20px;padding:0 4px;}
.sz-zoom button:hover{background:{{encima}};}
.sz-globo{position:absolute;pointer-events:none;background:{{tarjeta}};border:1px solid {{borde}};border-radius:5px;padding:4px 7px;font-size:12px;box-shadow:0 2px 6px rgba(0,0,0,.18);max-width:240px;}
.sz-leyenda{display:flex;flex-wrap:wrap;gap:5px;margin:6px 0 2px 0;}
.sz-zona{display:flex;align-items:center;gap:5px;border:1px solid {{borde}};border-radius:5px;background:{{tarjeta}};color:{{texto}};padding:3px 7px;font-size:12px;cursor:pointer;}
.sz-zona:hover{background:{{encima}};}
.sz-zona[aria-pressed="true"]{border-color:{{c["sel"]}};box-shadow:inset 0 0 0 1px {{c["sel"]}};font-weight:600;}
.sz-zona[disabled]{cursor:default;}
.sz-zona i{display:inline-block;width:14px;height:12px;border-radius:2px;border:1px solid {{c["borde"]}};}
.sz-zona small{color:{{tenue}};font-weight:400;}
.sz-zona .sz-a0r{color:{{marca}};font-weight:600;}
.sz-aviso-mapa{font-size:11.5px;color:{{texto}};margin:4px 0 0 0;}
.sz-fuente{font-size:11px;color:{{tenue}};margin:2px 0 0 0;}
.sz-grupo{border:1px solid {{borde}};border-radius:6px;background:{{tarjeta}};padding:6px 8px;margin:0 0 8px 0;}
.sz-grupo h4{margin:0 0 4px 0;font-size:12.5px;color:{{marca}};}
.sz-p{display:flex;flex-wrap:wrap;align-items:baseline;gap:4px 6px;padding:2px 0;border-bottom:1px dashed {{borde}};font-size:12.5px;}
.sz-p:last-child{border-bottom:none;}
.sz-p .sz-n{min-width:112px;color:{{tenue}};}
.sz-p b{font-variant-numeric:tabular-nums;}
.sz-chips{display:inline-flex;gap:3px;}
.sz-chip{border:1px solid {{borde}};background:{{tarjeta}};color:{{texto}};border-radius:4px;padding:1px 7px;font-size:12px;cursor:pointer;}
.sz-chip[aria-pressed="true"]{background:{{marca}};border-color:{{marca}};color:#fff;}
.sz-chip[disabled]{cursor:default;opacity:.7;}
.sz-espectro{display:flex;flex-wrap:wrap;align-items:center;gap:6px 10px;margin:0 0 10px 0;padding:8px 10px;border:1px solid {{marca}};border-radius:6px;background:{{tarjeta}};}
.sz-ec-t{font-weight:600;font-size:13px;}
.sz-ec-b{display:inline-flex;border:1px solid {{marca}};border-radius:5px;overflow:hidden;}
.sz-ec{border:0;background:{{tarjeta}};color:{{texto}};padding:3px 14px;font-size:13px;font-weight:600;cursor:pointer;}
.sz-ec+.sz-ec{border-left:1px solid {{marca}};}
.sz-ec:hover{background:{{encima}};}
.sz-ec[aria-pressed="true"]{background:{{marca}};color:#fff;cursor:default;}
.sz-ec-n{font-size:12px;color:{{tenue}};flex:1 1 320px;}
.sz-espectro .sz-aviso{flex-basis:100%;margin:2px 0 0 0;}
.sz-entrada{width:86px;font:inherit;font-size:12.5px;padding:1px 4px;border:1px solid {{borde}};border-radius:4px;background:{{tarjeta}};color:{{texto}};}
.sz-aviso{background:{{ambar}};border:1px solid {{ambarBorde}};border-radius:5px;padding:4px 7px;font-size:12px;margin:4px 0;}
.sz-aviso button{margin-left:6px;}
.sz-bien{font-size:12px;color:#2e9d4a;margin:3px 0;}
.sz-grafica{border:1px solid {{borde}};border-radius:6px;background:{{tarjeta}};padding:6px 8px;margin:4px 0 8px 0;position:relative;}
.sz-gcab{display:flex;flex-wrap:wrap;align-items:center;gap:6px;margin:0 0 4px 0;font-size:12px;}
.sz-gcab .sz-titulo{margin:0 8px 0 0;}
.sz-serie{border:1px solid {{borde}};background:transparent;color:{{texto}};border-radius:4px;padding:1px 6px;font-size:11.5px;cursor:pointer;display:inline-flex;align-items:center;gap:4px;}
.sz-serie i{display:inline-block;width:14px;height:3px;border-radius:1px;}
.sz-serie.apagada{opacity:.45;text-decoration:line-through;}
.sz-rango{border:1px solid {{borde}};background:transparent;color:{{texto}};border-radius:4px;padding:1px 6px;font-size:11.5px;cursor:pointer;}
.sz-rango[aria-pressed="true"]{border-color:{{marca}};color:{{marca}};font-weight:600;}
.sz-g svg{display:block;width:100%;height:auto;}
.sz-g .rej{stroke:{{borde}};stroke-width:1;}
.sz-g .eje{stroke:{{tenue}};stroke-width:1;}
.sz-g .num{fill:{{tenue}};font-size:11px;}
.sz-g .tt{stroke:{{c["t"]}};stroke-dasharray:4 3;stroke-width:1;}
.sz-g .ttx{fill:{{tenue}};font-size:11px;}
.sz-g .per{stroke:{{c["per"]}};stroke-dasharray:2 3;stroke-width:1.2;}
.sz-g .perx{fill:{{c["per"]}};font-size:11px;font-weight:600;}
.sz-g .cur{stroke:{{texto}};stroke-width:1;opacity:.55;}
.sz-lectura{font-size:12px;color:{{texto}};min-height:17px;margin:2px 0 0 0;font-variant-numeric:tabular-nums;}
.sz-lectura b{font-weight:600;}
.sz-cl{font-size:11.5px;color:{{tenue}};margin:3px 0 0 0;}
.sz-notas p{font-size:11.5px;color:{{tenue}};margin:2px 0;}
.sz-pr{border:1px solid {{borde}};border-radius:6px;background:{{tarjeta}};padding:6px 8px;margin:10px 0 8px 0;font-size:12.5px;}
.sz-pr h4{margin:0 0 4px 0;font-size:12.5px;color:{{marca}};}
.sz-pcampos{display:flex;flex-wrap:wrap;gap:6px 16px;margin:4px 0 6px 0;}
.sz-pc{display:inline-flex;align-items:baseline;gap:5px;}
.sz-pc .sz-n{color:{{tenue}};}
.sz-ub{display:flex;flex-wrap:wrap;align-items:center;gap:6px 16px;margin:2px 0 6px 0;padding:5px 8px;border:1px dashed {{borde}};border-radius:6px;background:{{panel}};}
.sz-ub .sz-ubt{color:{{marca}};font-weight:600;}
.sz-ub .sz-entrada{width:96px;}
.sz-ub-ir{font-weight:600;}
.sz-rr{border:1px solid {{borde}};border-radius:6px;background:{{tarjeta}};padding:6px 10px;margin:0 0 8px 0;font-size:12.5px;}
.sz-rr h4{margin:0 0 4px 0;font-size:13px;color:{{texto}};letter-spacing:.02em;}
.sz-rr h5{margin:8px 0 3px 0;font-size:12.5px;color:{{marca}};border-top:1px solid {{borde}};padding-top:5px;}
.sz-rr .sz-rrs{color:{{tenue}};margin:0 0 2px 0;}
.sz-rr .sz-rrs b{color:{{texto}};}
.sz-rr table{border-collapse:collapse;width:100%;}
.sz-rr td{padding:2px 6px 2px 0;white-space:nowrap;vertical-align:baseline;}
.sz-rr td.sz-rn{color:{{tenue}};}
.sz-rr td b{font-variant-numeric:tabular-nums;}
.sz-rr .sz-rr-tr{width:64px;}
.sz-rr .sz-rr-ir{font-weight:600;margin-left:6px;}
.sz-rr .sz-rr-ir[aria-busy="true"]{opacity:.7;cursor:progress;}
.sz-rr p{margin:4px 0 0 0;}
.sz-mu{display:flex;flex-wrap:wrap;align-items:center;gap:6px 12px;margin:0 0 6px 0;padding:4px 8px;border:1px dashed {{borde}};border-radius:6px;background:{{panel}};}
.sz-mu .sz-ubt{color:{{marca}};font-weight:600;}
.sz-mu select{font:inherit;font-size:12.5px;padding:1px 4px;border:1px solid {{borde}};border-radius:4px;background:{{tarjeta}};color:{{texto}};max-width:260px;}
.sz-ub-ir[aria-busy="true"]{opacity:.7;cursor:progress;}
.sz-sitio{font-size:12px;color:{{texto}};margin:4px 0 0 0;}
.sz-sitio b{color:{{marca}};}
.sz-sitio .sz-aviso{display:inline-block;margin:2px 0 0 0;}
.sz-ptab{border-collapse:collapse;width:100%;margin:4px 0;font-variant-numeric:tabular-nums;}
.sz-ptab th{text-align:left;font-weight:600;color:{{tenue}};border-bottom:1px solid {{borde}};padding:2px 6px;font-size:12px;}
.sz-ptab td{border-bottom:1px dashed {{borde}};padding:2px 6px;vertical-align:baseline;}
.sz-ptab td small{color:{{tenue}};}
.sz-ptab tr.sz-ddt td{color:{{texto}};background:{{panel}};font-size:12px;border-bottom:1px solid {{borde}};}
.sz-dds{border:1px solid {{borde}};background:transparent;color:{{texto}};border-radius:9px;width:18px;height:18px;line-height:15px;padding:0;font-size:11px;cursor:pointer;}
.sz-dds:hover{background:{{encima}};}
.sz-nota{font-size:11.5px;color:{{tenue}};margin:4px 0 0 0;font-style:italic;}
.sz-v{color:#2e9d4a;}.sz-a{color:#c58a12;}.sz-r{color:#dc2626;}

""";
    }

    /// <summary>El script del recuadro (va despues del de la pagina; envuelve window.cadlink para atender {sismo}).</summary>
    public const string Script = """
<script>
(function(){
  var S = window.__sismo, raiz = document.getElementById('sismo');
  if (!S || !raiz) return;
  var E = S.e, M = S.m, COL = S.c;
  function $(id){ return document.getElementById(id); }
  function esc(t){ return String(t == null ? '' : t).replace(/&/g,'&amp;').replace(/</g,'&lt;').replace(/>/g,'&gt;').replace(/"/g,'&quot;'); }
  function num(v, d){ return v == null || !isFinite(v) ? '—' : (+v).toFixed(d); }
  var enviados = S.enviados = [];
  function enviar(o){ enviados.push(o); if (window.chrome && chrome.webview) chrome.webview.postMessage(o); }
  // Uno a la vez: mientras CadLink calcula lo que se escribio (o 4 s si no contesta: estaba ocupado).
  var espera = null;
  // Lo que se pulso y CadLink aun no contesta (ronda 19): el boton queda pulsado al momento, no hasta la respuesta. t: el terreno; ec: el
  // espectro para ETABS y el cortante basal.
  var pendiente = {};
  function libre(){ clearTimeout(espera); espera = null; raiz.classList.remove('calculando'); if (pendiente.t != null || pendiente.z != null || pendiente.ec != null){ pendiente = {}; pintarFicha(); pintarEspectro(); leyenda(); listas(); } if (siEspera){ siEspera = false; pintarProdisis(); } if (rrEspera){ rrEspera = false; pintarRR(); } }
  // Lo que sale dos veces (ronda 21: «que cualquiera de los dos que presione el otro se actualice en automático»): el terreno en los
  // botones de la ficha y en la lista «Tipo de suelo», la zona en la leyenda y la ficha y en la lista «Zona sísmica», la a0r y la Tr en
  // las cajas de aqui y en las de «Sitio y suelo». Lo que se pulsa o se escribe en un lugar se pone en el otro al momento (sin esperar a
  // CadLink), y lo que contesta CadLink se pone en los dos. La caja de la hoja es la del id «v<fila>_<columna>» (GeneradorApp); una lista
  // solo toma una de sus opciones, y una caja con algo escrito que todavia no se manda no se toca.
  function aLaCelda(f, c, v){
    var x = f > 0 && c > 0 && v != null ? $('v' + f + '_' + c) : null; if (!x) return;
    v = String(v);
    if (x.tagName === 'SELECT'){
      if (!Array.prototype.some.call(x.querySelectorAll('option'), function(o){ return (o.getAttribute('value') != null ? o.getAttribute('value') : o.textContent) === v; })) return;
    } else if (document.activeElement === x && x.value !== x._antes) return;
    if (x.value !== v) x.value = v;
    x._antes = v;
  }
  function listas(){ if (E.te) aLaCelda(E.tf, E.tc, E.t); if (E.ze) aLaCelda(E.zf, E.zc, E.z); }
  function zonaVista(){ return pendiente.z != null ? pendiente.z : E.z; }
  // Lo que se escoge en «Sitio y suelo»: los botones de la ficha y la leyenda lo muestran al momento (pendiente, como al pulsarlos).
  document.addEventListener('change', function(ev){
    var x = ev.target; if (!x || !x.id) return;
    if (E.te && x.id === 'v' + E.tf + '_' + E.tc){ pendiente.t = x.value !== E.t ? x.value : null; aviso = ''; pintarFicha(); }
    else if (E.ze && x.id === 'v' + E.zf + '_' + E.zc){ pendiente.z = x.value !== E.z ? x.value : null; aviso = ''; pintarFicha(); leyenda(); }
  });
  function escribir(f, c, v, ms){
    // f = 0: un dato que CadLink guarda sin celda (la c de PRODISIS...: LibroCalculo.FilaDeDatos).
    // ms: cuanto se espera la respuesta (PRODISIS la primera vez lee sus datos y hace la copia del libro: mas de 4 s).
    if (espera || f == null || f === '' || +f < 0 || !c) return false;
    enviar({f: +f, c: +c, v: String(v)}); raiz.classList.add('calculando'); espera = setTimeout(sinRespuesta, ms || 4000); return true;
  }
  // Si CadLink no contesto a tiempo a «Calcular con PRODISIS», se dice (antes el boton solo volvia, sin decir nada).
  function sinRespuesta(){
    if (rrEspera) rrAviso = 'CadLink no contestó al cálculo con PRODISIS. Mira el mensaje de la barra de abajo de CadLink y vuelve a pulsar «Calcular».';
    if (siEspera) siAviso = 'CadLink no contestó al cálculo con PRODISIS. Mira el mensaje de la barra de abajo de CadLink y vuelve a pulsar «Calcular con PRODISIS».';
    libre();
  }
  // CadLink contesta lo que no se pudo escribir (MainWindow.Hojas.cs, AvisarALaPagina): se dice aqui, en el recuadro.
  function respuesta(r){
    if (!r || r.ok) { libre(); return; }
    var esperaba = siEspera, esperabaRR = rrEspera;
    libre();
    if (esperabaRR){ rrAviso = String(r.error || 'No se pudo calcular con PRODISIS.'); pintarRR(); }
    else if (esperaba || r.prodisis){ siAviso = String(r.error || 'No se pudo calcular con PRODISIS.'); pintarProdisis(); }
    else if (E.ec && r.ec){ ecAviso = String(r.error || ''); pintarEspectro(); }
    else { aviso = String(r.error || ''); pintarFicha(); }
  }
  var aviso = '';

  // ---------------------------------------------------------------- el mapa
  var K = Math.cos(23.5 * Math.PI / 180), X0 = Math.round(M.marco[0] * 100), Y1 = Math.round(M.marco[3] * 100);
  var W = (M.marco[2] - M.marco[0]) * 100 * K, H = (M.marco[3] - M.marco[1]) * 100;
  function px(x){ return (x - X0) * K; }
  function py(y){ return Y1 - y; }
  function anillo(r){ var s = ''; for (var i = 0; i < r.length; i += 2) s += (i ? 'L' : 'M') + px(r[i]).toFixed(1) + ' ' + py(r[i + 1]).toFixed(1); return s + 'Z'; }
  function caminos(anillos){ return anillos.map(anillo).join(''); }
  // La caja de cada estado (para no probar todos con el punto).
  M.estados.forEach(function(e){
    var a = [Infinity, Infinity, -Infinity, -Infinity];
    e.p.forEach(function(p){ var r = p[0]; for (var i = 0; i < r.length; i += 2){ a[0] = Math.min(a[0], r[i]); a[1] = Math.min(a[1], r[i + 1]); a[2] = Math.max(a[2], r[i]); a[3] = Math.max(a[3], r[i + 1]); } });
    e.caja = a;
  });
  // Punto en un anillo (par-impar) y en un juego de anillos.
  function enAnillo(x, y, r){
    var d = false;
    for (var i = 0, j = r.length - 2; i < r.length; j = i, i += 2){
      var xi = r[i], yi = r[i + 1], xj = r[j], yj = r[j + 1];
      if ((yi > y) !== (yj > y) && x < (xj - xi) * (y - yi) / (yj - yi) + xi) d = !d;
    }
    return d;
  }
  function enAnillos(x, y, rs){ var d = false; for (var k = 0; k < rs.length; k++) if (enAnillo(x, y, rs[k])) d = !d; return d; }
  function estadoEn(lon, lat){
    var x = lon * 100, y = lat * 100;
    for (var k = 0; k < M.estados.length; k++){
      var e = M.estados[k], a = e.caja;
      if (x < a[0] || x > a[2] || y < a[1] || y > a[3]) continue;
      for (var p = 0; p < e.p.length; p++) if (enAnillos(x, y, e.p[p])) return e;
    }
    return null;
  }
  // La zona en un punto del pais: la mayor cuya region lo contiene; '' donde la figura no da zona; null fuera del pais.
  function zonaEn(lon, lat){
    if (!estadoEn(lon, lat)) return null;
    var x = lon * 100, y = lat * 100, zs = ['D', 'C', 'B'];
    for (var k = 0; k < zs.length; k++) if (enAnillos(x, y, M.zonas[zs[k]] || [])) return zs[k];
    return enAnillos(x, y, M.cubre) ? 'A' : '';
  }
  var NOMBRES = {A: 'Baja', B: 'Moderada', C: 'Alta', D: 'Muy alta'};
  var RANGOS = {A: 'a0r < 50', B: '50 ≤ a0r < 100', C: '100 ≤ a0r < 200', D: 'a0r ≥ 200'};
  var lienzo = $('sz-lienzo'), globo = $('sz-globo');
  var pais = M.estados.map(function(e){ return e.p.map(caminos).join(''); });
  lienzo.innerHTML = '<svg id="sz-svg" viewBox="0 0 ' + W.toFixed(0) + ' ' + H.toFixed(0) + '" preserveAspectRatio="xMidYMid meet" role="img" aria-label="Mapa de México con las zonas sísmicas">'
    + '<defs><clipPath id="sz-pais"><path d="' + pais.join('') + '"/></clipPath></defs>'
    + '<g clip-path="url(#sz-pais)"><rect class="sz-sin" x="-9999" y="-9999" width="29999" height="29999"/>'
    + '<path class="sz-z" data-z="A" fill-rule="evenodd" d="' + caminos(M.cubre) + '"/>'
    + ['B', 'C', 'D'].map(function(z){ return '<path class="sz-z" data-z="' + z + '" fill-rule="evenodd" d="' + caminos(M.zonas[z] || []) + '"/>'; }).join('')
    + '<g id="sz-lineas"></g></g>'
    + '<g class="sz-estados">' + pais.map(function(d, k){ return '<path class="sz-edo" data-i="' + k + '" d="' + d + '"/>'; }).join('') + '</g>'
    + '<g id="sz-marca"></g></svg>';
  var svg = $('sz-svg');
  // La vista (viewBox) y su animacion: zoom y arrastre suaves.
  var vb = {x: 0, y: 0, w: W, h: H}, meta = null, anim = null;
  // El punto del sitio se vuelve a dibujar con cada vista: su tamaño va con el acercamiento.
  function ponerVista(v){ vb = v; svg.setAttribute('viewBox', v.x.toFixed(1) + ' ' + v.y.toFixed(1) + ' ' + v.w.toFixed(1) + ' ' + v.h.toFixed(1)); marcar(); }
  function limitar(v){
    var w = Math.max(W / 12, Math.min(W, v.w)), h = w * H / W;
    var x = Math.max(-w * 0.25, Math.min(W - w * 0.75, v.x)), y = Math.max(-h * 0.25, Math.min(H - h * 0.75, v.y));
    return {x: x, y: y, w: w, h: h};
  }
  function irVista(v, suave){
    v = limitar(v);
    if (!suave || !window.requestAnimationFrame){ ponerVista(v); return; }
    var de = vb, t0 = null; meta = v;
    if (anim) window.cancelAnimationFrame(anim);
    function paso(t){
      if (t0 === null) t0 = t;
      var u = Math.min(1, (t - t0) / 170), e = 1 - Math.pow(1 - u, 3);
      ponerVista({x: de.x + (meta.x - de.x) * e, y: de.y + (meta.y - de.y) * e, w: de.w + (meta.w - de.w) * e, h: de.h + (meta.h - de.h) * e});
      anim = u < 1 ? window.requestAnimationFrame(paso) : null;
    }
    anim = window.requestAnimationFrame(paso);
  }
  function acercar(f, cx, cy, suave){
    var b = meta && anim ? meta : vb;
    if (cx == null){ cx = b.x + b.w / 2; cy = b.y + b.h / 2; }
    irVista({x: cx - (cx - b.x) * f, y: cy - (cy - b.y) * f, w: b.w * f, h: b.h * f}, suave);
  }
  // Del raton a la vista y a grados.
  function aVista(ev){
    var r = svg.getBoundingClientRect(), s = Math.min(r.width / vb.w, r.height / vb.h) || 1;
    var ox = (r.width - vb.w * s) / 2, oy = (r.height - vb.h * s) / 2;
    return {x: vb.x + (ev.clientX - r.left - ox) / s, y: vb.y + (ev.clientY - r.top - oy) / s, s: s};
  }
  function aGrados(p){ return {lon: (p.x / K + X0) / 100, lat: (Y1 - p.y) / 100}; }
  function deGrados(lon, lat){ return {x: px(lon * 100), y: py(lat * 100)}; }

  function textoZonas(e){
    var z = e && e.z ? Object.keys(e.z) : [];
    if (!z.length) return 'la figura no da zona';
    return z.map(function(k){ return k + ' ' + Math.round(e.z[k] * 100) + ' %'; }).join(' · ');
  }
  function describir(lon, lat){
    var e = estadoEn(lon, lat); if (!e) return null;
    var z = zonaEn(lon, lat);
    return {estado: e.n, zona: z, texto: e.n + ' · ' + (z ? 'zona ' + z + ' (' + NOMBRES[z] + ')' : 'sin zona en la figura') + (z && z === E.z ? ' · la de la hoja' : '') + '\nEl estado: ' + textoZonas(e)};
  }
  // Pulsar un punto del mapa: su zona se escribe en la hoja (si se puede y si es otra); el punto queda marcado.
  var punto = null;
  try { punto = JSON.parse(window.sessionStorage.getItem('cadlink-sismo-punto') || 'null'); } catch (e) { punto = null; }
  function marcar(){
    var g = $('sz-marca'); if (!g) return;
    if (!punto){ g.innerHTML = ''; return; }
    var p = deGrados(punto.lon, punto.lat), r = vb.w / 140;
    g.innerHTML = '<circle cx="' + p.x.toFixed(1) + '" cy="' + p.y.toFixed(1) + '" r="' + r.toFixed(1) + '" fill="' + COL.punto + '" stroke="' + COL.sin + '" stroke-width="' + (r / 3).toFixed(1) + '"/>';
  }
  function pulsar(lon, lat){
    var z = zonaEn(lon, lat);
    if (z === null) return {zona: null, escrita: false};
    punto = {lon: +lon.toFixed(3), lat: +lat.toFixed(3)};
    try { window.sessionStorage.setItem('cadlink-sismo-punto', JSON.stringify(punto)); } catch (e) {}
    marcar();
    // Con PRODISIS, el punto pulsado da la longitud y la latitud del sitio (abajo, «Calcular con PRODISIS»); la zona no se escribe:
    // sale de la a0r de PRODISIS (tabla 1.3) y se escoge en la leyenda o con «Usar …».
    if (E.pr && E.pr.pp){
      siLon = punto.lon.toFixed(3); siLat = punto.lat.toFixed(3); siAviso = ''; sitioVisto = punto.lon + ',' + punto.lat; muM = -1;
      pintarProdisis();
      return {zona: z, escrita: false, sitio: true};
    }
    var escrita = false;
    if (!z) aviso = 'En ese punto la figura 1.2 no da zona (islas que no pinta): escoge la zona en la leyenda.';
    else escrita = elegirZona(z);
    pintarFicha();
    return {zona: z, escrita: escrita};
  }
  function elegirZona(z){
    if (!E.ze){ aviso = 'La zona de esta hoja sale de «' + (E.zh || 'otra hoja') + '»: escógela ahí.'; pintarFicha(); return false; }
    if (z === E.z){ aviso = ''; return false; }
    aviso = '';
    if (!escribir(E.zf, E.zc, z)) return false;
    pendiente.z = z; aLaCelda(E.zf, E.zc, z); leyenda(); return true;
  }
  svg.addEventListener('wheel', function(ev){ ev.preventDefault(); var p = aVista(ev); acercar(Math.exp(ev.deltaY * 0.0015), p.x, p.y, false); }, {passive: false});
  var arr = null;
  svg.addEventListener('pointerdown', function(ev){ if (ev.button !== undefined && ev.button !== 0) return; arr = {x: ev.clientX, y: ev.clientY, vb: vb, mov: false}; if (svg.setPointerCapture && ev.pointerId !== undefined) try { svg.setPointerCapture(ev.pointerId); } catch (e) {} });
  svg.addEventListener('pointermove', function(ev){
    if (arr){
      var dx = ev.clientX - arr.x, dy = ev.clientY - arr.y;
      if (!arr.mov && Math.abs(dx) + Math.abs(dy) > 4){ arr.mov = true; svg.classList.add('arrastrando'); globo.hidden = true; }
      if (arr.mov){ var s = aVista(ev).s; irVista({x: arr.vb.x - dx / s, y: arr.vb.y - dy / s, w: arr.vb.w, h: arr.vb.h}, false); marcar(); }
      return;
    }
    var p = aVista(ev), g = aGrados(p), d = describir(g.lon, g.lat);
    svg.querySelectorAll('.sz-edo.encima').forEach(function(x){ x.classList.remove('encima'); });
    if (!d){ globo.hidden = true; return; }
    var e = estadoEn(g.lon, g.lat), k = M.estados.indexOf(e), el = svg.querySelector('.sz-edo[data-i="' + k + '"]');
    if (el) el.classList.add('encima');
    globo.innerHTML = esc(d.texto).replace('\n', '<br>'); globo.hidden = false;
    var r = $('sz-mapa').getBoundingClientRect();
    globo.style.left = Math.min(r.width - 200, Math.max(0, ev.clientX - r.left + 12)) + 'px';
    // Abajo del cursor; cerca del borde de abajo, arriba (el mapa recorta lo que sale).
    var y = ev.clientY - r.top, alto = globo.offsetHeight || 44;
    globo.style.top = (y + 14 + alto > r.height ? Math.max(0, y - alto - 10) : y + 14) + 'px';
  });
  svg.addEventListener('pointerup', function(ev){
    var a = arr; arr = null; svg.classList.remove('arrastrando');
    if (a && !a.mov){ var g = aGrados(aVista(ev)); pulsar(g.lon, g.lat); }
  });
  svg.addEventListener('pointerleave', function(){ if (!arr) { globo.hidden = true; svg.querySelectorAll('.sz-edo.encima').forEach(function(x){ x.classList.remove('encima'); }); } });
  svg.addEventListener('dblclick', function(ev){ ev.preventDefault(); irVista({x: 0, y: 0, w: W, h: H}, true); });
  raiz.querySelectorAll('.sz-zoom button').forEach(function(b){
    b.onclick = function(){ var z = b.dataset.zoom; if (z === 'todo') irVista({x: 0, y: 0, w: W, h: H}, true); else acercar(z === 'mas' ? 0.7 : 1 / 0.7, null, null, true); };
  });

  // Los colores: la zona de la hoja con su color y su contorno; las demas, tenues.
  function colorear(){
    svg.querySelector('.sz-sin').setAttribute('fill', COL.sin);
    var hay = /^[ABCD]$/.test(E.z);
    svg.querySelectorAll('.sz-z').forEach(function(p){ var z = p.getAttribute('data-z'); p.setAttribute('fill', !hay || z === E.z ? COL[z] : COL[z + 't']); });
    var sig = {A: 'B', B: 'C', C: 'D', D: null}[E.z], lineas = '';
    if (hay){
      var de = E.z === 'A' ? M.cubre : M.zonas[E.z];
      lineas += '<path class="sz-linea" fill-rule="evenodd" d="' + caminos(de || []) + '"/>';
      if (sig) lineas += '<path class="sz-linea" fill-rule="evenodd" d="' + caminos(M.zonas[sig] || []) + '"/>';
    }
    $('sz-lineas').innerHTML = lineas;
    svg.setAttribute('data-zona', E.z || '');
  }
  function leyenda(){
    var o = '';
    ['A', 'B', 'C', 'D'].forEach(function(z){
      var puede = E.ze && (E.zo || []).indexOf(z) >= 0;
      o += '<button type="button" class="sz-zona" data-z="' + z + '" aria-pressed="' + (z === zonaVista()) + '"' + (puede ? '' : ' disabled') + ' title="' + esc('Zona ' + z + ' · ' + NOMBRES[z] + ' · ' + RANGOS[z] + ' cm/s² (tabla 1.3)' + (puede ? ' · pulsa para escribirla en la hoja' : '')) + '">'
        + '<i style="background:' + COL[z] + '"></i>' + z + ' <small>' + NOMBRES[z] + ' · ' + RANGOS[z] + '</small>' + (E.zt === z ? ' <span class="sz-a0r">← a0r</span>' : '') + '</button>';
    });
    $('sz-leyenda').innerHTML = o;
  }
  $('sz-leyenda').addEventListener('click', function(ev){ var b = ev.target.closest ? ev.target.closest('button.sz-zona') : null; if (b && !b.disabled) elegirZona(b.dataset.z); });

  // ---------------------------------------------------------------- la ficha
  function P(k){ for (var i = 0; i < E.p.length; i++) if (E.p[i].k === k) return E.p[i]; return null; }
  function pintarFicha(){
    var o = '<div class="sz-grupo"><h4>Sitio</h4>';
    var zv = zonaVista();
    o += '<div class="sz-p"><span class="sz-n">Zona sísmica</span><b>' + esc(zv || '—') + '</b>' + (zv && NOMBRES[zv] ? ' (' + NOMBRES[zv] + ')' : '')
      + (E.ze ? '' : ' <button type="button" class="sz-ir" data-h="' + esc(E.zh || '') + '">se escoge en «' + esc(E.zh || '') + '»</button>') + '</div>';
    o += '<div class="sz-p"><span class="sz-n">a0r (PRODISIS)</span>'
      + (E.af && !E.pr ? '<input class="sz-entrada" id="sz-a0r" value="' + esc(E.a0r == null ? '' : E.a0r) + '" title="' + esc('Se escribe en ' + E.acel + ' (fuera del área de impresión de la hoja)') + '"> cm/s²'
              : '<b>' + num(E.a0r, 2) + '</b> cm/s²' + (E.pr ? ' <small class="sz-cl">(' + (E.pr.pp ? 'se calcula con PRODISIS' : 'se captura') + ' abajo, en «Respuesta en roca»)</small>' : '')) + '</div>';
    if (!E.ze) o += '<p class="sz-cl">La tabla 1.3 (la zona por la a0r) se revisa en «' + esc(E.zh || '') + '», con la a0r del nivel de referencia ER.</p>';
    if (E.zt){
      o += E.zt === E.z ? '<p class="sz-bien">Con a0r = ' + num(E.a0r, 2) + ' cm/s² la tabla 1.3 da la zona ' + E.zt + ': coincide con la de la hoja.</p>'
        : '<p class="sz-aviso">Con a0r = ' + num(E.a0r, 2) + ' cm/s² la tabla 1.3 da la zona <b>' + E.zt + '</b> (' + RANGOS[E.zt] + '); la hoja tiene <b>' + esc(E.z) + '</b>.'
          + (E.ze ? '<button type="button" class="sz-chip" id="sz-usar" data-z="' + E.zt + '">Usar ' + E.zt + '</button>' : '') + '</p>';
    }
    o += '<div class="sz-p"><span class="sz-n">Tipo de terreno</span><span class="sz-chips">' + (E.to || []).map(function(t){
      return '<button type="button" class="sz-chip sz-terreno" data-v="' + esc(t) + '" aria-pressed="' + (t === (pendiente.t != null ? pendiente.t : E.t)) + '"' + (E.te ? '' : ' disabled') + '>' + esc(t) + '</button>'; }).join('') + '</span></div>';
    if (aviso) o += '<p class="sz-aviso">' + esc(aviso) + '</p>';
    o += '</div>';
    // Los demas parametros (a0, c, Q, Ro, ρ, α, los coeficientes) salen abajo, en los apartados de la hoja (FormularioDeEspectro).
    o += '<p class="sz-cl">Los demás datos y parámetros del espectro van abajo, cada uno en su apartado.</p>';
    $('sz-ficha').innerHTML = o;
    if (!E.pr) entrada($('sz-a0r'), E.af, E.ac, false);
  }
  // Una caja que escribe su celda (o su dato de CadLink, f = 0) al cambiar o con Enter; Escape regresa lo que tenia. «vacia»: se puede
  // dejar vacia (quita el dato).
  function entrada(a, f, c, vacia){
    if (!a) return;
    a._antes = a.value;
    var mandar = function(){ if (a.value !== a._antes && (vacia || a.value.trim() !== '')){ a._antes = a.value; if (escribir(f, c, a.value.trim())) aLaCelda(f, c, a.value.trim()); } };
    a.onchange = mandar;
    a.onkeydown = function(e){ if (e.key === 'Enter'){ mandar(); e.preventDefault(); } if (e.key === 'Escape'){ a.value = a._antes; a.blur(); } };
  }

  // ---------------------------------------------------------------- la respuesta en roca de PRODISIS (RespuestaEnRocaDeHoja)
  var abiertas = {};
  // La longitud y la latitud que se escriben se quedan aqui hasta que CadLink las guarda (al pintar otra vez se vuelven a poner).
  // siAviso: lo que la pagina misma ve mal antes de mandar nada (vacias, mal escritas, sin signo, fuera de la malla de PRODISIS; CadLink
  // lo vuelve a revisar con los mismos textos: RespuestaEnRocaDeHoja.RevisarSitio). siEspera: se mando «Calcular con PRODISIS».
  var siLon = null, siLat = null, siAviso = '', siEspera = false;
  // El cuadro «Respuesta en roca» como el de PRODISIS (E.pr.rp: la hoja EPR): rrTr lo escrito en su Tr, rrEspera se mando «Calcular».
  var rrTr = null, rrAviso = '', rrEspera = false;
  function pintarRR(){
    var caja = $('sz-rr'), R = E.pr; if (!caja) return;
    if (!R || !R.pp){ caja.innerHTML = ''; caja.hidden = true; return; }
    caja.hidden = false;
    var RP = R.rp;
    function v(x, d){ return x == null ? '—' : num(x, d); }
    function fila(a, b, c){ return '<tr>' + [a, b, c].map(function(x){ return x ? '<td class="sz-rn">' + x[0] + ' =</td><td><b>' + x[1] + '</b> ' + x[2] + '</td>' : '<td></td><td></td>'; }).join('') + '</tr>'; }
    var lon = R.lon && R.lon.v, lat = R.lat && R.lat.v;
    var o = '<h4>RESPUESTA EN ROCA</h4>';
    o += '<p class="sz-rrs">Longitud = <b>' + (lon == null ? '—' : Math.abs(lon).toFixed(4) + ' ' + (lon < 0 ? 'O' : 'E')) + '</b> &nbsp; Latitud = <b>'
      + (lat == null ? '—' : Math.abs(lat).toFixed(4) + ' ' + (lat < 0 ? 'S' : 'N')) + '</b></p>';
    o += '<h5>Parámetros de Referencia</h5><table>'
      + fila(['a<sub>0</sub><sup>r</sup>', v(R.a0r.v, 2), 'cm/s²'], ['v<sup>r</sup><sub>máx</sub>', v(R.vm.v, 0), 'cm/s'], ['d<sup>r</sup><sub>máx</sub>', v(R.dm.v, 0), 'cm'])
      + fila(['c<sup>r</sup>', v(R.cc.v, 2), 'cm/s²'], ['T<sub>r</sub>', v(R.tr && R.tr.v, 2), 'años'], ['Zona sísmica', esc(R.zs || '—'), ''])
      + '</table>';
    if (RP){
      var trv = rrTr != null ? rrTr : RP.tr == null ? '' : RP.tr;
      o += '<h5>Espectro de respuesta para Periodo de Retorno</h5><table>'
        + fila(['a<sup>r</sup><sub>EPR</sub>', v(RP.a0r, 2), 'cm/s²'], ['v<sup>r</sup><sub>EPR</sub>', v(RP.v, 0), 'cm/s'], ['d<sup>r</sup><sub>EPR</sub>', v(RP.d, 0), 'cm'])
        + '<tr><td class="sz-rn">c<sup>r</sup><sub>EPR</sub> =</td><td><b>' + v(RP.c, 2) + '</b> cm/s²</td>'
        + '<td class="sz-rn">T<sub>r</sub> =</td><td colspan="3"><input class="sz-entrada sz-rr-tr" id="sz-rr-tr" value="' + esc(trv) + '"> años'
        + '<button type="button" class="sz-chip sz-rr-ir" id="sz-rr-ir"' + (rrEspera ? ' aria-busy="true">Calculando…' : '>Calcular') + '</button></td></tr></table>';
      if (rrAviso) o += '<p class="sz-aviso" id="sz-rr-msg">' + esc(rrAviso) + '</p>';
      else if (RP.dePr) o += '<p class="sz-cl">Escrito en «' + esc(RP.h) + '»: T<sub>r</sub> en su Q11 y a<sub>0</sub><sup>r</sup> en su V8, con PRODISIS 4 para el sitio de arriba.</p>';
      else o += '<p class="sz-cl">Escribe el T<sub>r</sub> y pulsa «Calcular»: CadLink lo calcula con PRODISIS 4 para este sitio y lo escribe en «' + esc(RP.h) + '».</p>';
    }
    caja.innerHTML = o;
    var t = $('sz-rr-tr');
    if (t){
      t.oninput = function(){ rrTr = t.value; if (rrAviso){ rrAviso = ''; var m = $('sz-rr-msg'); if (m && m.parentNode) m.parentNode.removeChild(m); } };
      t.onkeydown = function(e){ if (e.key === 'Enter'){ calcularEpr(); e.preventDefault(); } if (e.key === 'Escape'){ rrTr = null; pintarRR(); } };
    }
  }
  // «Calcular» del cuadro: con el sitio de ER, CadLink escribe en EPR su Tr y lo de PRODISIS para ese Tr ({f: 0, c: 9, v: Tr}).
  function calcularEpr(){
    var R = E.pr, RP = R && R.rp; if (!RP || rrEspera) return;
    var t = $('sz-rr-tr'); rrTr = t ? t.value : rrTr;
    var x = numeroDe(rrTr);
    if (x === null || !(x > 0)){ rrAviso = 'Escribe el periodo de retorno Tr en años, mayor que cero (por ejemplo, 100).'; pintarRR(); return; }
    if (!R.lon || R.lon.v == null || !R.lat || R.lat.v == null){ rrAviso = 'Primero calcula el sitio con «' + (R.pp ? R.pp.b : 'Calcular con PRODISIS') + '».'; pintarRR(); return; }
    rrAviso = '';
    if (!escribir(RP.f, RP.col, String(rrTr).trim(), 90000)){ rrAviso = 'CadLink todavía está calculando lo anterior: vuelve a pulsar en un momento.'; pintarRR(); return; }
    rrEspera = true; pintarRR();
  }
  // El sitio por municipio, como en PRODISIS (Sismo/Municipios): primero el estado y luego sus municipios. muE y muM: lo escogido
  // (indices en S.mu.estados); al escoger el municipio se escriben su longitud y su latitud arriba y se marcan en el mapa.
  var MU = S.mu && S.mu.estados ? S.mu.estados : null, muE = -1, muM = -1;
  function opcionesDeMunicipio(e){
    if (!MU || e < 0 || !MU[e]) return '<option value="-1">— primero el estado —</option>';
    // PRODISIS repite algunos nombres (con otro punto): esos llevan sus coordenadas para distinguirlos.
    var veces = {}; MU[e][1].forEach(function(m){ veces[m[0]] = (veces[m[0]] || 0) + 1; });
    return '<option value="-1">— municipio —</option>' + MU[e][1].map(function(m, i){
      return '<option value="' + i + '"' + (i === muM ? ' selected' : '') + '>' + esc(m[0]) + (veces[m[0]] > 1 ? ' (' + coord(m[1]) + ', ' + coord(m[2]) + ')' : '') + '</option>'; }).join('');
  }
  function escogerMunicipio(e, m){
    muE = e; muM = m;
    if (!MU || e < 0 || m < 0 || !MU[e] || !MU[e][1][m]) return;
    var x = MU[e][1][m];
    siLon = String(x[1]); siLat = String(x[2]); siAviso = '';
    var lo = $('sz-si-lon'), la = $('sz-si-lat');
    if (lo) lo.value = siLon; if (la) la.value = siLat;
    var mm = $('sz-si-msg'); if (mm && mm.parentNode) mm.parentNode.removeChild(mm);
    // Con PRODISIS se calcula con el boton (o Enter), como al escribirlas a mano.
    sitioEnElMapa();
  }
  // Como LibroCalculo.NumeroConSigno: el «−» de imprenta vale como menos y la coma decimal como punto; nada mas que el numero.
  function numeroDe(t){
    if (t == null) return null;
    var u = String(t).trim().replace(/\u2212/g, '-').replace(/,/g, '.');
    if (!/^[-+]?(\d+\.?\d*|\.\d+)([eE][-+]?\d+)?$/.test(u)) return null;
    var x = parseFloat(u); return isFinite(x) ? x : null;
  }
  // Como RespuestaEnRocaDeHoja.Coordenada: con su signo «−» y de 1 a 4 decimales.
  function coord(v){ return (v < 0 ? '−' : '') + Math.abs(v).toFixed(4).replace(/0+$/, '').replace(/\.$/, '.0'); }
  function revisarSitio(lo, la){
    var tlo = String(lo == null ? '' : lo).trim(), tla = String(la == null ? '' : la).trim(), m = E.pr && E.pr.pp ? E.pr.pp.malla : null;
    if (!tlo || !tla) return 'Escribe la longitud y la latitud del sitio en grados con decimales (por ejemplo, longitud −96.7242 y latitud 17.0646).';
    var x = numeroDe(tlo), y = numeroDe(tla);
    if (x === null) return 'La longitud «' + tlo + '» no es un número: escríbela en grados con decimales, con su signo (por ejemplo, −96.7242).';
    if (y === null) return 'La latitud «' + tla + '» no es un número: escríbela en grados con decimales (por ejemplo, 17.0646).';
    if (x < -180 || x > 180 || y < -90 || y > 90) return 'La longitud va de −180 a 180 y la latitud de −90 a 90 grados (en grados con decimales, no en grados y minutos).';
    if (x > 0) return 'La longitud va con su signo: al oeste es negativa (en México, de −118 a −86). ¿Es ' + coord(-x) + '?';
    if (m && (x < m[0] || x >= m[1] || y < m[2] || y >= m[3]))
      return 'El sitio (lon ' + coord(x) + ', lat ' + coord(y) + ') queda fuera de la malla de PRODISIS (longitud de ' + coord(m[0]) + ' a ' + coord(m[1])
        + ' y latitud de ' + coord(m[2]) + ' a ' + coord(m[3]) + '): revisa las coordenadas.';
    return null;
  }
  // El sitio en el mapa: con la longitud y la latitud escritas (o las guardadas) el punto se marca y el mapa se acerca a el, y abajo del
  // mapa dice el estado y la zona que le toca a la a0r (tabla 1.3), con «Usar …» si la hoja tiene otra. La zona no se escribe sola.
  var sitioVisto = null;
  function sitioEnElMapa(){
    var R = E.pr, t = $('sz-sitio-txt'); if (!R) return;
    var lo = $('sz-si-lon'), la = $('sz-si-lat');
    var lon = numeroDe(lo ? lo.value : R.lon && R.lon.v), lat = numeroDe(la ? la.value : R.lat && R.lat.v);
    if (lon === null || lat === null || lon < -120 || lon > -84 || lat < 12 || lat > 34){ if (t) t.innerHTML = ''; return; }
    punto = {lon: +lon.toFixed(4), lat: +lat.toFixed(4)};
    try { window.sessionStorage.setItem('cadlink-sismo-punto', JSON.stringify(punto)); } catch (e) {}
    marcar();
    var clave = punto.lon + ',' + punto.lat;
    if (clave !== sitioVisto){
      sitioVisto = clave;
      var p = deGrados(punto.lon, punto.lat), w = W / 4, h = w * H / W;
      irVista({x: p.x - w / 2, y: p.y - h / 2, w: w, h: h}, true);
    }
    if (t) t.innerHTML = textoDelSitio(lon, lat);
  }
  function textoDelSitio(lon, lat){
    var R = E.pr, d = describir(lon, lat);
    var guardado = R.lon && R.lat && R.lon.v != null && R.lat.v != null && Math.abs(R.lon.v - lon) < 5e-5 && Math.abs(R.lat.v - lat) < 5e-5;
    var o = 'El sitio: <b>' + esc(d ? d.estado : 'fuera de los estados del mapa') + '</b>';
    if (guardado && R.zs && (R.dePr || !R.pp)){
      o += ', zona <b>' + esc(R.zs) + '</b> <small>(tabla 1.3 con a0r = ' + num(R.a0r.v, 2) + ' cm/s²' + (R.dePr ? ' de PRODISIS' : '') + ')</small>';
      if (E.z && R.zs !== E.z) o += '<br><span class="sz-aviso">La hoja tiene la zona <b>' + esc(E.z) + '</b>.'
        + (E.ze ? ' <button type="button" class="sz-chip" data-usar="' + esc(R.zs) + '">Usar ' + esc(R.zs) + '</button>' : ' Se escoge en «' + esc(E.zh || '') + '».') + '</span>';
    }
    else if (R.pp && !(guardado && R.dePr)) o += ' · pulsa «' + esc(R.pp.b) + '» para su a0r' + (R.ep ? ' del periodo de retorno' : ' y su zona');
    else if (d && d.zona) o += ', zona ' + d.zona + ' en la figura 1.2';
    else if (d && d.zona) o += ', zona ' + d.zona + ' en la figura 1.2';
    return o;
  }
  function mensajeCalculado(R){
    if (R.ep) return 'Calculado con PRODISIS 4 en lon ' + coord(R.lon.v) + ', lat ' + coord(R.lat.v) + ' para Tr = ' + num(R.tr && R.tr.v, 2) + ' años: a0r = '
      + num(R.a0r.v, 2) + ' cm/s², c = ' + num(R.cc.v, 2) + ' cm/s²' + (R.vm.v != null ? ', v máx = ' + num(R.vm.v, 0) + ' cm/s' : '')
      + (R.dm.v != null ? ', d máx = ' + num(R.dm.v, 0) + ' cm' : '') + '.';
    return 'Calculado con PRODISIS 4 en lon ' + coord(R.lon.v) + ', lat ' + coord(R.lat.v) + ': a0r = ' + num(R.a0r.v, 2) + ' cm/s², c = ' + num(R.cc.v, 2)
      + ' cm/s²' + (R.tr && R.tr.v != null ? ', Tr = ' + num(R.tr.v, 2) + ' años' : '') + (R.vm.v != null ? ', v máx = ' + num(R.vm.v, 0) + ' cm/s' : '')
      + (R.dm.v != null ? ', d máx = ' + num(R.dm.v, 0) + ' cm' : '') + (R.zs ? ' (zona ' + R.zs + ' por la a0r)' : '') + '.';
  }
  function pintarProdisis(){
    var caja = $('sz-prodisis'), R = E.pr;
    if (!caja) return;
    if (!R){ caja.innerHTML = ''; caja.hidden = true; return; }
    caja.hidden = false;
    var PP = R.pp;
    function campo(id, nombre, d, unidad, donde, vacia){
      return '<label class="sz-pc"><span class="sz-n">' + nombre + '</span><input class="sz-entrada" id="' + id + '" value="' + esc(d && d.v != null ? d.v : '')
        + '" title="' + esc(donde) + '"' + (vacia ? ' placeholder="opcional"' : '') + '> ' + unidad + '</label>';
    }
    var o = '<h4>Respuesta en roca de PRODISIS 4 (INEEL/CFE)' + (R.ep ? ' para el periodo de retorno de esta hoja' : '') + '</h4>';
    o += R.ep
      ? '<p class="sz-cl">Escribe (o pulsa en el mapa) la longitud y la latitud del sitio (si esta hoja no tiene las suyas salen las de ESPECTRO (ER)), '
        + 'revisa la Tr y pulsa «' + esc(PP.b) + '» (o Enter): CadLink calcula con PRODISIS 4 la respuesta en roca para esa Tr y escribe aquí la a0r, la c, la v y la d. '
        + 'FRes y FSit de esta hoja salen de ESPECTRO (ER).</p>'
      : PP
      ? '<p class="sz-cl">Escribe la longitud y la latitud del sitio y pulsa «' + esc(PP.b) + '» (o Enter): CadLink trae PRODISIS 4 y escribe aquí la a0r, la c, '
        + 'la Tr, la v y la d de su «Respuesta en roca» (y si escribes uno a mano, la nota vuelve a «capturados por el usuario»).</p>'
      : '<p class="sz-cl">Corre tu PRODISIS con la longitud y la latitud del sitio y captura aquí lo que da en «Respuesta en roca». '
        + 'CadLink no trae los datos de PRODISIS: con lo que captures calcula FRes y FSit como PRODISIS.</p>';
    var lon = siLon != null ? siLon : R.lon && R.lon.v != null ? R.lon.v : '', lat = siLat != null ? siLat : R.lat && R.lat.v != null ? R.lat.v : '';
    o += '<div class="sz-ub" id="sz-ub"><span class="sz-ubt">El sitio</span>'
      + '<label class="sz-pc"><span class="sz-n">Longitud</span><input class="sz-entrada" id="sz-si-lon" value="' + esc(lon) + '" placeholder="−96.7242"'
      + ' title="En grados con decimales y con su signo: al oeste es negativa (en México, de −118 a −86). CadLink la guarda en tu copia del libro"> °</label>'
      + '<label class="sz-pc"><span class="sz-n">Latitud</span><input class="sz-entrada" id="sz-si-lat" value="' + esc(lat) + '" placeholder="17.0646"'
      + ' title="En grados con decimales (norte, positiva). CadLink la guarda en tu copia del libro"> °</label>'
      + (PP ? '<button type="button" class="sz-chip sz-ub-ir" id="sz-si-ir"' + (siEspera ? ' aria-busy="true">Calculando…' : '>' + esc(PP.b)) + '</button>' : '')
      + '</div>';
    if (MU) o += '<div class="sz-mu" id="sz-mu"><span class="sz-ubt">O por municipio</span>'
      + '<label class="sz-pc"><span class="sz-n">Estado</span><select id="sz-mu-e"><option value="-1">— estado —</option>'
      + MU.map(function(e, i){ return '<option value="' + i + '"' + (i === muE ? ' selected' : '') + '>' + esc(e[0]) + '</option>'; }).join('') + '</select></label>'
      + '<label class="sz-pc"><span class="sz-n">Municipio</span><select id="sz-mu-m"' + (muE < 0 ? ' disabled' : '') + '>' + opcionesDeMunicipio(muE) + '</select></label>'
      + '<small class="sz-cl">Como en PRODISIS: las coordenadas de su lista de municipios.</small></div>';
    // Abajo del sitio: lo que la pagina ve mal (en ambar) o lo que calculo CadLink con PRODISIS (en verde).
    var msg = siAviso ? ['sz-aviso', siAviso] : PP && R.dePr && R.lon && R.lon.v != null && R.lat && R.lat.v != null ? ['sz-bien', mensajeCalculado(R)] : null;
    if (msg) o += '<p class="' + msg[0] + '" id="sz-si-msg">' + esc(msg[1]) + '</p>';
    o += '<div class="sz-pcampos">'
      + campo('sz-a0r', 'a0r', R.a0r, 'cm/s²', 'Se escribe en ' + R.a0r.cel + ' de la hoja (fuera del área de impresión)', false)
      + campo('sz-pr-c', 'c', R.cc, 'cm/s²', 'La hoja no tiene celda para la c de PRODISIS: CadLink la guarda en tu copia del libro (no en la plantilla)', true)
      + (R.tr ? campo('sz-pr-tr', 'Tr', R.tr, 'años', 'Se escribe en ' + R.tr.cel + ' de la hoja (la hoja solo la anota)', false) : '')
      + campo('sz-pr-v', 'v máx', R.vm, 'cm/s', 'Opcional: CadLink la guarda en tu copia del libro y la pone en la memoria', true)
      + campo('sz-pr-d', 'd máx', R.dm, 'cm', 'Opcional: CadLink la guarda en tu copia del libro y la pone en la memoria', true)
      + '</div>';
    if (R.falta) o += '<p class="sz-aviso">' + esc(R.falta) + '</p>';
    if (R.ep){ o += '<p class="sz-nota">' + esc(R.nota) + '</p>'; }
    else {
    o += '<table class="sz-ptab"><thead><tr><th></th><th>CadLink, como PRODISIS</th><th>La hoja</th><th>La hoja − CadLink</th><th></th></tr></thead><tbody>';
    (R.filas || []).forEach(function(x){
      var dif = '';
      if (x.k === 'zona') dif = x.cl == null || x.h == null ? '' : x.cl === x.h ? '<span class="sz-v">igual</span>' : '<span class="sz-a">distinta</span>'
        + (E.ze && x.cl ? ' <button type="button" class="sz-chip" data-usar="' + esc(x.cl) + '">Usar ' + esc(x.cl) + '</button>' : '');
      else if (x.cl != null && x.h != null){
        var dd = x.h - x.cl, rel = x.cl ? dd / x.cl * 100 : 0;
        dif = Math.abs(dd) < Math.pow(10, -x.d) / 2 ? '<span class="sz-v">igual</span>'
          : '<span class="' + (Math.abs(rel) > 5 ? 'sz-r' : 'sz-a') + '">' + (dd > 0 ? '+' : '−') + Math.abs(dd).toFixed(x.d) + ' (' + (rel > 0 ? '+' : '−') + Math.abs(rel).toFixed(1) + ' %)</span>';
      }
      o += '<tr data-k="' + x.k + '"><td>' + esc(x.n) + '</td><td><b>' + (x.cl == null ? '—' : typeof x.cl === 'number' ? num(x.cl, x.d) : esc(x.cl)) + '</b></td>'
        + '<td>' + (x.h == null ? '—' : typeof x.h === 'number' ? num(x.h, x.d) : esc(x.h)) + (x.c ? ' <small>' + esc(x.c) + '</small>' : '') + '</td>'
        + '<td>' + dif + '</td><td>' + (x.dd ? '<button type="button" class="sz-dds" data-k="' + x.k + '" title="¿De dónde sale?">?</button>' : '') + '</td></tr>';
      if (x.dd && abiertas[x.k]) o += '<tr class="sz-ddt"><td colspan="5">' + esc(x.dd) + '</td></tr>';
    });
    o += '</tbody></table>';
    // FRes y FSit van siempre como PRODISIS (ronda 18): ya no hay control; se dice donde estan o que falta para ponerlos.
    if (R.puestos) o += '<p class="sz-bien">FSit y FRes de PRODISIS están en ' + esc(R.filas[1].c) + ' y ' + esc(R.filas[2].c)
      + ': el espectro, los cortantes, la memoria y los espectros a ETABS salen con ellos (en tu copia del libro; la plantilla no cambia).</p>';
    else if (!R.falta) o += '<p class="sz-aviso">' + esc(R.filas[1].c) + ' y ' + esc(R.filas[2].c)
      + ' no tienen los de PRODISIS de ahora (¿se cambió el libro en Excel?): escribe otra vez la a0r o la c para volver a ponerlos.</p>';
    o += '<p class="sz-nota">' + esc(R.nota) + '</p>';
    }
    caja.innerHTML = o;
    entrada($('sz-a0r'), R.a0r.f, R.a0r.c, false);
    entrada($('sz-pr-c'), R.cc.f, R.cc.c, true);
    if (R.tr) entrada($('sz-pr-tr'), R.tr.f, R.tr.c, false);
    entrada($('sz-pr-v'), R.vm.f, R.vm.c, true);
    entrada($('sz-pr-d'), R.dm.f, R.dm.c, true);
    var lo = $('sz-si-lon'), la = $('sz-si-lat');
    if (PP) [lo, la].forEach(function(a){
      // Con PRODISIS las dos van juntas en el boton (o con Enter); mientras se escriben, el punto se mueve en el mapa.
      a.oninput = function(){
        if (a === lo) siLon = a.value; else siLat = a.value;
        muM = -1; var sm2 = $('sz-mu-m'); if (sm2) sm2.value = '-1';
        if (siAviso){ siAviso = ''; var mm = $('sz-si-msg'); if (mm && mm.parentNode) mm.parentNode.removeChild(mm); }
        sitioEnElMapa();
      };
      a.onkeydown = function(e){ if (e.key === 'Enter'){ calcularSitio(); e.preventDefault(); } if (e.key === 'Escape'){ a.value = a === lo ? (R.lon.v == null ? '' : R.lon.v) : (R.lat.v == null ? '' : R.lat.v); if (a === lo) siLon = null; else siLat = null; sitioEnElMapa(); } };
    });
    else {
      // A mano, cada una se guarda en su dato de CadLink (solo para marcar el sitio en el mapa).
      entrada(lo, R.lon.f, R.lon.c, true);
      entrada(la, R.lat.f, R.lat.c, true);
      [lo, la].forEach(function(a){ a.addEventListener('input', sitioEnElMapa); });
    }
    var se = $('sz-mu-e'), sm = $('sz-mu-m');
    if (se) se.onchange = function(){
      muE = +se.value; muM = -1;
      if (sm){ sm.innerHTML = opcionesDeMunicipio(muE); sm.disabled = muE < 0; }
    };
    if (sm) sm.onchange = function(){ escogerMunicipio(muE, +sm.value); };
    sitioEnElMapa();
  }
  // «Calcular con PRODISIS»: lo que la pagina ve mal se dice aqui y no se manda; si esta bien, un solo dato de CadLink con
  // «longitud;latitud» ({f: 0, c: 8}): CadLink calcula con PRODISIS, escribe todo y vuelve a pintar.
  function calcularSitio(){
    var R = E.pr, PP = R && R.pp; if (!PP || siEspera) return;
    var lo = $('sz-si-lon'), la = $('sz-si-lat');
    siLon = lo ? lo.value : ''; siLat = la ? la.value : '';
    var mal = revisarSitio(siLon, siLat);
    if (mal){ siAviso = mal; pintarProdisis(); return; }
    siAviso = '';
    if (!escribir(PP.f, PP.c, siLon.trim() + ';' + siLat.trim(), 90000)){ siAviso = 'CadLink todavía está calculando lo anterior: vuelve a pulsar en un momento.'; pintarProdisis(); return; }
    siEspera = true; pintarProdisis();
  }
  if ($('sz-rr')) $('sz-rr').addEventListener('click', function(ev){
    var t = ev.target && ev.target.closest ? ev.target.closest('#sz-rr-ir') : null; if (t) calcularEpr();
  });
  if ($('sz-prodisis')) $('sz-prodisis').addEventListener('click', function(ev){
    var t = ev.target && ev.target.closest ? ev.target : null; if (!t || !E.pr) return;
    var q = t.closest('button.sz-dds'); if (q){ abiertas[q.dataset.k] = !abiertas[q.dataset.k]; pintarProdisis(); return; }
    var u = t.closest('button[data-usar]'); if (u){ elegirZona(u.dataset.usar); return; }
    if (t.closest('#sz-si-ir')){ calcularSitio(); return; }
  });
  $('sz-sitio-txt').addEventListener('click', function(ev){
    var u = ev.target && ev.target.closest ? ev.target.closest('button[data-usar]') : null; if (u) elegirZona(u.dataset.usar);
  });
  $('sz-ficha').addEventListener('click', function(ev){
    var t = ev.target && ev.target.closest ? ev.target : null; if (!t) return;
    var u = t.closest('#sz-usar'); if (u){ elegirZona(u.dataset.z); return; }
    var tr = t.closest('button.sz-terreno'); if (tr && !tr.disabled && tr.dataset.v !== E.t){ elegirTerreno(tr.dataset.v); return; }
  });

  // El terreno (los botones I, II, III de la ficha; ronda 19): se manda {f, c, v} de su celda y el boton queda pulsado al momento. Si CadLink
  // sigue con lo anterior se dice (antes no pasaba nada y parecia que no se podia escoger).
  function elegirTerreno(v){
    if (!escribir(E.tf, E.tc, v)){ aviso = 'CadLink todavía está calculando lo anterior: vuelve a pulsar «' + v + '» en un momento.'; pintarFicha(); return false; }
    aviso = ''; pendiente.t = v; aLaCelda(E.tf, E.tc, v); pintarFicha(); return true;
  }

  // ---------------------------------------------------------------- el espectro para ETABS y el cortante basal (ronda 19)
  // Hasta arriba del recuadro: ER o EPR, el que esta en la celda del libro ('CORTANTE BASAL X'!M8). Pulsar el otro manda el dato de CadLink
  // del renglon 0 (EspectroDelCortante) y CadLink escribe esa celda: la siguen el cortante basal X y Y, los espectros de DATOS que van a
  // ETABS y SAP2000 y la memoria.
  var ecAviso = '';
  var NOMBRE_EC = {ER: 'Espectro regional (ESPECTRO (ER) MOC 2015)', EPR: 'Espectro para periodo de retorno (ESPECTRO (EPR) MOC 2015)'};
  function pintarEspectro(){
    var el = $('sz-espectro'), C = E.ec; if (!el) return;
    if (!C){ el.innerHTML = ''; return; }
    var v = pendiente.ec != null ? pendiente.ec : C.v;
    var o = '<span class="sz-ec-t">Espectro para ETABS y para la revisión del cortante basal:</span><span class="sz-ec-b" role="group" aria-label="Espectro para ETABS y para la revisión del cortante basal">'
      + (C.o || ['ER', 'EPR']).map(function(x){ return '<button type="button" class="sz-ec" data-v="' + esc(x) + '" aria-pressed="' + (x === v) + '" title="' + esc(NOMBRE_EC[x] || x) + '">' + esc(x) + '</button>'; }).join('')
      + '</span><span class="sz-ec-n">' + (v ? esc(NOMBRE_EC[v] || v) + '. ' : 'La celda no dice ER ni EPR. ')
      + 'Se escribe en ' + esc(C.cel) + ' de tu copia: lo usan CORTANTE BASAL X y Y, los espectros SX, SY y SERVICIO que se mandan a ETABS y SAP2000, y la memoria.</span>'
      + (ecAviso ? '<p class="sz-aviso">' + esc(ecAviso) + '</p>' : '');
    el.innerHTML = o;
  }
  function elegirEspectro(v){
    var C = E.ec; if (!C || v === C.v) return false;
    if (!escribir(C.f, C.c, v)){ ecAviso = 'CadLink todavía está calculando lo anterior: vuelve a pulsar «' + v + '» en un momento.'; pintarEspectro(); return false; }
    ecAviso = ''; pendiente.ec = v; pintarEspectro(); return true;
  }
  if ($('sz-espectro')) $('sz-espectro').addEventListener('click', function(ev){
    var b = ev.target && ev.target.closest ? ev.target.closest('button.sz-ec') : null; if (b) elegirEspectro(b.dataset.v);
  });

  // ---------------------------------------------------------------- la grafica del espectro
  var SERIES = [
    {k: 'sa', n: 'Regional elástico Sa', c: 'sa'}, {k: 'sv', n: 'Servicio', c: 'sv'},
    {k: 'ax', n: 'Diseño X (ax)', c: 'ax'}, {k: 'ay', n: 'Diseño Y (ay)', c: 'ay'}];
  var apagadas = {}, hasta = null, ultimaT = null;
  function cu(){ return E.cu || {T: []}; }
  function tMax(){ var T = cu().T; return T.length ? T[T.length - 1] : 0; }
  function hastaPorOmision(){
    var tc = P('tc') && P('tc').v || 2, pe = (E.pe || []).reduce(function(m, p){ return Math.max(m, p.v); }, 0);
    return Math.min(tMax(), Math.max(4, Math.ceil(Math.max(tc * 1.5, pe * 1.4))));
  }
  // La ordenada de una serie en T (lineal entre los renglones de la tabla).
  function en(k, t){
    var T = cu().T, y = cu()[k]; if (!y || !T.length) return null;
    if (t <= T[0]) return y[0];
    for (var i = 1; i < T.length; i++) if (T[i] >= t){ if (y[i] == null || y[i - 1] == null) return y[i] == null ? y[i - 1] : y[i]; return y[i - 1] + (y[i] - y[i - 1]) * (t - T[i - 1]) / (T[i] - T[i - 1]); }
    return y[T.length - 1];
  }
  function cercano(t){ var T = cu().T, b = 0, m = Infinity; for (var i = 0; i < T.length; i++){ var d = Math.abs(T[i] - t); if (d < m){ m = d; b = i; } } return b; }
  function lectura(t){
    var T = cu().T; if (!T.length) return '';
    var i = cercano(t), c = cu(), o = 'T = <b>' + num(T[i], 2) + ' s</b>';
    SERIES.forEach(function(s){ if (c[s.k] && c[s.k][i] != null) o += ' · ' + s.n.replace(/ \(.*\)$/, '').replace('Regional elástico ', '') + ' = <b>' + num(c[s.k][i], 3) + ' g</b>'; });
    if (c.qx && c.qx[i] != null) o += " · Q'x = " + num(c.qx[i], 2);
    if (c.qy && c.qy[i] != null) o += " · Q'y = " + num(c.qy[i], 2);
    if (c.r && c.r[i] != null) o += ' · R = ' + num(c.r[i], 2);
    o += ' <span style="opacity:.7">(renglón ' + (c.f + i) + ' de la hoja)</span>';
    return o;
  }
  function escala(hi){
    if (!(hi > 0)) hi = 1;
    var p = Math.pow(10, Math.floor(Math.log(hi / 5) / Math.LN10)), e = hi / 5 / p, paso = (e < 1.5 ? 1 : e < 3 ? 2 : e < 7 ? 5 : 10) * p;
    var max = Math.ceil(hi / paso - 1e-9) * paso, t = []; for (var x = 0; x <= max + paso * 1e-6; x += paso) t.push(+x.toFixed(10));
    return {max: max, ticks: t, paso: paso};
  }
  var geo = null;
  function pintarGrafica(){
    var el = $('sz-grafica'), T = cu().T;
    if (!T.length){ el.innerHTML = '<div class="sz-titulo">Espectro de diseño</div><p class="sz-lectura">La tabla del espectro no tiene periodos.</p>'; return; }
    if (hasta === null || hasta > tMax()) hasta = hastaPorOmision();
    var Wg = Math.max(320, el.clientWidth - 16 || 760), Hg = Math.round(Math.min(400, Math.max(250, Wg * 0.42)));
    var ml = 52, mr = 14, mt = 22, mb = 34, pw = Wg - ml - mr, ph = Hg - mt - mb;
    var n = 0; while (n < T.length && T[n] <= hasta + 1e-9) n++;
    var hi = 0; SERIES.forEach(function(s){ var y = cu()[s.k]; if (!y || apagadas[s.k]) return; for (var i = 0; i < n; i++) if (y[i] != null && y[i] > hi) hi = y[i]; });
    var ey = escala(hi * 1.08), ex = escala(hasta);
    ex.max = hasta;
    function X(v){ return ml + v / ex.max * pw; } function Y(v){ return mt + ph - v / ey.max * ph; }
    geo = {ml: ml, pw: pw, W: Wg, X: X, max: ex.max};
    var o = '<svg viewBox="0 0 ' + Wg + ' ' + Hg + '" width="' + Wg + '" height="' + Hg + '">';
    ey.ticks.forEach(function(t){ var y = Y(t).toFixed(1); o += '<line class="rej" x1="' + ml + '" x2="' + (ml + pw) + '" y1="' + y + '" y2="' + y + '"/><text class="num" x="' + (ml - 5) + '" y="' + y + '" text-anchor="end" dominant-baseline="middle">' + t.toFixed(ey.paso < 0.1 ? 2 : 1) + '</text>'; });
    ex.ticks.forEach(function(t){ if (t > ex.max + 1e-9) return; var x = X(t).toFixed(1); o += '<text class="num" x="' + x + '" y="' + (mt + ph + 15) + '" text-anchor="middle">' + (+t.toFixed(2)) + '</text>'; });
    o += '<line class="eje" x1="' + ml + '" x2="' + (ml + pw) + '" y1="' + (mt + ph) + '" y2="' + (mt + ph) + '"/><line class="eje" x1="' + ml + '" x2="' + ml + '" y1="' + mt + '" y2="' + (mt + ph) + '"/>';
    o += '<text class="ttx" x="' + (ml + pw / 2) + '" y="' + (Hg - 3) + '" text-anchor="middle">T (s)</text><text class="ttx" transform="translate(12,' + (mt + ph / 2) + ') rotate(-90)" text-anchor="middle">Sa (g)</text>';
    ['ta', 'tb', 'tc'].forEach(function(k){ var p = P(k); if (!p || p.v == null || p.v > ex.max) return; var x = X(p.v).toFixed(1);
      o += '<line class="tt" x1="' + x + '" x2="' + x + '" y1="' + mt + '" y2="' + (mt + ph) + '"/><text class="ttx" x="' + x + '" y="' + (mt - 6) + '" text-anchor="middle">' + p.n + ' = ' + num(p.v, 2) + '</text>'; });
    o += '<g id="sz-curvas">';
    SERIES.forEach(function(s){
      var y = cu()[s.k]; if (!y || apagadas[s.k]) return;
      var d = '', pen = false;
      for (var i = 0; i < n; i++){ if (y[i] == null){ pen = false; continue; } d += (pen ? 'L' : 'M') + X(T[i]).toFixed(1) + ' ' + Y(y[i]).toFixed(1); pen = true; }
      o += '<path data-s="' + s.k + '" fill="none" stroke="' + COL[s.c] + '" stroke-width="' + (s.k === 'sa' ? 2 : 1.8) + '" stroke-linejoin="round"' + (s.k === 'sv' ? ' stroke-dasharray="5 3"' : '') + ' d="' + d + '"/>';
    });
    o += '</g>';
    (E.pe || []).forEach(function(p, j){
      if (p.v > ex.max) return;
      var x = X(p.v), k = p.d === 'Y' ? 'ay' : 'ax', ya = en(k, p.v), ys = en('sa', p.v);
      o += '<g class="sz-per" data-n="' + esc(p.n) + '"><line class="per" x1="' + x.toFixed(1) + '" x2="' + x.toFixed(1) + '" y1="' + mt + '" y2="' + (mt + ph) + '"/>';
      if (ys != null && !apagadas.sa) o += '<circle cx="' + x.toFixed(1) + '" cy="' + Y(ys).toFixed(1) + '" r="3.5" fill="' + COL.per + '"/>';
      if (ya != null && !apagadas[k]) o += '<circle cx="' + x.toFixed(1) + '" cy="' + Y(ya).toFixed(1) + '" r="4.5" fill="' + COL[k] + '" stroke="' + COL.per + '" stroke-width="2"/>';
      o += '<text class="perx" x="' + (x + 5).toFixed(1) + '" y="' + (mt + 12 + j * 14) + '">' + esc(p.n) + ' = ' + num(p.v, 2) + ' s · ' + k + ' = ' + num(ya, 3) + ' g</text></g>';
    });
    o += '<line class="cur" id="sz-cur" x1="0" x2="0" y1="' + mt + '" y2="' + (mt + ph) + '" style="display:none"/></svg>';
    var cab = '<div class="sz-gcab"><span class="sz-titulo">Espectro de diseño (tabla de la hoja)</span>'
      + SERIES.map(function(s){ return cu()[s.k] && cu()[s.k].length ? '<button type="button" class="sz-serie' + (apagadas[s.k] ? ' apagada' : '') + '" data-s="' + s.k + '"><i style="background:' + COL[s.c] + '"></i>' + esc(s.n) + '</button>' : ''; }).join('')
      + '<span style="margin-left:auto"></span>'
      + [2, 4, 0].map(function(r){ var v = r || tMax(); return '<button type="button" class="sz-rango" data-r="' + v + '" aria-pressed="' + (Math.abs(v - hasta) < 1e-9) + '">0–' + (+v.toFixed(2)) + ' s</button>'; }).join('') + '</div>';
    var pie = '<div class="sz-lectura" id="sz-lectura">' + (ultimaT !== null ? lectura(ultimaT) : 'Pasa el ratón sobre la gráfica para leer T y las ordenadas de la tabla.') + '</div>';
    var nota = (E.pe || []).length ? '' : '<p class="sz-cl">Los periodos del modelo (Te0X y Te0Y) salen de CORTANTE BASAL X y Y; esta copia del libro no los tiene.</p>';
    el.innerHTML = cab + '<div class="sz-g">' + o + '</div>' + pie + nota;
    var s = el.querySelector('svg'), cur = $('sz-cur');
    s.onmousemove = function(ev){
      var r = s.getBoundingClientRect(), mx = (ev.clientX - r.left) * Wg / (r.width || Wg);
      if (mx < ml || mx > ml + pw){ cur.style.display = 'none'; return; }
      var t = (mx - ml) / pw * ex.max; moverCursor(t);
    };
    s.onmouseleave = function(){ cur.style.display = 'none'; };
  }
  function moverCursor(t){
    var cur = $('sz-cur'), T = cu().T; if (!cur || !geo || !T.length) return '';
    var i = cercano(t); ultimaT = T[i];
    var x = geo.X(T[i]).toFixed(1); cur.setAttribute('x1', x); cur.setAttribute('x2', x); cur.style.display = '';
    var l = lectura(T[i]); $('sz-lectura').innerHTML = l; return l.replace(/<[^>]+>/g, '');
  }
  $('sz-grafica').addEventListener('click', function(ev){
    var t = ev.target && ev.target.closest ? ev.target : null; if (!t) return;
    var b = t.closest('button.sz-serie'); if (b){ apagadas[b.dataset.s] = !apagadas[b.dataset.s]; pintarGrafica(); return; }
    var r = t.closest('button.sz-rango'); if (r){ hasta = +r.dataset.r; pintarGrafica(); }
  });

  // «se escoge en «ESPECTRO (ER)»» (la ficha de EPR): abre esa hoja (el mismo {hoja} de la navegacion).
  raiz.addEventListener('click', function(ev){
    var b = ev.target && ev.target.closest ? ev.target.closest('button.sz-ir') : null;
    if (b && !b.classList.contains('aqui') && b.dataset.h) enviar({hoja: b.dataset.h});
  });
  function pintarNotas(){ $('sz-notas').innerHTML = (E.no || []).map(function(t){ return '<p>' + esc(t) + '</p>'; }).join(''); }

  function pintar(){ pintarEspectro(); colorear(); leyenda(); pintarFicha(); pintarRR(); pintarProdisis(); pintarGrafica(); pintarNotas(); marcar(); }
  pintar();
  var tr = null; window.addEventListener('resize', function(){ clearTimeout(tr); tr = setTimeout(pintarGrafica, 150); });

  // CadLink manda el estado nuevo en cadlink({sismo: ...}); lo demas sigue a la funcion de la pagina.
  function poner(){
    var previa = window.cadlink;
    if (previa && previa.__sismo) return;
    var nueva = function(v){
      // La respuesta a «Calcular con PRODISIS»: las cajas del sitio vuelven a lo guardado.
      // Lo de la pagina (las cajas y las listas de la hoja) va aunque el recuadro falle al pintarse: si no, la lista se quedaba con lo de antes.
      try {
        if (v && v.sismo){ E = S.e = v.sismo; delete v.sismo; aviso = ''; ecAviso = ''; if (siEspera){ siLon = siLat = null; } if (rrEspera){ rrTr = null; } pendiente = {}; libre(); pintar(); listas(); }
        else libre();
      } catch (e) { if (window.console) console.error(e); }
      return previa ? previa.apply(this, arguments) : undefined;
    };
    nueva.__sismo = true;
    window.cadlink = nueva;
  }
  poner();
  window.addEventListener('load', poner);
  S.api = {elegirTerreno: elegirTerreno, elegirEspectro: elegirEspectro, calcularEpr: calcularEpr, escogerMunicipio: escogerMunicipio, respuesta: respuesta, zonaEn: zonaEn, estadoEn: function(lon, lat){ var e = estadoEn(lon, lat); return e ? e.n : null; }, pulsar: pulsar, elegirZona: elegirZona, revisarSitio: revisarSitio, calcularSitio: calcularSitio,
    cursor: moverCursor, en: en, rango: function(r){ hasta = r; pintarGrafica(); }, vista: function(){ return vb; }, acercar: acercar, describir: describir};
})();
</script>
""";
}
