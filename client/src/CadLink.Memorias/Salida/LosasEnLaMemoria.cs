using System.Globalization;
using CadLink.Diseno.Concreto.Losas;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Salida;

// ============================================================================
//  LOS TABLEROS LEIDOS DE ETABS O SAP2000 EN LA MEMORIA (CAPITULO 3, SISTEMA DE PISO) (RONDAS 27 Y 28)
//
//  «cuando se agregue a la memoria de cálculo se agreguen imágenes de referencia». Después de la hoja LOSA EN DOS
//  DIRECCIONES (o de la RESUMEN de la nervada), si la copia trae losas leídas de ETABS o SAP2000 (LosasDelModelo): cada sistema va
//  en la sección de su libro (la losa maciza en la de LOSA EN DOS DIRECCIONES, la nervada en la de la losa nervada); la losacero
//  no se diseña aquí y se dice en las notas. Ronda 28 («agrega solo los más críticos de cada entrepiso, 1 por piso, pero que sigan
//  apareciendo la imagen donde se ven todas las losas […] para que no se haga muy extenso el capítulo»), en este orden:
//    1. la planta de cada piso con TODOS los tableros escogidos, numerados y pintados por su estado (CUMPLE / NO CUMPLE, con su D/C),
//       el más crítico con un marco azul y las escaleras y la losacero rayadas (DibujoDeLosas.Planta): numerada, en el índice;
//       (la primera empieza hoja, así que las plantas van de dos en dos);
//    2. desde una hoja nueva, el tablero más crítico de cada piso (LosasApp.Criticos: mayor D/C; si empatan, el de mayor claro): su dibujo (losa maciza) o
//       el corte de su nervadura, con un pie SIN número que no entra al índice de figuras («en el índice, las figuras de los tableros no
//       las pongas») y un texto corto debajo; del tamaño en que caben dos por hoja con su pie y su texto (DosPorHoja, con las notas), así
//       que con dos pisos los dos tableros van en una hoja;
//    3. de cada uno, su análisis en una tabla de Word (sin número): sus datos, la comparación de momentos (tabla 3.4.2.1, el modelo y
//       el de diseño, el mayor) y sus revisiones con su D/C;
//    4. el resumen de TODOS los tableros, un renglón por tablero, en una tabla de Word numerada (en el índice) con sus notas (el método,
//       las cargas, los momentos del modelo, las losas que no se diseñaron).
//  Ya no hay tope de tableros dibujados (se dibuja uno por piso). Sin losas leídas no sale nada: la hoja del libro va como siempre.
// ============================================================================

public sealed class LosasEnLaMemoria : IDibujoDeLaMemoria
{
    public string Nombre => "los tableros leídos de ETABS o SAP2000 (planta, tableros y resultados)";

    public bool PuedeLlevar(LibroConFormato libro, string hoja) =>
        LosasEnLaVista.HojaDelLibro(libro.Hojas.Select(h => h.Nombre).ToList()) is { } h && string.Equals(h, hoja.Trim(), StringComparison.OrdinalIgnoreCase);

    public IReadOnlyList<FiguraDeCadLink> Figuras(HojaParaDibujar hoja, List<string> avisos)
    {
        var sistemas = hoja.OtrosLibros.SelectMany(SistemasDeCargas.DelLibro).ToList();
        var app = LosasEnLaVista.Leer(hoja.Calculo, hoja.Hoja.Nombre, sistemas);
        return Figuras(app, avisos);
    }

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static string N(double v, string f = "0.00") => (Math.Abs(v) < 1e-9 ? 0 : v).ToString(f, Inv);

    /// <summary>Los anchos del resumen (pt, al ancho útil de la hoja carta).</summary>
    private static readonly double[] AnchosDelResumen = { 38, 58, 58, 26, 44, 40, 150, 32, 58 };

    /// <summary>Los anchos de la tabla de un tablero crítico (pt).</summary>
    private static readonly double[] AnchosDelTablero = { 170, 80, 80, 80, 94 };

