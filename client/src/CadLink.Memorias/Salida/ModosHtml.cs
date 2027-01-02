using System.Globalization;
using System.Net;
using System.Text;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Macros;

namespace CadLink.Memorias.Salida;

// ============================================================================
//  LOS MODOS DE VIBRAR ANIMADOS EN LA VISTA DE LA HOJA (HTML, CSS Y SCRIPT)
//
//  Lo que en Excel hacen las macros de ModDibujo con la grafica GRAF_MODO (proyectar el modelo,
//  interpolar entre la posicion sin deformar y la deformada, girar la vista), aqui lo hace la pagina:
//  la estructura sin deformar en gris tenue y encima la deformada del modo, oscilando con
//  s = sen(fase) como en ModDibujo.Animar (la fase avanza 0.25 rad por cuadro, a CFG_VELOCIDAD
//  cuadros por segundo; la pagina pinta a la frecuencia de la pantalla y avanza la fase con el reloj).
//  El nudo que mas se mueve llega a λ·H de su lugar (CFG_FACTOR por la altura, como CalcularFactor).
//
//  EN UN LIENZO (canvas 2D) Y NO EN SVG. Cada cuadro mueve todos los nudos: en SVG son miles de
//  nodos del DOM con sus atributos cambiados 60 veces por segundo, y el pintor tendria que
//  reordenarlos; en el lienzo es borrar y trazar los caminos. Medido en Chromium sin pantalla con los
//  mismos elementos: con 2 100, los dos van a 60 cuadros por segundo, pero el script del SVG tarda
//  2.8 ms por cuadro y el del lienzo 0.6; con 19 000, el SVG da 1 cuadro por segundo y el lienzo 29.
//  Los botones, la lista y las cajas son HTML normal, y el lienzo lleva su aria-label.
//
//  LA VISTA. Ortografica con azimut y elevacion, como el diagrama de interaccion
//  (VistaDelDiagrama3D): hacia el ojo e = (cos β cos α, cos β sen α, sen β), a la derecha
//  (−sen α, cos α, 0) y arriba (−sen β cos α, −sen β sen α, cos β). Empieza como «Set 3D View» de
//  ETABS (planta 225°, elevacion 35°, la de STRUCTURAL DESIGN); planta, elevacion X (de frente, desde
//  −Y) y elevacion Y (desde +X) son vistas fijas. EL ENCUADRE (ronda 22: «el modelo sale chiquito en
//  medio del lienzo»): la caja en pantalla de los nudos que se dibujan (los de alguna barra o area; un
//  punto suelto no cuenta) y de la deformada del modo a ±λ·H llena el lienzo con su margen, centrada;
//  y el lienzo tiene el alto que pide el modelo a su ancho (de 300 a 620 px, sin pasar del 75 % de la
//  ventana). Antes se dejaba lugar para λ·H en las dos direcciones alrededor del centro de la caja 3D.
//  Se toma al abrir, cuando cambia el ancho del lienzo (la ventana o el panel: ResizeObserver), con
//  otro modo, con una vista fija, con Reiniciar, con otro factor y con doble clic, y al girar se
//  queda: el dibujo no «respira» mientras se gira. Arrastrar gira (0.4° por pixel), con el boton
//  derecho (o Mayus) lo mueve, y la rueda acerca hacia el cursor.
//
//  EL PINTOR. Muros y losas son poligonos rellenos (translucidos, con su borde) y las barras lineas,
//  pintados del mas lejano al mas cercano por la profundidad de la estructura sin deformar: la
//  deformada es chica junto al modelo, y asi el orden no cambia (no parpadea) mientras oscila. Una
//  barra que es borde de un area (la trabe en la orilla de una losa, la columna en la de un muro) va
//  justo despues de esa area, para que su relleno no la tape a medias. En un modelo de miles de
//  elementos, si los cuadros llegan a menos de 25 por segundo (cuenta lo que tarda el navegador en
//  pintar el lienzo), mientras anima las areas van sin relleno y en tres trazos, como
//  RELLENOS_EN_ANIMACION de la macro, y en pausa se rellenan; la pagina lo dice.
//
//  LOS BOTONES DEL LIBRO (Dibujar, Animar / Pausar, Reiniciar, Detener y los de girar de ModDibujo)
//  van dentro del recuadro, con los mandos, en lugar de los de la pagina que hacen lo mismo:
//  GeneradorApp no los pone arriba de la tarjeta con la clase «macro», asi que el script de la
//  pagina no los manda a la ventana (ni a Excel), y este script les da su accion aqui. Los demas
//  botones del libro (Conectar, Extraer modos) siguen como siempre.
//
//  LOS PARAMETROS DE LA HOJA. La animacion empieza con CFG_MODO_ANIMAR, CFG_FACTOR y CFG_VELOCIDAD;
//  si cambian (GeneradorApp.Valores manda {modos: {m, f, v}}), cambia lo que cambio. Lo que se elige
//  en la pagina no se escribe en el libro: es la vista, como girar.
//
//  Escrito desde cero para CadLink.
// ============================================================================

internal static class ModosHtml
{
    /// <summary>El id del recuadro en la pagina.</summary>
    public const string Id = "mv";

    /// <summary>La clave del modo, el factor y la velocidad de la hoja en GeneradorApp.Valores (no es el id de nada en la pagina).</summary>
    public const string Clave = "modos";

    /// <summary>La vista inicial: la de «Set 3D View» de ETABS (planta 225°, elevacion 35°).</summary>
    public const double AzimutInicial = 225;

    public const double ElevacionInicial = 35;

    /// <summary>Lo que giran las flechas, grados (las del diagrama de interaccion; en Excel son 30° y 10°).</summary>
    public const double PasoDeAzimut = 15;

    public const double PasoDeElevacion = 10;

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    // El orden de los botones de accion en los mandos y en las vistas.
    private static readonly string[] Mandos = { "dibujar", "animar", "detener", "reiniciar" };
    private static readonly string[] Giros = { "izq", "der", "sube", "baja" };

    private static string H(string? s) => WebUtility.HtmlEncode(s ?? string.Empty);

    /// <summary>
    /// Lo que hace aqui un boton de macro de ModDibujo, por el nombre de su macro («Boton_Animar»,
    /// «ModDibujo.Boton_Animar», «'Libro.xlsm'!Boton_Animar»): dibujar, animar, detener, reiniciar, izq,
    /// der, sube o baja; null si no es de los de la animacion (sigue como siempre).
    /// </summary>
    public static string? Accion(string macro)
    {
        var nombre = macro.Contains('!') ? macro[(macro.LastIndexOf('!') + 1)..] : macro;
        nombre = nombre.Contains('.') ? nombre[(nombre.LastIndexOf('.') + 1)..] : nombre;
        return nombre.Trim().ToUpperInvariant() switch
        {
            "BOTON_DIBUJAR" => "dibujar",
            "BOTON_ANIMAR" => "animar",
            "BOTON_DETENER" => "detener",
            "BOTON_REINICIAR" => "reiniciar",
            "BOTON_GIRARIZQUIERDA" => "izq",
            "BOTON_GIRARDERECHA" => "der",
            "BOTON_GIRARARRIBA" => "sube",
            "BOTON_GIRARABAJO" => "baja",
            _ => null,
        };
    }

    /// <summary>Lo que hace cada accion, para su globo.</summary>
    private static string Ayuda(string accion) => accion switch
    {
        "izq" => $"Girar a la izquierda (azimut +{N(PasoDeAzimut)}°)",
        "der" => $"Girar a la derecha (azimut −{N(PasoDeAzimut)}°)",
        "sube" => $"Ver desde más arriba (elevación +{N(PasoDeElevacion)}°)",
        "baja" => $"Ver desde más abajo (elevación −{N(PasoDeElevacion)}°)",
        "dibujar" => "Dibuja la deformada del modo, quieta, en su amplitud mayor",
        "animar" => "Anima la deformada o la pausa",
        "detener" => "Pausa la animación",
        _ => "Todo como al abrir la hoja: la vista 3D, el modo, el factor y la velocidad de la hoja, y la animación desde el principio",
    };

