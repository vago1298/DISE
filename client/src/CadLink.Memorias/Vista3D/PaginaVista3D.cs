using System.Reflection;
using System.Text;

namespace CadLink.Memorias.Vista3D;

// ============================================================================
//  LA PAGINA DEL VISOR 3D DEL MODELO (WebView2 de la pestaña «Dibujar planos estructurales»)
//
//  Una sola pagina HTML, sin archivos sueltos y sin red: lleva dentro three.js r169, sus OrbitControls,
//  el script del visor (Motor/vista3d.js) y la escena del modelo (EscenaVista3D.Json). CadLink la
//  escribe en LocalAppData y la abre en el WebView2, como la vista de las hojas (app.html).
//
//  COMO SE CARGA three.js. three.module.min.js y OrbitControls.js son MODULOS de JavaScript, y
//  OrbitControls importa «from 'three'», un nombre pelado que el navegador solo sabe resolver con un
//  mapa de importacion o un servidor. Una pagina abierta desde file:// no puede importar modulos de su
//  carpeta (Chromium lo bloquea por CORS), y NavigateToString no admite mas de 2 MB. Lo que se hace:
//
//    1. el texto de los dos modulos va en la pagina, en <script type="text/plain"> (el navegador no los
//       ejecuta: son datos);
//    2. el script del visor los convierte en URL blob: (URL.createObjectURL) y, en el de OrbitControls,
//       cambia «from 'three'» por la URL blob de three.js;
//    3. y los importa con import(), que con URL blob: si funciona desde file:// (probado en Chromium sin
//       pantalla: tools/prueba-memorias, seccion [30]).
//
//  Asi no hace falta mapear un host virtual (SetVirtualHostNameToFolderMapping), ni escribir los .js
//  junto a la pagina, ni que la version de los archivos coincida: todo viaja junto.
//
//  three.js es de sus autores, con licencia MIT (Motor/LICENCIA-THREEJS.txt, que va tambien dentro de la
//  pagina, como comentario). El visor sigue al de STRUCTURAL DESIGN (ver Motor/vista3d.js).
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>Escribe la página del visor 3D del modelo.</summary>
public static class PaginaVista3D
{
    private const string Prefijo = "CadLink.Memorias.Vista3D.Motor.";

    /// <summary>El texto de un archivo del motor (los que van dentro del ensamblado).</summary>
    /// <param name="nombre"><c>three.module.min.js</c>, <c>OrbitControls.js</c>,
    /// <c>vista3d.js</c> o <c>LICENCIA-THREEJS.txt</c>.</param>
    public static string Recurso(string nombre)
    {
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(Prefijo + nombre)
                      ?? throw new InvalidOperationException("Falta el recurso " + Prefijo + nombre);
        using var r = new StreamReader(s, Encoding.UTF8);
        return r.ReadToEnd();
    }

    /// <summary>La página completa, con la escena y el estado inicial.</summary>
    /// <param name="escenaJson">El de <see cref="EscenaVista3D.Json"/>.</param>
    /// <param name="estado">Tema, filtros y corte con que se abre.</param>
    public static string Html(string escenaJson, EstadoVista3D estado)
    {
        var oscuro = estado.Oscuro;
        var sb = new StringBuilder(800_000);

        sb.Append("<!DOCTYPE html>\n<html lang=\"es\">\n<head>\n<meta charset=\"utf-8\">\n");
        sb.Append("<title>Vista 3D del modelo</title>\n<!--\n  three.js r169 (https://threejs.org), incluido en esta página:\n\n");
        sb.Append(Comentario(Recurso("LICENCIA-THREEJS.txt")));
        sb.Append("\n  El visor sigue al de STRUCTURAL DESIGN (© 2026 Luis Maldonado de la Torre, licencia MIT;\n");
        sb.Append("  ver AGRADECIMIENTOS.md de CadLink).\n-->\n");
        sb.Append("<style>\n").Append(Estilo()).Append("</style>\n</head>\n");
        sb.Append("<body class=\"").Append(oscuro ? "oscuro" : "claro").Append("\">\n");
        sb.Append("<div id=\"v3d\"></div>\n");
        sb.Append("<canvas id=\"terna\" width=\"96\" height=\"96\"></canvas>\n");
        sb.Append("<div id=\"cubo-caja\"><canvas id=\"cubo\" width=\"118\" height=\"118\"></canvas>");
        sb.Append("<button id=\"casa\" type=\"button\" title=\"Vista inicial (isométrica de ETABS) y encuadrar\">&#8962;</button></div>\n");
        sb.Append("<div id=\"leyenda\"></div>\n<div id=\"info\" hidden></div>\n<div id=\"aviso\" hidden></div>\n");

        sb.Append("<script type=\"application/json\" id=\"escena\">").Append(escenaJson).Append("</script>\n");
        sb.Append("<script type=\"application/json\" id=\"estado\">").Append(EscenaVista3D.EstadoJson(estado)).Append("</script>\n");
        sb.Append("<script type=\"text/plain\" id=\"motor-three\">").Append(Crudo(Recurso("three.module.min.js"))).Append("</script>\n");
        sb.Append("<script type=\"text/plain\" id=\"motor-orbit\">").Append(Crudo(Recurso("OrbitControls.js"))).Append("</script>\n");
        sb.Append("<script id=\"vista3d-js\">\n").Append(Crudo(Recurso("vista3d.js"))).Append("\n</script>\n");
        sb.Append("</body>\n</html>\n");
        return sb.ToString();
    }