    /// <summary>Las figuras de lo calculado (sin el libro: para las pruebas).</summary>
    public static IReadOnlyList<FiguraDeCadLink> Figuras(LosasApp? app, List<string> avisos)
    {
        if (app?.Leidas is not { } leidas || !app.Elegidos.Any())
        {
            return Array.Empty<FiguraDeCadLink>();
        }

        var res = new List<FiguraDeCadLink>();
        var sistema = app.Nervada ? "losa nervada" : "losa maciza";
        var origen = leidas.ProgramaYVersion + (leidas.ArchivoCorto.Length > 0 ? $", {leidas.ArchivoCorto}" : string.Empty);
        var huella = app.Huella;
        var criticos = app.Criticos;

        // 1. Las plantas, con todos los tableros.
        foreach (var piso in app.Pisos.Where(p => app.Elegidos.Any(t => t.Planta.Piso == p)))
        {
            var critico = criticos.FirstOrDefault(t => t.Planta.Piso == piso);
            var n = app.Elegidos.Count(t => t.Planta.Piso == piso);
            var e = DibujoDeLosas.Planta(app, piso, critico: critico);
            res.Add(new FiguraDeCadLink($"Planta de {piso}: los {n} tableros de {sistema} leídos de {origen}, numerados y pintados por su estado"
                                        + (critico is null ? string.Empty : $" (el más crítico, {critico.Nombre}, con marco azul)"), new[] { e }, huella + "|planta|" + piso)
            {
                DosPorHoja = true,
                HojaNueva = res.Count == 0,
            });
        }

        // 2. El más crítico de cada piso, fuera del índice, dos por hoja con su texto.
        foreach (var t in criticos)
        {
            var dc = N(Math.Min(t.DemandaCapacidad, 99));

            if (t.Maciza is not null)
            {
                res.Add(new FiguraDeCadLink($"Tablero {t.Nombre}, el más crítico de {t.Planta.Piso} (D/C {dc}): claros, bordes continuos (achurados) y discontinuos, franjas, momentos de diseño y armado",
                    new[] { DibujoDeLosas.Tablero(t) }, huella + "|tablero|" + t.Clave) { DosPorHoja = true, EnElIndice = false, Notas = Notas(t), HojaNueva = t == criticos[0] });
            }
            else if (t.DatosNervada is not null)
            {
                res.Add(new FiguraDeCadLink($"Tablero {t.Nombre}, el más crítico de {t.Planta.Piso} (D/C {dc}): corte de la losa nervada con sus nervaduras, el firme y el armado",
                    new[] { DibujoDeLosas.CorteNervada(t) }, huella + "|nervada|" + t.Clave) { DosPorHoja = true, EnElIndice = false, Notas = Notas(t), HojaNueva = t == criticos[0] });
            }
        }

        // 3. El análisis de cada uno, en una tabla de Word.
        foreach (var t in criticos)
        {
            var pie = t.Maciza is not null
                ? $"Tablero {t.Nombre} ({t.Planta.Piso}): datos, momentos por coeficientes" + (app.ConMomentosDelModelo ? $" y de {leidas.Programa} (se diseña con el mayor)" : string.Empty) + " y revisiones"
                : $"Tablero {t.Nombre} ({t.Planta.Piso}): datos y revisiones de la losa nervada";
            res.Add(new FiguraDeCadLink(pie, Array.Empty<Diseno.Graficos.Escena2D>(), huella + "|detalle|" + t.Clave)
            {
                EnElIndice = false,
                Tabla = TablaDelTablero(t, leidas, app.ConMomentosDelModelo),
            });
        }

        // 4. El resumen de todos.
        res.Add(new FiguraDeCadLink($"Resultados del diseño de los tableros de {sistema} (NTC-Concreto 2023)", Array.Empty<Diseno.Graficos.Escena2D>(), huella + "|tabla|0")
        {
            Tabla = Resumen(app),
            Notas = NotasDeLaTabla(app),
        });

        return res;
    }