    /// <summary>
    /// Los botones de una accion: los del libro si la hoja los trae (su texto, y su macro en el globo;
    /// no van a la ventana ni a Excel: el script les da su accion aqui) o, si «propio», uno de la
    /// pagina. Los de girar llevan la flecha dibujada de lo que hacen (el libro les pone ◀ ▶ ⊕ ⊖, y ⊕
    /// ⊖ se leerian como acercar y alejar). El primero de cada accion lleva el id «mv-accion».
    /// </summary>
    private static void BotonesDe(StringBuilder sb, string accion, IReadOnlyList<BotonMacro> delLibro, bool propio, bool jugando, string? apagado,
        HashSet<string> ids)
    {
        var flecha = accion switch
        {
            "izq" => Flecha("M7,1 2,5 7,9Z"),
            "der" => Flecha("M3,1 8,5 3,9Z"),
            "sube" => Flecha("M1,7 5,2 9,7Z"),
            "baja" => Flecha("M1,3 5,8 9,3Z"),
            _ => null,
        };
        var ayuda = Ayuda(accion);
        var botones = delLibro.Where(m => Accion(m.Macro) == accion).Select(m => (BotonMacro?)m).ToList();

        if (botones.Count == 0 && propio)
        {
            botones.Add(null);
        }

        foreach (var m in botones)
        {
            sb.Append("<button type=\"button\" class=\"mv-b mv-accion").Append(flecha is not null ? " mv-flecha" : string.Empty)
              .Append(accion == "animar" ? " mv-principal" + (jugando ? " mv-jugando" : string.Empty) : string.Empty).Append('"')
              .Append(ids.Add(accion) ? " id=\"mv-" + accion + "\"" : string.Empty).Append(" data-mv=\"").Append(accion).Append('"');

            if (accion == "animar")
            {
                sb.Append(" aria-pressed=\"").Append(jugando ? "true" : "false").Append('"');
            }

            string globo;
            string contenido;

            if (m is null)
            {
                // El de la pagina: el de animar dice lo que hara (Pausar o Animar).
                sb.Append(accion == "animar" ? " data-propio=\"1\"" : string.Empty);
                globo = ayuda;
                contenido = flecha ?? H(accion switch { "animar" => jugando ? "Pausar" : "Animar", "dibujar" => "Dibujar", "detener" => "Detener", _ => "Reiniciar" });
            }
            else
            {
                var texto = Texto(m);
                sb.Append(" data-m=\"").Append(H(m.Nombre)).Append('"');
                globo = ayuda + ". Botón «" + texto + "» del libro (macro «" + m.Nombre + "»): aquí mueve la animación de CadLink, sin Excel.";
                contenido = flecha ?? H(texto);
            }

            sb.Append(apagado is null ? string.Empty : " disabled").Append(" title=\"").Append(H(apagado is null ? globo : globo + ". " + apagado))
              .Append("\" aria-label=\"").Append(H(ayuda)).Append("\">").Append(contenido).Append("</button>");
        }
    }

    private static string Texto(BotonMacro m) => string.IsNullOrWhiteSpace(m.Texto) ? m.Nombre : m.Texto.Trim();