    /// <summary>El color del fondo de la vista en cada tema (el de STRUCTURAL DESIGN).</summary>
    /// <remarks>
    /// La App lo pone también como fondo del WebView2 antes de que cargue la página: sin eso, en el
    /// tema oscuro se ve un destello blanco cada vez que se abre el modelo.
    /// </remarks>
    public static (byte R, byte G, byte B) Fondo(bool oscuro) =>
        oscuro ? ((byte)0x15, (byte)0x19, (byte)0x1E) : ((byte)0xFF, (byte)0xFF, (byte)0xFF);

    /// <summary>
    /// Un texto que va dentro de un <c>&lt;script&gt;</c>: no puede llevar «&lt;/script» ni «&lt;!--».
    /// </summary>
    /// <remarks>
    /// Los archivos de three.js de hoy no los traen (lo comprueba la prueba), pero una versión nueva
    /// podría traerlos dentro de una cadena, y ahí cerraría el script a la mitad. Dentro de una cadena o
    /// de una expresión regular de JavaScript, «&lt;\/» y «&lt;\!» son lo mismo que «&lt;/» y «&lt;!».
    /// </remarks>
    public static string Crudo(string js) =>
        js.Replace("</script", "<\\/script", StringComparison.OrdinalIgnoreCase)
          .Replace("<!--", "<\\!--", StringComparison.Ordinal);

    private static string Comentario(string texto) =>
        string.Join("\n", texto.Replace("\r", string.Empty).Split('\n').Select(l => "  " + l.Replace("--", "-")));

    /// <summary>El estilo de la página, con los dos temas: el script cambia la clase del body.</summary>
    private static string Estilo()
    {
        static string Color((byte R, byte G, byte B) c) => $"#{c.R:x2}{c.G:x2}{c.B:x2}";

        // Los textos y los recuadros con la paleta de STRUCTURAL DESIGN, los mismos de Tema.cs:
        // --sb-bg, --sb-text, --sb-text-dim, --sb-panel y --sb-border de cada tema.
        return $$"""
            body.claro { --fondo: {{Color(Fondo(false))}}; --texto: #1f2328; --tenue: #6b7280; --panel: rgba(251,251,251,0.94); --borde: #dcdfe3; }
            body.oscuro { --fondo: {{Color(Fondo(true))}}; --texto: #e3e7ec; --tenue: #98a2ae; --panel: rgba(28,33,40,0.94); --borde: #343b45; }
            html, body { margin: 0; height: 100%; overflow: hidden; }
            body { background: var(--fondo); color: var(--texto); font: 12px "Segoe UI", Arial, sans-serif; user-select: none; }
            #v3d { position: absolute; inset: 0; }
            #v3d canvas { display: block; outline: none; }
            #terna { position: absolute; left: 6px; bottom: 6px; width: 96px; height: 96px; pointer-events: none; }
            #cubo-caja { position: absolute; right: 4px; top: 4px; width: 118px; height: 118px; }
            #cubo { width: 118px; height: 118px; opacity: 0.8; cursor: pointer; }
            #cubo-caja:hover #cubo { opacity: 1; }
            #casa { position: absolute; left: 0; top: 0; border: 0; background: transparent; color: var(--tenue);
                    font-size: 15px; line-height: 15px; padding: 1px 3px; cursor: pointer; }
            #casa:hover { color: #2f7bd6; }
            #leyenda { position: absolute; left: 10px; top: 8px; right: 130px; color: var(--tenue); font-size: 11px; pointer-events: none; }
            #info, #aviso { position: absolute; left: 10px; top: 28px; max-width: 360px; padding: 6px 9px; white-space: pre-line;
                            background: var(--panel); border: 1px solid var(--borde); border-radius: 4px; font-size: 11.5px; }
            [hidden] { display: none !important; }

            """;
    }
}