    /// <summary>El resumen: un renglón por tablero escogido.</summary>
    public static TablaMemoria Resumen(LosasApp app)
    {
        ArgumentNullException.ThrowIfNull(app);
        var r = new List<(CargasEnLaMemoria.Renglon, IReadOnlyList<string>)>
        {
            (CargasEnLaMemoria.Renglon.Encabezado, app.Nervada
                ? new[] { "Tablero", "Piso", "l1 × l2 (m)", "h / t (cm)", "Tipo", "wu (kg/m²)", "Armado", "D/C", "Estado" }
                : new[] { "Tablero", "Piso", "a1 × a2 (m)", "h (cm)", "Bordes disc.", "wu (kg/m²)", "Armado", "D/C", "Estado" }),
        };
        var criticos = app.Criticos.ToHashSet();

        foreach (var t in app.Elegidos)
        {
            var x = DibujoDeLosas.Renglon(t);
            var estado = t.Estado + (t.RequiereFlecha ? "; revisar flecha" : string.Empty);
            r.Add((criticos.Contains(t) ? CargasEnLaMemoria.Renglon.Subtotal : CargasEnLaMemoria.Renglon.Normal,
                new[] { t.Nombre, t.Planta.Piso, x[2], x[3], x[4], x[6], Compacto(x[7]), N(Math.Min(t.DemandaCapacidad, 99)), estado }));
        }

        return Ajustada(CargasEnLaMemoria.Tabla(app.Hoja, AnchosDelResumen, r));
    }

    /// <summary>La tabla de un tablero crítico: sus datos, la comparación de momentos (losa maciza) y sus revisiones.</summary>
    public static TablaMemoria TablaDelTablero(TableroDeLaVista t, LosasDelModelo leidas, bool conModelo)
    {
        ArgumentNullException.ThrowIfNull(t);
        ArgumentNullException.ThrowIfNull(leidas);
        var r = new List<(CargasEnLaMemoria.Renglon, IReadOnlyList<string>)>();
        var disc = string.Join(", ", t.Bordes.Where(b => b.Value.Discontinuo).Select(b => GeometriaDeTableros.Nombre(b.Key)));

        if (t.Maciza is { } m)
        {
            var tab = m.Tablero;
            r.Add((CargasEnLaMemoria.Renglon.Seccion, new[]
            {
                $"a1 = {N(tab.ClaroCorto / 100)} m, a2 = {N(tab.ClaroLargo / 100)} m, h = {N(tab.Espesor, "0.#")} cm, f'c = {N(tab.Concreto.Fc, "0")} kg/cm²; "
                + $"CM = {N(t.Cargas.CM, "0")} + peso propio {N(tab.PesoPropio, "0")} kg/m², CV máx = {N(t.Cargas.CVMax, "0")} kg/m², wu = {N(m.Resultado.Momentos.CargaUltima, "0")} kg/m² "
                + $"({N(tab.FactorDeCargaMuerta, "0.0")} CM + {N(tab.FactorDeCargaViva, "0.0")} CV máx); bordes discontinuos: {(disc.Length == 0 ? "ninguno" : disc)}",
            }));
            var modelo = conModelo && m.MomentosDelModelo is not null ? leidas.Programa : leidas.Programa + " (no se leyó)";
            r.Add((CargasEnLaMemoria.Renglon.Encabezado, new[] { "Momento (kg·m/m)", "Tabla 3.4.2.1", modelo, "Diseño", "Rige" }));

            foreach (var c in t.Comparacion)
            {
                r.Add((CargasEnLaMemoria.Renglon.Normal, new[]
                {
                    c.Lugar, N(c.Tabla, "0"), c.Modelo is double v ? N(v, "0") : "—", N(c.Diseno, "0"), c.GobiernaElModelo ? leidas.Programa : "coeficientes",
                }));
            }

            r.Add((CargasEnLaMemoria.Renglon.Seccion, new[] { "Armado: " + DisenoDeTableros.ArmadoCorto(m.Resultado.Armado) }));
            r.Add((CargasEnLaMemoria.Renglon.Encabezado, new[] { "Revisión (NTC-Concreto 2023)", "Inciso", "D/C", "Estado" }));

            // Para que no se alargue: de cada revisión (flexión, acero mínimo, separación…) la de mayor D/C de todos sus lugares, y si todos cumplen.
            foreach (var g in m.Resultado.Revisiones.GroupBy(x => Concepto(x.Concepto)))
            {
                var x = g.MaxBy(y => y.Indice)!;
                var flecha = x.Concepto.StartsWith("Flecha", StringComparison.Ordinal);
                var lugar = x.Concepto.Length > g.Key.Length ? x.Concepto[g.Key.Length..].TrimStart(',', ' ') : string.Empty;
                var texto = g.Key + (g.Count() > 1 ? $" (la mayor de {g.Count()}" + (lugar.Length > 0 ? ": " + lugar : string.Empty) + ")" : lugar.Length > 0 ? ", " + lugar : string.Empty);
                r.Add((CargasEnLaMemoria.Renglon.Normal, new[]
                {
                    texto, Inciso(x.Clausula), N(Math.Min(x.Indice, 99)), flecha ? "hoja FLECHAS" : g.All(y => y.Cumple) ? "CUMPLE" : "NO CUMPLE",
                }));
            }
        }
        else if (t.DatosNervada is { } d && t.Nervada is { } nv)
        {
            r.Add((CargasEnLaMemoria.Renglon.Seccion, new[]
            {
                $"l1 = {N(d.L1)} m, l2 = {N(d.L2)} m, h = {N(d.Peralte, "0.#")} cm, firme {N(d.Firme, "0.#")} cm, nervaduras de {N(d.AnchoNervadura, "0.#")} cm a cada {N(d.Separacion, "0.#")} cm; "
                + $"CM = {N(t.Cargas.CM, "0")}, CV máx = {N(t.Cargas.CVMax, "0")} kg/m²; bordes discontinuos: {(disc.Length == 0 ? "ninguno" : disc)}",
            }));
            r.Add((CargasEnLaMemoria.Renglon.Seccion, new[] { "Armado: " + t.Armado }));
            r.Add((CargasEnLaMemoria.Renglon.Encabezado, new[] { "Revisión (NTC-Concreto 2023)", "Inciso", "D/C", "Estado" }));

            foreach (var x in nv.Revisiones)
            {
                r.Add((CargasEnLaMemoria.Renglon.Normal, new[] { $"{x.Hoja}: {x.Concepto}", Inciso(x.Referencia), N(Math.Min(x.DC, 99)), x.Estado }));
            }
        }

        return Ajustada(CargasEnLaMemoria.Tabla(LosasEnLaVista.HojaDosDirecciones, AnchosDelTablero, r));
    }