    /// <summary>
    /// Lo de adentro del recuadro: la cabeza, los mandos, el lienzo, las vistas y las notas; o el aviso.
    /// «delLibro»: los botones de ModDibujo de la hoja, que van aqui, con los mandos, en lugar de los de
    /// la pagina que hacen lo mismo (GeneradorApp ya no los pone arriba de la tarjeta).
    /// </summary>
    public static string Contenido(ModosApp p, IReadOnlyList<BotonMacro> delLibro)
    {
        var sb = new StringBuilder(8 * 1024);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        sb.Append("<div class=\"mv-cabeza\"><span class=\"mv-titulo\">Modos de vibrar</span><span class=\"mv-sub\">");

        if (p.Datos is null)
        {
            sb.Append("Deformada animada</span></div><div class=\"mv-aviso\" id=\"mv-aviso\">").Append(H(p.Aviso)).Append("</div>");

            // Los botones del libro tambien estan: sin modelo solo señalan el aviso.
            if (delLibro.Count > 0)
            {
                sb.Append("<div class=\"mv-mandos\">");

                foreach (var accion in Mandos.Concat(Giros))
                {
                    BotonesDe(sb, accion, delLibro, propio: false, jugando: false, apagado: null, ids);
                }

                sb.Append("</div>");
            }

            Notas(sb, p);
            return sb.ToString();
        }

        var partes = new List<string> { Cuenta(p.Nudos, "nudo", "nudos") };

        if (p.Barras > 0)
        {
            partes.Add(Cuenta(p.Barras, "barra", "barras"));
        }

        if (p.Muros > 0)
        {
            partes.Add(Cuenta(p.Muros, "muro", "muros"));
        }

        if (p.Losas > 0)
        {
            partes.Add(Cuenta(p.Losas, "losa", "losas"));
        }

        var animados = p.ModosAnimados;
        partes.Add(animados == p.Modos.Count ? Cuenta(animados, "modo", "modos") : $"{animados.ToString(Inv)} de {Cuenta(p.Modos.Count, "modo", "modos")} animados");
        sb.Append(H(string.Join(" · ", partes))).Append("</span></div>");

        // Los mandos: el modo; dibujar, animar o pausar, detener y reiniciar (los del libro si los trae;
        // animar y reiniciar siempre estan); el factor y la velocidad.
        var actual = p.Modo is { } k ? p.Modos.FirstOrDefault(m => m.Indice == k) : null;
        var sinModo = actual is null ? "Ningún modo trae desplazamientos" : null;
        sb.Append("<div class=\"mv-mandos\"><label class=\"mv-campo\"><span class=\"mv-rot\">Modo</span><select id=\"mv-modo\" aria-label=\"Modo que se anima\"")
          .Append(animados == 0 ? " disabled" : string.Empty).Append('>');

        foreach (var m in p.Modos)
        {
            sb.Append("<option value=\"").Append(m.Indice.ToString(Inv)).Append('"').Append(m.Desplazamientos is null ? " disabled" : string.Empty)
              .Append(m.Indice == p.Modo ? " selected" : string.Empty).Append('>').Append(H(m.Etiqueta)).Append("</option>");
        }

        if (p.Modos.Count == 0)
        {
            sb.Append("<option>Sin modos guardados</option>");
        }

        sb.Append("</select></label>");

        foreach (var accion in Mandos)
        {
            BotonesDe(sb, accion, delLibro, propio: accion is "animar" or "reiniciar", jugando: actual is not null, accion == "reiniciar" ? null : sinModo, ids);
        }

        sb.Append("<label class=\"mv-campo\" title=\"El nudo que más se mueve se dibuja a λ veces la altura del modelo de su lugar (CFG_FACTOR")
          .Append(H(Entre(p.CeldaFactor))).Append(" en la hoja)\"><span class=\"mv-rot\">Factor λ</span><input id=\"mv-factor\" class=\"mv-caja\" type=\"number\" min=\"")
          .Append(N(ModosDeHoja.FactorMinimo)).Append("\" max=\"").Append(N(ModosDeHoja.FactorMaximo)).Append("\" step=\"0.01\" value=\"").Append(N(p.Factor))
          .Append("\" aria-label=\"Factor de la deformada\"></label>")
          .Append("<label class=\"mv-campo\" title=\"Cuadros por segundo de la macro: la fase avanza 0.25 rad por cuadro (CFG_VELOCIDAD")
          .Append(H(Entre(p.CeldaVelocidad))).Append(" en la hoja)\"><span class=\"mv-rot\">Velocidad</span><input id=\"mv-vel\" type=\"range\" min=\"1\" max=\"")
          .Append(N(ModosDeHoja.VelocidadMaxima)).Append("\" step=\"1\" value=\"").Append(N(Math.Round(p.Velocidad)))
          .Append("\" aria-label=\"Velocidad\"><span class=\"mv-num\" id=\"mv-vel-n\">").Append(N(Math.Round(p.Velocidad))).Append(" cuadros/s</span></label></div>");

        // El lienzo: el script le pone su tamaño.
        sb.Append("<div class=\"mv-lienzo\"><canvas id=\"mv-lienzo\" role=\"img\" aria-label=\"")
          .Append(H("Deformada animada " + (actual is null ? "de la estructura" : "del modo " + actual.Numero.ToString(Inv)) + " sobre la estructura sin deformar"))
          .Append("\"></canvas><span class=\"mv-estado\" id=\"mv-estado\"></span></div>");

        // Las vistas: girar con las flechas (las del libro si las trae) y las cuatro fijas.
        sb.Append("<div class=\"mv-vistas\"><span class=\"mv-rot\">Vista</span>");

        foreach (var accion in Giros)
        {
            BotonesDe(sb, accion, delLibro, propio: true, jugando: false, apagado: null, ids);
        }

        VistaBoton(sb, "mv-3d", "3D", $"La vista 3D de ETABS (planta {N(AzimutInicial)}°, elevación {N(ElevacionInicial)}°)");
        VistaBoton(sb, "mv-planta", "Planta", "Desde arriba: X a la derecha y Y hacia arriba");
        VistaBoton(sb, "mv-elevx", "Elevación X", "De frente, desde −Y: X a la derecha");
        VistaBoton(sb, "mv-elevy", "Elevación Y", "De lado, desde +X: Y a la derecha");
        sb.Append("<span class=\"mv-num\" id=\"mv-vista\">azimut ").Append(N(AzimutInicial)).Append("° · elevación ").Append(N(ElevacionInicial))
          .Append("°</span>").Append(SolidosHtml.Botones("mv", "mv-estilo")).Append("</div>");

        // Ronda 23: con «Extruido», de donde salen las secciones y los botones para leerlas (los corre CadLink, como los de SAP2000).
        sb.Append("<p class=\"mv-nota mv-secciones\" id=\"mv-secciones\" hidden><span id=\"mv-secciones-t\"></span> ")
          .Append("<button type=\"button\" class=\"macro mv-b\" data-m=\"").Append(H(MacrosDeCadLink.LeerSeccionesEtabs))
          .Append("\" title=\"Lee de ETABS (el modelo abierto) la sección de cada barra y el espesor de cada muro y losa; van en tu copia del libro, no en una hoja\">Leer secciones de ETABS</button> ")
          .Append("<button type=\"button\" class=\"macro mv-b\" data-m=\"").Append(H(MacrosDeCadLink.LeerSeccionesSap2000))
          .Append("\" title=\"Lo mismo del modelo abierto en SAP2000\">Leer secciones de SAP2000</button></p>");

        sb.Append("<p class=\"mv-info\" id=\"mv-info\">").Append(H(actual?.Descripcion ?? "Ningún modo trae desplazamientos: la estructura sin deformar.")).Append("</p>");
        sb.Append("<p class=\"mv-nota\" id=\"mv-escala\">").Append(H(Escala(p.Factor, p.Altura))).Append("</p>");

        // De los botones del libro se nombran los de texto; los de girar son «sus flechas».
        var nombrados = delLibro.Where(m => Accion(m.Macro) is "dibujar" or "animar" or "detener" or "reiniciar").Select(m => "«" + Texto(m) + "»").Distinct().ToList();
        var flechas = delLibro.Any(m => Accion(m.Macro) is "izq" or "der" or "sube" or "baja");
        var libro = nombrados.Count == 0 && !flechas ? string.Empty
            : " Los botones del libro (" + (nombrados.Count == 0 ? "sus flechas"
                : string.Join(", ", nombrados.Take(nombrados.Count - (flechas ? 0 : 1))) + (flechas ? " y sus flechas" : (nombrados.Count > 1 ? " y " : string.Empty) + nombrados[^1]))
              + ") mueven esta animación aquí, sin Excel.";
        sb.Append("<p class=\"mv-nota\">")
          .Append(H("Arrastra para girar (con el botón derecho o con Mayús, para mover), acerca con la rueda y encuadra con doble clic." + libro
                    + " Empieza con el modo, el factor y la velocidad de la hoja" + Parametros(p) + "; lo que elijas aquí no cambia el libro."))
          .Append("</p>");
        Notas(sb, p);
        return sb.ToString();
    }

    /// <summary>«λ = 0.1: el nudo que más se mueve se dibuja a 1.52 de su lugar (0.1 × 15.2, la altura del modelo).» (el script lo cambia con el factor).</summary>
    private static string Escala(double factor, double altura) =>
        $"λ = {N(factor)}: el nudo que más se mueve se dibuja a {(factor * altura).ToString("0.###", Inv)} de su lugar ({N(factor)} × {altura.ToString("0.###", Inv)}, la altura del modelo).";

    private static string Parametros(ModosApp p)
    {
        var celdas = new[] { (ModosDeHoja.NombreModo, p.CeldaModo), (ModosDeHoja.NombreFactor, p.CeldaFactor), (ModosDeHoja.NombreVelocidad, p.CeldaVelocidad) }
            .Where(x => x.Item2 is not null).Select(x => x.Item1 + " en " + x.Item2).ToList();
        return celdas.Count == 0 ? string.Empty : " (" + string.Join(", ", celdas) + ")";
    }

    private static void Notas(StringBuilder sb, ModosApp p)
    {
        foreach (var nota in p.Notas)
        {
            sb.Append("<p class=\"mv-nota\">").Append(H(nota)).Append("</p>");
        }
    }

    private static void VistaBoton(StringBuilder sb, string id, string contenido, string ayuda) =>
        sb.Append("<button type=\"button\" class=\"mv-b\" id=\"").Append(id).Append("\" title=\"").Append(H(ayuda)).Append("\" aria-label=\"").Append(H(ayuda))
          .Append("\">").Append(contenido).Append("</button>");

    /// <summary>Una flecha dibujada (un triangulo de 10 × 10 del color del boton): ◀ ▶ ▲ ▼ como letras dependen de la letra de la maquina.</summary>
    private static string Flecha(string trazo) =>
        "<svg class=\"mv-svg\" viewBox=\"0 0 10 10\" width=\"10\" height=\"10\" aria-hidden=\"true\"><path d=\"" + trazo + "\" fill=\"currentColor\"/></svg>";

    /// <summary>
    /// Los datos de la pagina: «d» los del modelo (ModosApp.Datos), «c» el modo, el factor y la
    /// velocidad de la hoja, «p» los colores del tema y «v» la vista inicial y los pasos. Va en el
    /// mismo script que las graficas (window.__modos), sin «&lt;/script&gt;» posible: son numeros y textos
    /// escritos por JsonSerializer, que escapa «&lt;».
    /// </summary>
    public static string Datos(ModosApp p, bool oscuro) =>
        "{\"d\":" + (p.Datos ?? "null") + ",\"c\":" + p.Configuracion + ",\"p\":" + Paleta(oscuro)
        + ",\"v\":{\"az\":" + N(AzimutInicial) + ",\"el\":" + N(ElevacionInicial) + ",\"paz\":" + N(PasoDeAzimut) + ",\"pel\":" + N(PasoDeElevacion) + "}"
        + Extruido(p) + "}";

    /// <summary>
    /// Ronda 23, lo de «Extruido»: «s» las medidas de cada barra y area del modelo de la pagina (SolidosHtml.Datos: las leidas de ETABS o
    /// SAP2000 o, si no, por tipo), «e» la escala de colores de la memoria (ModosEnTresD) y «es» lo escogido en el libro (o null).
    /// </summary>
    private static string Extruido(ModosApp p)
    {
        var e = ",\"e\":[" + string.Join(",", ModosEnTresD.Paradas.Select(x => "[" + N(x.T) + "," + x.C.R.ToString(Inv) + "," + x.C.G.ToString(Inv) + "," + x.C.B.ToString(Inv) + "]"))
                + "],\"es\":" + SolidosHtml.Escogido(p.Estilo);
        return ModosEnTresD.LeerModelo(p) is { } m
            ? e + ",\"s\":" + SolidosHtml.Datos(SeccionesDelModelo.Alinear(p.Secciones, m.Xyz, m.Barras, m.Areas), p.Secciones)
            : e;
    }

    /// <summary>
    /// Los colores del lienzo, los de STRUCTURAL DESIGN (desktop_app/src/index.css) del tema: el fondo
    /// (--sb-bg), la estructura sin deformar en gris tenue (--sb-border-strong en el claro; en el oscuro
    /// ese casi no se ve sobre el fondo, y va --sb-grid al 75 %), las barras de la
    /// deformada en el acento (--sb-brand), los muros (--sb-wall-conc con su borde --sb-wall-conc-stroke),
    /// las losas (--sb-slab con el borde --sb-concrete-line), el texto y los ejes X, Y y Z en rojo, verde
    /// y azul (--sb-acero-rojo, --sb-acero-verde, --sb-acero-azul), como la triada de ModDibujo.
    /// </summary>
    internal static string Paleta(bool oscuro) => oscuro
        ? "{\"fondo\":\"#15191e\",\"original\":\"rgba(111,122,137,0.75)\",\"barra\":\"#5b86c4\",\"muro\":\"rgba(100,112,128,0.62)\",\"muroBorde\":\"#94a3b8\","
          + "\"losa\":\"rgba(37,43,51,0.62)\",\"losaBorde\":\"rgba(170,179,191,0.55)\",\"texto\":\"#e3e7ec\",\"tenue\":\"#98a2ae\","
          + "\"x\":\"#ff5a5a\",\"y\":\"#4fcf73\",\"z\":\"#6f9bff\"}"
        : "{\"fondo\":\"#ffffff\",\"original\":\"#c3c8cf\",\"barra\":\"#1c3557\",\"muro\":\"rgba(142,153,166,0.55)\",\"muroBorde\":\"#5b6675\","
          + "\"losa\":\"rgba(233,234,237,0.62)\",\"losaBorde\":\"rgba(75,85,99,0.45)\",\"texto\":\"#1f2328\",\"tenue\":\"#6b7280\","
          + "\"x\":\"#d11f1f\",\"y\":\"#1a8f3a\",\"z\":\"#1f4fd1\"}";