    /// <summary>Las celdas con su texto partido en renglones a su ancho (el armado y las revisiones son largos).</summary>
    private static TablaMemoria Ajustada(TablaMemoria t)
    {
        foreach (var f in t.Filas)
        {
            for (var i = 0; i < f.Celdas.Count; i++)
            {
                if (f.Celdas[i] is { } c)
                {
                    f.Celdas[i] = new CeldaTabla
                    {
                        Texto = c.Texto, Estilo = c.Estilo with { Ajustar = true }, ColSpan = c.ColSpan, RowSpan = c.RowSpan, Alineacion = c.Alineacion,
                        ColorFormato = c.ColorFormato, Derecho = c.Derecho, Abajo = c.Abajo, Fila = c.Fila, Columna = c.Columna,
                    };
                }
            }
        }

        return t;
    }

    /// <summary>El armado del resumen en pocas palabras (un renglón por tablero).</summary>
    private static string Compacto(string armado) => armado.Replace(" abajo y arriba en los bordes", " en todo", StringComparison.Ordinal)
        .Replace("sup. borde ", "sup. ", StringComparison.Ordinal).Replace(" · esquinas ", ", esq. ", StringComparison.Ordinal);

    /// <summary>La revisión sin su lugar («Flexión, positivo corto (lecho inferior)» → «Flexión»).</summary>
    private static string Concepto(string c)
    {
        var i = c.IndexOf(',', StringComparison.Ordinal);
        return (i > 0 ? c[..i] : c).Trim();
    }