    /// <summary>Lo de la pagina para la animacion, con la paleta de STRUCTURAL DESIGN del tema (los mismos pares que usa el resto de la pagina).</summary>
    public static string Css(bool oscuro)
    {
        var tarjeta = oscuro ? "#15191e" : "#ffffff";        // --sb-bg
        var borde = oscuro ? "#343b45" : "#dcdfe3";          // --sb-border
        var bordeFuerte = oscuro ? "#4a5360" : "#c3c8cf";    // --sb-border-strong
        var texto = oscuro ? "#e3e7ec" : "#1f2328";          // --sb-text
        var tenue = oscuro ? "#98a2ae" : "#6b7280";          // --sb-text-dim
        var marca = oscuro ? "#5b86c4" : "#1c3557";          // --sb-brand
        var phi = oscuro ? "#cbd5e1" : "#334155";            // --sb-phi
        var aviso = oscuro ? "background:#3a300f;color:#ffe69c;border:1px solid #6b5a1e;" : "background:#fff3cd;color:#664d03;border:1px solid #ffe69c;";
        return $@"
.modos{{margin:4px 0 12px 0;}}
.mv-cabeza{{margin:0 0 6px 0;}}
.mv-titulo{{font-weight:600;}}
.mv-sub{{color:{tenue};margin-left:8px;font-size:12px;}}
.mv-mandos,.mv-vistas{{display:flex;flex-wrap:wrap;gap:6px 10px;align-items:center;margin:6px 0;}}
.mv-campo{{display:flex;align-items:center;gap:6px;}}
.mv-rot{{color:{tenue};}}
.mv-campo select{{font:inherit;padding:3px 6px;border:1px solid {bordeFuerte};border-radius:5px;background:{tarjeta};color:{texto};max-width:360px;}}
.mv-caja{{font:inherit;width:72px;padding:3px 6px;border:1px solid {bordeFuerte};border-radius:5px;background:{tarjeta};color:{texto};}}
.mv-campo input[type=range]{{width:110px;accent-color:{marca};}}
.mv-b{{font:inherit;font-size:12px;min-width:30px;padding:3px 9px;border:1px solid {phi};border-radius:5px;background:{tarjeta};color:{phi};cursor:pointer;}}
.mv-b:hover:not(:disabled){{background:{phi};color:{tarjeta};}}
.mv-b:disabled{{opacity:.4;cursor:default;}}
.mv-b.mv-principal{{border-color:{marca};color:{marca};}}
.mv-b.mv-principal.mv-jugando{{background:{marca};color:#fff;}}
.mv-b.mv-principal:hover:not(:disabled){{background:{marca};color:#fff;}}
.mv-b .mv-svg{{display:inline-block;vertical-align:-1px;}}
.mv-num{{color:{tenue};font-variant-numeric:tabular-nums;}}
.mv-lienzo{{position:relative;border:1px solid {borde};border-radius:6px;overflow:hidden;background:{tarjeta};}}
.mv-lienzo canvas{{display:block;width:100%;touch-action:none;cursor:grab;}}
.mv-lienzo canvas.mv-arrastre{{cursor:grabbing;}}
.mv-estado{{position:absolute;right:8px;top:6px;font-size:11.5px;color:{tenue};pointer-events:none;}}
.mv-info{{margin:4px 0 2px 0;font-weight:600;}}
.mv-nota{{color:{tenue};font-size:11.5px;margin:3px 0 0 0;}}
.mv-aviso{{{aviso}border-radius:6px;padding:8px 10px;}}
.mv-aviso.mv-atencion{{outline:2px solid {marca};}}
.mv-secciones .mv-b{{margin-left:4px;}}
" + SolidosHtml.Css("mv", oscuro) + "\n";
    }

    private static string Cuenta(int n, string uno, string varios) =>
        n.ToString("#,0", Inv).Replace(",", "\u00A0", StringComparison.Ordinal) + " " + (n == 1 ? uno : varios);

    private static string Entre(string? celda) => celda is null ? string.Empty : ", " + celda;

    /// <summary>Un numero como lo escribe la pagina: hasta 6 decimales, punto decimal y sin «-0».</summary>
    private static string N(double v)
    {
        var r = Math.Round(v, 6);
        return (r == 0 ? 0 : r).ToString("0.######", Inv);
    }

    /// <summary>
    /// El script de la animacion: va despues del de la pagina (que ya puso window.cadlink y los
    /// manejadores de los botones .macro) y solo en la pagina que trae los modos.
    /// </summary>
    public const string Script = @"<script>
(function(){
  // ---- Los modos de vibrar animados (ModosDeHoja y ModosHtml): la estructura sin deformar en gris
  // tenue y la deformada del modo oscilando, en un lienzo, con la vista del diagrama de interaccion.
  var M=window.__modos, caja=document.getElementById('mv');
  if(!M||!caja) return;
  function $(id){ return document.getElementById(id); }
  var D=M.d, P=M.p, V=M.v, hoja=M.c||{};
  var botones=document.querySelectorAll('button.mv-accion');
  if(!D){
    // Sin modelo: los botones del libro solo señalan el aviso (no hay nada que mover).
    var av=$('mv-aviso');
    for(var i0=0;i0<botones.length;i0++) botones[i0].onclick=function(){ if(av){ av.classList.add('mv-atencion'); setTimeout(function(){ av.classList.remove('mv-atencion'); },900); } };
    return;
  }
  var lienzo=$('mv-lienzo'), ctx=lienzo&&lienzo.getContext?lienzo.getContext('2d'):null;
  var selModo=$('mv-modo'), cajaFactor=$('mv-factor'), cajaVel=$('mv-vel'), velN=$('mv-vel-n');
  var info=$('mv-info'), escala=$('mv-escala'), vistaTxt=$('mv-vista'), estado=$('mv-estado');
  var PASO=0.25, GPX=0.4, ZMIN=0.3, ZMAX=12, MARGEN=22, MUCHOS=4000;
  function reloj(){ return window.performance&&performance.now?performance.now():Date.now(); }
  var pedirCuadro=window.requestAnimationFrame?function(f){ return window.requestAnimationFrame(f); }:function(f){ return setTimeout(function(){ f(reloj()); },16); };
  function limita(v,a,b){ return v<a?a:v>b?b:v; }
  function norm(a){ a=a%360; return a<0?a+360:a; }
  function num(v,dec){ var r=Math.round(v*Math.pow(10,dec))/Math.pow(10,dec); return (r===0?0:r).toString(); }

  // ---- El modelo: nudos, barras, areas (1 muro o 0 losa, cuantos vertices y sus indices).
  var X=D.n, nN=X.length/3, B=D.b, nB=B.length/2, A=[];
  for(var i=0;i<D.a.length;){ var nv=D.a[i+1]; A.push({m:D.a[i]===1, v:D.a.slice(i+2,i+2+nv)}); i+=2+nv; }
  var nA=A.length;
  var c0=[0,0,0], lo=[Infinity,Infinity,Infinity], hi=[-Infinity,-Infinity,-Infinity];
  for(i=0;i<nN;i++) for(var d=0;d<3;d++){ var x=X[3*i+d]; if(x<lo[d]) lo[d]=x; if(x>hi[d]) hi[d]=x; }
  for(d=0;d<3;d++) c0[d]=nN?(lo[d]+hi[d])/2:0;
  var radio=0; for(i=0;i<nN;i++){ var r2=0; for(d=0;d<3;d++){ var q=X[3*i+d]-c0[d]; r2+=q*q; } if(r2>radio) radio=r2; }
  radio=Math.sqrt(radio)||1;
  // Los nudos que se dibujan (los de alguna barra o area): un punto suelto lejos (una referencia del modelo) no achica el dibujo.
  var usados=[], marca=new Uint8Array(nN);
  for(i=0;i<D.b.length;i++) marca[D.b[i]]=1;
  A.forEach(function(a){ for(var j=0;j<a.v.length;j++) marca[a.v[j]]=1; });
  for(i=0;i<nN;i++) if(marca[i]) usados.push(i);
  if(!usados.length) for(i=0;i<nN;i++) usados.push(i);
  // Las barras que son borde de un area: van justo despues de ella en el pintor.
  var bordes={};
  A.forEach(function(a,k){ for(var j=0;j<a.v.length;j++){ var p=a.v[j], q=a.v[(j+1)%a.v.length], c=p<q?p+','+q:q+','+p; (bordes[c]=bordes[c]||[]).push(k); } });
  var vecinas=new Array(nB);
  for(var b=0;b<nB;b++){ var p=B[2*b], q2=B[2*b+1]; vecinas[b]=bordes[p<q2?p+','+q2:q2+','+p]||null; }

  // ---- «Líneas / Extruido» (ronda 23, SolidosHtml): los prismas y las placas se arman la primera vez que se piden; el color de
  // cada cara es el |u| del modo en sus nudos (la escala de la memoria).
  var CS=window.CadLinkSolidos, estilo=CS?CS.escogido(M.es):'lineas', SOL=null, magModo=null, mag=new Float64Array(nN);
  var btEstilo=document.querySelectorAll('#mv-estilo [data-estilo]'), notaSec=$('mv-secciones'), textoSec=$('mv-secciones-t');
  function colorDe(t){ var Es=M.e||[[0,40,70,200],[1,215,40,30]]; t=t<0?0:t>1?1:t; for(var k2=1;k2<Es.length;k2++){ if(t<=Es[k2][0]){ var f=(t-Es[k2-1][0])/(Es[k2][0]-Es[k2-1][0]); return [Math.round(Es[k2-1][1]+(Es[k2][1]-Es[k2-1][1])*f),Math.round(Es[k2-1][2]+(Es[k2][2]-Es[k2-1][2])*f),Math.round(Es[k2-1][3]+(Es[k2][3]-Es[k2-1][3])*f)]; } } var u=Es[Es.length-1]; return [u[1],u[2],u[3]]; }
  function solidos(){ if(!SOL&&CS&&M.s) SOL=CS.Solidos(CS.armar(X,B,A,M.s.b,M.s.a),colorDe,24); return SOL; }
  function extruido(){ return estilo==='extruido'&&!!solidos(); }
  function colores(){
    if(magModo===E.modo) return; magModo=E.modo;
    var dd=E.modo!=null?D.d[E.modo]:null;
    for(var n0=0;n0<nN;n0++){ mag[n0]=dd?Math.sqrt(dd[3*n0]*dd[3*n0]+dd[3*n0+1]*dd[3*n0+1]+dd[3*n0+2]*dd[3*n0+2])/1000:0; }
    SOL.colores(mag);
  }

  // ---- El estado: el de la hoja al abrir (o al pulsar Reiniciar).
  var E={};
  function inicial(){
    E.modo=hoja.m; E.factor=hoja.f||0.1; E.vel=hoja.v||25; E.az=V.az; E.el=V.el; E.zoom=1; E.dx=0; E.dy=0; E.fase=0;
    E.jugando=E.modo!=null&&!!D.d[E.modo];
  }
  inicial();
  var ultimaHoja={m:hoja.m,f:hoja.f,v:hoja.v};

  // ---- El lienzo y la camara.
  var W=760, H=460, dpr=1, k=1, k0=1, ox=0, oy=0, CX=0, CY=0, cam=null, sucia=true, porEncuadrar=true, ligero=false, lento=0;
  var sx0=new Float64Array(nN), sy0=new Float64Array(nN), pz=new Float64Array(nN), sx=new Float64Array(nN), sy=new Float64Array(nN);
  var orden=[], prof=new Float64Array(nA+nB);
  function medir(){
    if(!lienzo) return;
    W=Math.max(320,(lienzo.parentNode&&lienzo.parentNode.clientWidth)||lienzo.clientWidth||760);
    // El alto, el que pide el modelo en la vista 3D a ese ancho (su caja en pantalla), sin pasar de 620 ni del 75 % de la ventana.
    var c=cajaEnPantalla(V.az,V.el,null,0), alto=window.innerHeight?Math.max(340,0.75*window.innerHeight):620;
    H=Math.round(limita((W-2*MARGEN)*(c.h/(c.w||1))+2*MARGEN,300,Math.min(620,alto)));
    dpr=window.devicePixelRatio||1;
    lienzo.width=Math.round(W*dpr); lienzo.height=Math.round(H*dpr);
    if(lienzo.style){ lienzo.style.height=H+'px'; }
    sucia=true; porEncuadrar=true;
  }
  function camara(){
    var a=E.az*Math.PI/180, e=E.el*Math.PI/180, sa=Math.sin(a), ca=Math.cos(a), se=Math.sin(e), ce=Math.cos(e);
    cam={rx:-sa,ry:ca,ux:-se*ca,uy:-se*sa,uz:ce,ex:ce*ca,ey:ce*sa,ez:se};
    if(porEncuadrar){ encuadrar(); porEncuadrar=false; }
    k=k0*E.zoom; ox=W/2+E.dx-k*CX; oy=H/2+E.dy-k*CY;
  }
  // La caja en pantalla (sin escala) de los nudos que se dibujan con una vista, y la deformada de un modo a ±amp.
  function cajaEnPantalla(az,el,dd,amp){
    var a=az*Math.PI/180, e=el*Math.PI/180, sa=Math.sin(a), ca=Math.cos(a), se=Math.sin(e), ce=Math.cos(e);
    var rx=-sa, ry=ca, ux=-se*ca, uy=-se*sa, uz=ce, x0=Infinity, x1=-Infinity, y0=Infinity, y1=-Infinity;
    var veces=dd&&amp?[0,1,-1]:[0];
    for(var t=0;t<usados.length;t++){
      var i=usados[t];
      for(var q=0;q<veces.length;q++){
        var f=veces[q]*amp, x=X[3*i]-c0[0], y=X[3*i+1]-c0[1], z=X[3*i+2]-c0[2];
        if(f){ x+=f*dd[3*i]; y+=f*dd[3*i+1]; z+=f*dd[3*i+2]; }
        var px=x*rx+y*ry, py=-(x*ux+y*uy+z*uz);
        if(px<x0) x0=px; if(px>x1) x1=px; if(py<y0) y0=py; if(py>y1) y1=py;
      }
    }
    if(!(x1>=x0)){ x0=y0=-radio; x1=y1=radio; }
    return {x0:x0,x1:x1,y0:y0,y1:y1,w:x1-x0,h:y1-y0};
  }
  // La escala que hace caber el modelo y la deformada del modo (de −λ·H a +λ·H) en esta vista, con su caja en pantalla
  // centrada en el lienzo (antes se centraba el centro de la caja 3D y se dejaba lugar para λ·H a cada lado en las dos
  // direcciones: el modelo quedaba chico en medio del lienzo). Se toma al abrir, al cambiar el tamaño del lienzo, con otro
  // modo, con las vistas fijas, con Reiniciar, con otro factor y con doble clic; al girar se queda (el dibujo no respira
  // mientras se gira, como en ETABS).
  function encuadrar(){
    var dd=E.modo!=null?D.d[E.modo]:null, c=cajaEnPantalla(E.az,E.el,dd,dd?E.factor*D.h/1000:0);
    k0=Math.min((W-2*MARGEN)/(c.w||1),(H-2*MARGEN)/(c.h||1));
    if(!(k0>0&&isFinite(k0))){ k0=(Math.min(W,H)/2-MARGEN)/radio; CX=0; CY=0; return; }
    CX=(c.x0+c.x1)/2; CY=(c.y0+c.y1)/2;
  }
  // La estructura sin deformar en pantalla, su profundidad y el orden del pintor (del mas lejano al mas cercano).
  function proyectarSin(){
    camara();
    for(var i=0;i<nN;i++){
      var x=X[3*i]-c0[0], y=X[3*i+1]-c0[1], z=X[3*i+2]-c0[2];
      sx0[i]=ox+k*(x*cam.rx+y*cam.ry); sy0[i]=oy-k*(x*cam.ux+y*cam.uy+z*cam.uz); pz[i]=-(x*cam.ex+y*cam.ey+z*cam.ez);
    }
    var eps=1e-6*radio;
    for(var a=0;a<nA;a++){ var vs=A[a].v, s=0; for(var j=0;j<vs.length;j++) s+=pz[vs[j]]; prof[a]=s/vs.length; }
    for(var b=0;b<nB;b++){
      var pb=(pz[B[2*b]]+pz[B[2*b+1]])/2, vc=vecinas[b];
      if(vc) for(var t=0;t<vc.length;t++) if(prof[vc[t]]-eps<pb) pb=prof[vc[t]]-eps;
      prof[nA+b]=pb;
    }
    orden=new Array(nA+nB); for(var e=0;e<nA+nB;e++) orden[e]=e;
    orden.sort(function(p,q){ return prof[q]-prof[p]||p-q; });
    // Con «Extruido»: los vertices de los solidos en pantalla, que caras se ven, su luz y su orden (solo cuando cambia la vista).
    if(extruido()) SOL.vista(cam,k);
    sucia=false;
  }

  // ---- Un cuadro: la deformada con s = sen(fase), como ModDibujo.Animar.
  var cuadros=0, tCuadro=0;
  function dibujar(){
    if(!ctx) return;
    var t0=reloj();
    if(sucia) proyectarSin();
    var dd=E.modo!=null?D.d[E.modo]:null, s=Math.sin(E.fase), amp=dd?E.factor*D.h*s/1000:0;
    for(var i=0;i<nN;i++){
      var x=X[3*i]-c0[0], y=X[3*i+1]-c0[1], z=X[3*i+2]-c0[2];
      if(dd){ x+=amp*dd[3*i]; y+=amp*dd[3*i+1]; z+=amp*dd[3*i+2]; }
      sx[i]=ox+k*(x*cam.rx+y*cam.ry); sy[i]=oy-k*(x*cam.ux+y*cam.uy+z*cam.uz);
    }
    var sinRelleno=ligero&&E.jugando;
    ctx.setTransform(dpr,0,0,dpr,0,0);
    ctx.clearRect(0,0,W,H);
    ctx.fillStyle=P.fondo; ctx.fillRect(0,0,W,H);
    // Las uniones y puntas redondas se ven mejor; en un modelo grande, mientras anima, las rectas se
    // pintan casi el doble de rapido (medido en Chromium: de 17 a 29 cuadros por segundo con 19 000 elementos).
    ctx.lineJoin=sinRelleno?'miter':'round'; ctx.lineCap=sinRelleno?'butt':'round';
    // La estructura sin deformar, en gris tenue, debajo de todo: un solo trazo. Cada area se cierra
    // volviendo a su primer vertice y no con closePath, que en un camino tan largo tarda (en Chromium
    // recorre el camino: con 4 000 areas eran 360 ms por cuadro).
    ctx.beginPath();
    for(var b=0;b<nB;b++){ ctx.moveTo(sx0[B[2*b]],sy0[B[2*b]]); ctx.lineTo(sx0[B[2*b+1]],sy0[B[2*b+1]]); }
    for(var a=0;a<nA;a++){ var vs=A[a].v; ctx.moveTo(sx0[vs[0]],sy0[vs[0]]); for(var j=1;j<vs.length;j++) ctx.lineTo(sx0[vs[j]],sy0[vs[j]]); ctx.lineTo(sx0[vs[0]],sy0[vs[0]]); }
    ctx.strokeStyle=P.original; ctx.lineWidth=1; ctx.stroke();
    // Con «Extruido», la deformada son los solidos sombreados (sin bordes mientras anima un modelo grande) y su escala de colores.
    if(extruido()){
      colores();
      var grande=E.jugando&&SOL.visibles()>6000; SOL.dibujar(ctx,sx,sy,!grande,grande);
      CS.leyenda(ctx,colorDe,W-52,34,Math.min(120,H-80),'|u|',P.texto);
      ejes(); cuadros++; tCuadro=reloj()-t0;
      return;
    }
    // La deformada, del mas lejano al mas cercano: las barras seguidas van en un solo trazo. Sin
    // rellenos (un modelo grande mientras anima) el orden no importa: tres trazos, losas, muros y barras.
    var enBarras=false;
    function trazarBarras(){ if(enBarras){ ctx.strokeStyle=P.barra; ctx.lineWidth=1.7; ctx.stroke(); enBarras=false; } }
    if(sinRelleno){
      for(var q=0;q<2;q++){
        ctx.beginPath();
        for(a=0;a<nA;a++){ if(A[a].m!==(q===1)) continue; vs=A[a].v; ctx.moveTo(sx[vs[0]],sy[vs[0]]); for(j=1;j<vs.length;j++) ctx.lineTo(sx[vs[j]],sy[vs[j]]); ctx.lineTo(sx[vs[0]],sy[vs[0]]); }
        ctx.strokeStyle=q===1?P.muroBorde:P.losaBorde; ctx.lineWidth=q===1?1:0.8; ctx.stroke();
      }
      ctx.beginPath();
      for(b=0;b<nB;b++){ ctx.moveTo(sx[B[2*b]],sy[B[2*b]]); ctx.lineTo(sx[B[2*b+1]],sy[B[2*b+1]]); }
      enBarras=true; trazarBarras();
    }
    for(var o=0;!sinRelleno&&o<orden.length;o++){
      var e=orden[o];
      if(e>=nA){
        if(!enBarras){ ctx.beginPath(); enBarras=true; }
        var bb=e-nA; ctx.moveTo(sx[B[2*bb]],sy[B[2*bb]]); ctx.lineTo(sx[B[2*bb+1]],sy[B[2*bb+1]]);
        continue;
      }
      trazarBarras();
      var ar=A[e], v=ar.v;
      ctx.beginPath(); ctx.moveTo(sx[v[0]],sy[v[0]]); for(j=1;j<v.length;j++) ctx.lineTo(sx[v[j]],sy[v[j]]); ctx.closePath();
      ctx.fillStyle=ar.m?P.muro:P.losa; ctx.fill();
      ctx.strokeStyle=ar.m?P.muroBorde:P.losaBorde; ctx.lineWidth=ar.m?1:0.8; ctx.stroke();
    }
    trazarBarras();
    ejes();
    cuadros++;
    tCuadro=reloj()-t0;
  }
  // Un modelo grande que no se alcanza a pintar (los cuadros llegan a menos de 25 por segundo,
  // contando lo que tarda el navegador en pintar el lienzo): mientras anima, las areas sin relleno,
  // como la macro. Solo con miles de elementos, despues de los primeros 60 cuadros y con 30 lentos
  // seguidos: unos cuadros lentos al cargar la pagina, o con la ventana ocupada, no cuentan.
  var vistos=0;
  function medirPaso(dt){
    if(ligero||!E.jugando||nA+nB<MUCHOS||++vistos<=60) return;
    lento=dt>40?lento+1:0;
    if(lento>=30){ ligero=true; if(estado) estado.textContent='Modelo grande: mientras anima, muros y losas van sin relleno (en pausa, con relleno)'; }
  }
  // La triada X, Y, Z de la esquina, como en ModDibujo y en ETABS.
  function ejes(){
    var x0=34, y0=H-30, L=26, ej=[[1,0,0,P.x,'X'],[0,1,0,P.y,'Y'],[0,0,1,P.z,'Z']];
    ctx.font='bold 11px Segoe UI, Arial, sans-serif'; ctx.textAlign='center'; ctx.textBaseline='middle';
    for(var i=0;i<3;i++){
      var u=ej[i], dx=u[0]*cam.rx+u[1]*cam.ry, dy=-(u[0]*cam.ux+u[1]*cam.uy+u[2]*cam.uz), l=Math.sqrt(dx*dx+dy*dy);
      ctx.strokeStyle=u[3]; ctx.fillStyle=u[3]; ctx.lineWidth=1.6;
      if(l<0.12){ ctx.beginPath(); ctx.arc(x0,y0,3.2,0,2*Math.PI); ctx.stroke(); ctx.fillText(u[4],x0+9,y0-9); continue; }
      var px=x0+dx*L, py=y0+dy*L, ux=dx/l, uy=dy/l;
      ctx.beginPath(); ctx.moveTo(x0,y0); ctx.lineTo(px,py); ctx.stroke();
      ctx.beginPath(); ctx.moveTo(px+ux*5,py+uy*5); ctx.lineTo(px-uy*3.2,py+ux*3.2); ctx.lineTo(px+uy*3.2,py-ux*3.2); ctx.closePath(); ctx.fill();
      ctx.fillText(u[4],x0+dx*(L+12),y0+dy*(L+12));
    }
  }

  // ---- La animacion: la fase avanza 0.25 rad por cuadro de la macro (E.vel cuadros por segundo), con el reloj.
  var pedido=0, ultimo=null;
  function cuadro(t){
    pedido=0;
    if(E.jugando){ if(ultimo!==null){ E.fase=(E.fase+PASO*E.vel*limita((t-ultimo)/1000,0,0.25))%(2*Math.PI); medirPaso(t-ultimo); } ultimo=t; }
    dibujar();
    if(E.jugando) pedido=pedirCuadro(cuadro);
  }
  function pedir(){ if(!pedido) pedido=pedirCuadro(cuadro); }
  function jugar(si){
    E.jugando=!!si&&E.modo!=null&&!!D.d[E.modo]; ultimo=null;
    // Los de animar: el de la pagina dice lo que hara; el del libro («Animar / Pausar») se ve oprimido mientras anima.
    for(var i=0;i<botones.length;i++){
      var bt=botones[i]; if(bt.dataset.mv!=='animar') continue;
      if(bt.dataset.propio) bt.textContent=E.jugando?'Pausar':'Animar';
      if(E.jugando) bt.classList.add('mv-jugando'); else bt.classList.remove('mv-jugando');
      if(bt.setAttribute) bt.setAttribute('aria-pressed',E.jugando?'true':'false');
    }
    pedir();
  }

  // ---- Lo que se ve: el modo, el factor, la velocidad y la vista en la pagina.
  function mostrar(){
    var t=D.i[E.modo]; if(info) info.textContent=t||'Ningún modo trae desplazamientos: la estructura sin deformar.';
    if(selModo&&E.modo!=null) selModo.value=String(E.modo);
    if(cajaFactor&&document.activeElement!==cajaFactor) cajaFactor.value=num(E.factor,4);
    if(cajaVel) cajaVel.value=String(Math.round(E.vel));
    if(velN) velN.textContent=Math.round(E.vel)+' cuadros/s';
    if(escala) escala.textContent='λ = '+num(E.factor,4)+': el nudo que más se mueve se dibuja a '+num(E.factor*D.h,3)+' de su lugar ('+num(E.factor,4)+' × '+num(D.h,3)+', la altura del modelo).';
    if(lienzo&&lienzo.setAttribute) lienzo.setAttribute('aria-label',(E.modo!=null&&t?'Deformada animada del '+t.split(' · ')[0].toLowerCase():'La estructura')+' sobre la estructura sin deformar');
    vista();
  }
  function vista(){
    if(vistaTxt) vistaTxt.textContent='azimut '+num(norm(E.az),1)+'° · elevación '+num(E.el,1)+'°';
    sucia=true; pedir();
  }
  function girar(daz,del){ E.az=norm(E.az+daz); E.el=limita(E.el+del,-90,90); vista(); }
  function fija(az,el){ E.az=az; E.el=el; E.zoom=1; E.dx=0; E.dy=0; porEncuadrar=true; vista(); }
  function modo(m){ if(m!=null&&D.d[m]){ if(m!==E.modo){ E.zoom=1; E.dx=0; E.dy=0; porEncuadrar=true; } E.modo=m; if(!E.jugando) E.fase=Math.PI/2; } mostrar(); }
  function factor(f){ if(f>0&&isFinite(f)){ var n=limita(f,0.01,2); if(n!==E.factor){ E.factor=n; porEncuadrar=true; } } mostrar(); }
  function velocidad(v){ if(v>0&&isFinite(v)){ E.vel=limita(v,1,60); } mostrar(); }

  // Lo que hacen los botones (los del libro, de ModDibujo, y los de la pagina) aqui.
  var acciones={
    dibujar:function(){ E.fase=Math.PI/2; jugar(false); },
    animar:function(){ jugar(!E.jugando); },
    detener:function(){ jugar(false); },
    reiniciar:function(){ inicial(); ligero=false; lento=0; porEncuadrar=true; if(estado) estado.textContent=''; mostrar(); jugar(E.jugando); },
    izq:function(){ girar(V.paz,0); }, der:function(){ girar(-V.paz,0); },
    sube:function(){ girar(0,V.pel); }, baja:function(){ girar(0,-V.pel); }
  };
  for(var m0=0;m0<botones.length;m0++) (function(bt){ bt.onclick=function(){ var f=acciones[bt.dataset.mv]; if(f) f(); }; })(botones[m0]);
  function al(id,f){ var el=$(id); if(el) el.onclick=f; }
  al('mv-3d',function(){ fija(V.az,V.el); }); al('mv-planta',function(){ fija(270,90); });
  al('mv-elevx',function(){ fija(270,0); }); al('mv-elevy',function(){ fija(0,0); });
  // «Líneas» o «Extruido»: se recuerda en esta computadora y en la copia del libro (la memoria lo sigue).
  function ponerEstilo(v,guardar){
    estilo=v==='extruido'?'extruido':'lineas';
    if(CS) CS.marcar(btEstilo,estilo);
    if(notaSec) notaSec.hidden=estilo!=='extruido';
    if(textoSec&&M.s) textoSec.textContent=M.s.t;
    if(guardar&&CS) CS.recordar(estilo);
    sucia=true; pedir();
  }
  for(var e0=0;e0<btEstilo.length;e0++) (function(bt){ bt.onclick=function(){ ponerEstilo(bt.dataset.estilo,true); }; })(btEstilo[e0]);
  ponerEstilo(estilo,false);
  if(selModo) selModo.onchange=function(){ modo(+selModo.value); };
  if(cajaFactor){ cajaFactor.onchange=function(){ factor(parseFloat(String(cajaFactor.value).replace(',','.'))); }; cajaFactor.oninput=cajaFactor.onchange; }
  if(cajaVel){ cajaVel.oninput=function(){ velocidad(+cajaVel.value); }; cajaVel.onchange=cajaVel.oninput; }

  // ---- El raton: arrastrar gira (el derecho o con Mayus mueve) y la rueda acerca hacia el cursor.
  var arr=null;
  if(lienzo&&lienzo.addEventListener){
    lienzo.addEventListener('pointerdown',function(ev){ arr={x:ev.clientX,y:ev.clientY,mover:ev.button!==0||ev.shiftKey}; if(lienzo.setPointerCapture) try{ lienzo.setPointerCapture(ev.pointerId); }catch(e){} lienzo.classList.add('mv-arrastre'); if(ev.preventDefault) ev.preventDefault(); });
    lienzo.addEventListener('pointermove',function(ev){
      if(!arr) return; var dx=ev.clientX-arr.x, dy=ev.clientY-arr.y; arr.x=ev.clientX; arr.y=ev.clientY;
      if(arr.mover){ E.dx+=dx; E.dy+=dy; vista(); } else girar(-GPX*dx,GPX*dy);
    });
    var fin=function(){ arr=null; lienzo.classList.remove('mv-arrastre'); };
    lienzo.addEventListener('pointerup',fin); lienzo.addEventListener('pointercancel',fin);
    lienzo.addEventListener('contextmenu',function(ev){ if(ev.preventDefault) ev.preventDefault(); });
    lienzo.addEventListener('dblclick',function(){ E.zoom=1; E.dx=0; E.dy=0; porEncuadrar=true; vista(); });
    lienzo.addEventListener('wheel',function(ev){
      if(ev.preventDefault) ev.preventDefault();
      var r=lienzo.getBoundingClientRect?lienzo.getBoundingClientRect():{left:0,top:0}, cx=ev.clientX-r.left, cy=ev.clientY-r.top;
      var z=limita(E.zoom*Math.exp(-(ev.deltaY||0)*0.0015),ZMIN,ZMAX), f=z/E.zoom;
      E.dx=(cx-W/2)-f*(cx-W/2-E.dx); E.dy=(cy-H/2)-f*(cy-H/2-E.dy); E.zoom=z; vista();
    },{passive:false});
  }
  // Con otro tamaño (la ventana, o el panel de la vista que cambia de ancho sin que cambie la ventana) se vuelve a medir y a encuadrar.
  var tm=null, anchoVisto=0;
  function otroTam(){ clearTimeout(tm); tm=setTimeout(function(){ var w=lienzo&&lienzo.parentNode?lienzo.parentNode.clientWidth:0; if(w&&w===anchoVisto) return; anchoVisto=w; medir(); pedir(); },120); }
  window.addEventListener('resize',otroTam);
  if(window.ResizeObserver&&lienzo&&lienzo.parentNode){ try{ new ResizeObserver(otroTam).observe(lienzo.parentNode); }catch(e){} }

  // ---- Los parametros de la hoja que cambian (CadLink los manda con los valores): cambia lo que cambio.
  var antes=window.cadlink;
  window.cadlink=function(v){
    if(v&&v.modos){
      var c=v.modos, otro={};
      Object.keys(v).forEach(function(kk){ if(kk!=='modos') otro[kk]=v[kk]; });
      if(c.m!==ultimaHoja.m&&c.m!=null) modo(c.m);
      if(c.f!==ultimaHoja.f) factor(c.f);
      if(c.v!==ultimaHoja.v) velocidad(c.v);
      ultimaHoja={m:c.m,f:c.f,v:c.v}; hoja=ultimaHoja;
      v=otro;
    }
    if(antes) antes(v);
  };

  // Para las pruebas (tools/prueba-memorias/js/pagina.js) y para ver un instante del ciclo.
  window.__mv={
    estado:function(){ return {modo:E.modo,factor:E.factor,vel:E.vel,az:E.az,el:E.el,zoom:E.zoom,fase:E.fase,jugando:E.jugando,ligero:ligero,cuadros:cuadros,ms:tCuadro,ancho:W,alto:H,k0:k0,
      estilo:estilo,caras:SOL?SOL.caras:0,visibles:SOL&&estilo==='extruido'?SOL.visibles():0}; },
    estilo:function(v){ ponerEstilo(v,true); dibujar(); },
    // Lo que ocupa el dibujo en el lienzo (la caja de la estructura sin deformar en pantalla), px.
    ocupa:function(){ if(sucia) proyectarSin(); var x0=Infinity,x1=-Infinity,y0=Infinity,y1=-Infinity; for(var t=0;t<usados.length;t++){ var i=usados[t]; if(sx0[i]<x0) x0=sx0[i]; if(sx0[i]>x1) x1=sx0[i]; if(sy0[i]<y0) y0=sy0[i]; if(sy0[i]>y1) y1=sy0[i]; } return {x0:x0,x1:x1,y0:y0,y1:y1,ancho:W,alto:H}; },
    fase:function(f){ E.fase=f; jugar(false); dibujar(); },
    puntos:function(){ return {sx0:Array.prototype.slice.call(sx0),sy0:Array.prototype.slice.call(sy0),sx:Array.prototype.slice.call(sx),sy:Array.prototype.slice.call(sy)}; }
  };

  medir(); anchoVisto=lienzo&&lienzo.parentNode?lienzo.parentNode.clientWidth:0; mostrar(); jugar(E.jugando);
})();
</script>";
}