    /// <summary>El inciso sin «NTC-Concreto 2023, » (el encabezado ya lo dice).</summary>
    private static string Inciso(string s) => s.Replace("NTC-Concreto 2023, ", string.Empty, StringComparison.Ordinal).Replace("NTC-Concreto 2023 ", string.Empty, StringComparison.Ordinal);

    private static IReadOnlyList<string> Notas(TableroDeLaVista t)
    {
        var n = new List<string>();

        if (t.Maciza is { } m)
        {
            var rige = t.Comparacion.Where(c => c.GobiernaElModelo).Select(c => c.Lugar.Split(" (")[0]).ToList();
            n.Add($"Gobierna: {m.Gobierna?.Concepto} (D/C {m.DemandaCapacidad:0.00}). Cortante a d del paño: Vu = {m.Resultado.Vu:0} kg/m ≤ VcR = {m.Resultado.VcR:0} kg/m."
                  + (m.MomentosDelModelo is null ? string.Empty : rige.Count == 0 ? " Los momentos del modelo no pasan de los de la tabla." : $" Rigen los del modelo en: {string.Join(", ", rige)}."));

            if (m.RequiereFlecha)
            {
                n.Add($"h = {m.Tablero.Espesor:0.#} cm menor que el de la tabla 6.7.3.1.2 ({m.Resultado.EspesorMinimo:0.0} cm): la flecha se revisa en la hoja FLECHAS.");
            }
        }
        else if (t.Nervada is { } r)
        {
            n.Add($"Gobierna: {r.Gobierna?.Concepto} (D/C {Math.Min(r.Gobierna?.DC ?? 0, 99):0.00}). Revisiones que no cumplen: {r.Revisiones.Count(x => !x.Cumple && !x.Revisar)}.");

            if (r.RequiereFlecha)
            {
                n.Add("El espesor de igual inercia es menor que el de la tabla 6.7.3.1.1: revise las flechas.");
            }
        }

        return n;
    }

    private static IReadOnlyList<string> NotasDeLaTabla(LosasApp app)
    {
        var n = new List<string>
        {
            app.Nervada
                ? "Método directo con las fracciones de la tabla 6.7.2.6.4.2, nervaduras y zona maciza, punzonamiento a d/2 del paño y de la zona maciza (libro LOSA NERVADA 2D SIN CAPITEL)."
                : "Momentos con los coeficientes de la tabla 3.4.2.1 y la distribución de 3.4.3.1 entre tableros vecinos; flexión con el peralte de cada lecho, esquinas (6.7.7.3.1), cortante y espesor mínimo (tabla 6.7.3.1.2).",
            "Cargas sin factorizar del modelo (patrones y Shell Uniform Load Sets) o del análisis de cargas; el peso propio lo calcula CadLink con h·γ. Las flechas van en la hoja FLECHAS.",
            $"En negritas, el tablero más crítico de cada piso (mayor D/C), que va detallado arriba. Los {app.Elegidos.Count()} tableros diseñados van en la planta de su piso.",
        };

        if (!app.Nervada && app.Leidas is { } l)
        {
            n.Add(LosasEnLaVista.MomentosDelModeloTexto(l, app.Ajustes));
        }

        foreach (var g in app.Excluidas.GroupBy(x => (x.Propiedad, x.Motivo)))
        {
            n.Add(g.Key.Motivo.StartsWith("losacero", StringComparison.Ordinal)
                ? $"Losacero (propiedad «{g.Key.Propiedad}», {g.Count()} {(g.Count() == 1 ? "área" : "áreas")}): no aplica el diseño de este capítulo; no va en los resultados."
                : $"No se diseñaron {g.Count()} {(g.Count() == 1 ? "losa" : "losas")} de la propiedad «{g.Key.Propiedad}» ({g.Key.Motivo}): son escaleras y van en su propio diseño; sus bordes con los tableros cuentan como discontinuos.");
        }

        return n;
    }
}
