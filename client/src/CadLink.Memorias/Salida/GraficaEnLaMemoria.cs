using System.Globalization;
using CadLink.Diseno.Graficos;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Salida;

// ============================================================================
//  UNA GRAFICA DE LA HOJA EN LA MEMORIA, DIBUJADA POR CADLINK
//
//  «En la parte de 2.3.2, hasta abajo de la tabla de 5 segundos del espectro, agregar la grafica del
//  espectro correspondiente, ya sea ER o EPR.» La memoria pedia la grafica («#Gráfico 2» del catalogo) a
//  Excel como imagen: sin Excel no salia (quedaba el aviso «sale cuando CadLink tenga Excel»), y con Excel
//  dependia de que Excel la copiara. Ahora la dibuja CadLink con lo que el libro dice de ella
//  (xl/charts/chartN.xml, GraficasDeHoja: sus series, de que celdas salen, sus colores y gruesos, los
//  titulos de la grafica y de los ejes, el maximo y el formato de los ejes) y los valores de esas celdas:
//  los del libro, o los que Excel tiene en pantalla si esta abierto (ArmadorMemoria.Pedidos los pide).
//  Sale igual con Excel y sin Excel: una escena 2D del motor (Escena2D) que va como SVG en la vista previa
//  y como EMF en el Word (EmfDeEscena), como los croquis: sin numero, como en la memoria modelo, donde la
//  grafica es parte de la hoja.
//
//  El aspecto es el de la grafica del espectro del libro: titulo en negritas arriba, la leyenda arriba
//  (legendPos «t»), rejilla mayor punteada en los dos ejes, ejes gris claro, numeros en negritas. Lo unico
//  distinto: el titulo del eje Y va derecho, arriba del eje (la escena no gira textos). Las escalas son
//  las de la vista de la hoja como app (pasos de 1, 2 o 5 por potencia de 10; GeneradorApp, «escala»).
//  Lo que pasa del maximo del eje (el libro dibuja hasta 6 s de una tabla que llega a 10 s) se recorta.
//
//  Se dibujan las de dispersion y las de lineas; las de barras y de area, no (siguen saliendo como imagen
//  de Excel, si la hay).
// ============================================================================

public static class GraficaEnLaMemoria
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>El lienzo, px: al ancho util de la hoja carta (504 pt) a 0.75 pt por px.</summary>
    public const double AnchoPx = 672;

    // Lo que quedaba debajo del ultimo pedazo de la tabla del espectro de 5 s (renglones 495 a 519, unos 317 pt) en una hoja carta:
    // la grafica iba en la misma pagina (232 pt, con sus margenes de 6 pt). Desde la ronda 23 la tabla va hasta 3 s y la grafica
    // y el mapa caben juntos en una pagina.
    public const double AltoPx = 310;

    // Las letras, px (a 0.75 pt por px: 11.3, 8 y 7.5 pt). Arial, la de la memoria.
    private const double LetraTitulo = 15;

    private const double LetraEjes = 10.7;

    private const double LetraNumeros = 10.7;

    private const double LetraLeyenda = 10;

    private static readonly Color32 Negro = Color32.Rgb(0, 0, 0);

    // Los ejes (dk1 al 15 %), la rejilla mayor (bg2 al 75 %, punteada): los de la grafica del espectro del libro.
    private static readonly Color32 ColorEje = Color32.DeHex("D9D9D9");

    private static readonly Color32 ColorRejilla = Color32.DeHex("AEAAAA");

    /// <summary>¿CadLink sabe dibujar esta grafica? (dispersion o lineas, con alguna serie).</summary>
    public static bool SabeDibujar(GraficaExcel g) => g is { Tipo: "dispersion" or "lineas", Series.Count: > 0 };

    /// <summary>Una serie lista para dibujar: su nombre, color, grueso y sus tramos de puntos (x, y).</summary>
    public sealed record SerieDibujada(string Nombre, string Color, double AnchoPt, IReadOnlyList<IReadOnlyList<(double X, double Y)>> Tramos);

    /// <summary>
    /// Las series con sus valores, en orden: «valor» da lo que dice una celda (hoja, renglon, columna). Los puntos que no
    /// son numero (#N/A, vacios) cortan la linea, como dispBlanksAs="gap". Una serie sin ningun punto no va.
    /// </summary>
    public static List<SerieDibujada> Series(GraficaExcel g, string hoja, Func<string, int, int, object?> valor)
    {
        ArgumentNullException.ThrowIfNull(g);
        ArgumentNullException.ThrowIfNull(valor);
        var res = new List<SerieDibujada>();

        List<object?> Celdas(string? formula)
        {
            var lista = new List<object?>();

            if (GraficasDeHoja.Referencia(formula, hoja) is not { } r)
            {
                return lista;
            }

            var enColumna = r.Rango.Columnas == 1 || r.Rango.Filas > 1;
            var n = Math.Min(enColumna ? r.Rango.Filas : r.Rango.Columnas, 20000);

            for (var k = 0; k < n; k++)
            {
                var (f, c) = enColumna ? (r.Rango.Fila1 + k, r.Rango.Columna1) : (r.Rango.Fila1, r.Rango.Columna1 + k);
                lista.Add(valor(r.Hoja, f, c));
            }

            return lista;
        }

        static double? ComoNumero(object? x) => x switch
        {
            double d when double.IsFinite(d) => d,
            int i => i,
            long l => l,
            float f when float.IsFinite(f) => f,
            decimal m => (double)m,
            _ => null,
        };

        foreach (var s in g.Series)
        {
            var ys = Celdas(s.RefY);
            var xs = g.Tipo == "dispersion" && s.RefX is not null ? Celdas(s.RefX) : null;
            var tramos = new List<IReadOnlyList<(double, double)>>();
            var tramo = new List<(double, double)>();

            for (var k = 0; k < ys.Count; k++)
            {
                double? x = xs is null ? k + 1 : k < xs.Count ? ComoNumero(xs[k]) : null;

                if (ComoNumero(ys[k]) is not { } y || x is null)
                {
                    if (tramo.Count > 0)
                    {
                        tramos.Add(tramo);
                        tramo = new List<(double, double)>();
                    }

                    continue;
                }

                tramo.Add((x.Value, y));
            }

            if (tramo.Count > 0)
            {
                tramos.Add(tramo);
            }

            if (tramos.Count == 0)
            {
                continue;
            }

            // El nombre, de su celda si sale de una (cambia con los datos).
            var nombre = s.Nombre;

            if (s.RefNombre is not null && Celdas(s.RefNombre).FirstOrDefault(v => v is not null) is { } nv && Calculo.ConvExcel.Texto(nv) is { Length: > 0 } tn)
            {
                nombre = tn;
            }

            res.Add(new SerieDibujada(nombre, s.Color, s.AnchoPt, tramos));
        }

        return res;
    }

    /// <summary>
    /// La grafica como escena 2D (px; 0.75 pt por px la deja al ancho util de la hoja carta), o null si no se sabe dibujar o
    /// ninguna serie tiene puntos.
    /// </summary>
    public static Escena2D? Escena(GraficaExcel g, string hoja, Func<string, int, int, object?> valor)
    {
        ArgumentNullException.ThrowIfNull(g);

        if (!SabeDibujar(g))
        {
            return null;
        }

        var series = Series(g, hoja, valor);
        return series.Count == 0 ? null : Escena(g, series);
    }

    /// <summary>La escena con las series ya leidas.</summary>
    public static Escena2D Escena(GraficaExcel g, IReadOnlyList<SerieDibujada> series)
    {
        ArgumentNullException.ThrowIfNull(g);
        ArgumentNullException.ThrowIfNull(series);
        var e = new Escena2D(AnchoPx, AltoPx);
        var y = 6.0;

        if (g.Titulo.Length > 0)
        {
            e.Primitivas.Add(new Texto(new Punto2D(AnchoPx / 2, y), g.Titulo.ToUpperInvariant(), Negro, LetraTitulo,
                AlineacionHorizontal.Centro, AlineacionVertical.Arriba, true) { Capa = "titulo" });
            y += (LetraTitulo * MedidasDeTexto.AltoDeRenglon) + 3;
        }

        // La leyenda: arriba (o abajo, si el libro la pone abajo), en renglones centrados.
        var renglones = g.Leyenda is null ? new List<List<SerieDibujada>>() : RenglonesDeLeyenda(series, AnchoPx - 24);
        const double altoLeyenda = AltoDeLeyenda;
        var leyendaAbajo = g.Leyenda == "b";

        if (renglones.Count > 0 && !leyendaAbajo)
        {
            Leyenda(e, renglones, y);
            y += (renglones.Count * altoLeyenda) + 2;
        }

        // Las escalas.
        var todos = series.SelectMany(s => s.Tramos).SelectMany(t => t).ToList();
        var ex = Escala(g.EjeX, todos.Min(p => p.X), todos.Max(p => p.X), cero: true);
        var ey = Escala(g.EjeY, todos.Min(p => p.Y), todos.Max(p => p.Y), cero: true);
        var numerosY = ey.Marcas.Select(t => Numero(t, g.EjeY.Formato, ey.Paso)).ToList();
        var anchoNumY = numerosY.Count == 0 ? 0 : numerosY.Max(t => EmfDeEscena.AnchoEnArial(t, LetraNumeros, true));

        // El titulo del eje Y, derecho y arriba del eje.
        var ml = Math.Max(48, anchoNumY + 16);

        if (g.EjeY.Titulo.Length > 0 && !g.EjeY.Oculto)
        {
            e.Primitivas.Add(new Texto(new Punto2D(Math.Max(6, ml - anchoNumY - 8), y), g.EjeY.Titulo.ToUpperInvariant(), Negro, LetraEjes,
                AlineacionHorizontal.Izquierda, AlineacionVertical.Arriba, true) { Capa = "titulo-eje" });
            y += (LetraEjes * MedidasDeTexto.AltoDeRenglon) + 2;
        }

        var mt = y + 4;
        var mb = 20 + (g.EjeX.Titulo.Length > 0 && !g.EjeX.Oculto ? LetraEjes * MedidasDeTexto.AltoDeRenglon + 2 : 0)
                 + (renglones.Count > 0 && leyendaAbajo ? (renglones.Count * altoLeyenda) + 4 : 0) + 4;
        var mr = 22.0;
        var pw = AnchoPx - ml - mr;
        var ph = AltoPx - mt - mb;
        double X(double v) => ml + ((v - ex.Min) / (ex.Max - ex.Min) * pw);
        double Y(double v) => mt + ph - ((v - ey.Min) / (ey.Max - ey.Min) * ph);

        // La rejilla mayor (punteada) y los numeros de los ejes.
        foreach (var (t, k) in ey.Marcas.Select((t, k) => (t, k)))
        {
            var yy = Y(t);
            e.Primitivas.Add(new Linea(new Punto2D(ml, yy), new Punto2D(ml + pw, yy), ColorRejilla, 1, Punteada: true) { Capa = "rejilla" });
            e.Primitivas.Add(new Texto(new Punto2D(ml - 7, yy), numerosY[k], Negro, LetraNumeros, AlineacionHorizontal.Derecha, AlineacionVertical.Centro, true)
            {
                Capa = "numeros",
            });
        }

        foreach (var t in ex.Marcas)
        {
            var xx = X(t);
            e.Primitivas.Add(new Linea(new Punto2D(xx, mt), new Punto2D(xx, mt + ph), ColorRejilla, 1, Punteada: true) { Capa = "rejilla" });
            e.Primitivas.Add(new Texto(new Punto2D(xx, mt + ph + 5), Numero(t, g.EjeX.Formato, ex.Paso), Negro, LetraNumeros,
                AlineacionHorizontal.Centro, AlineacionVertical.Arriba, true) { Capa = "numeros" });
        }

        // Los ejes, donde cruzan en cero (o en la orilla).
        var y0 = Y(Math.Clamp(0, ey.Min, ey.Max));
        var x0 = X(Math.Clamp(0, ex.Min, ex.Max));
        e.Primitivas.Add(new Linea(new Punto2D(ml, y0), new Punto2D(ml + pw, y0), ColorEje, 1) { Capa = "ejes" });
        e.Primitivas.Add(new Linea(new Punto2D(x0, mt), new Punto2D(x0, mt + ph), ColorEje, 1) { Capa = "ejes" });

        // Las series, recortadas al area de la grafica.
        foreach (var s in series)
        {
            var color = Color32.DeHex(s.Color);
            var grueso = Math.Max(1, s.AnchoPt / 0.75);

            foreach (var tramo in s.Tramos)
            {
                foreach (var pedazo in RecortarAlRectangulo(tramo.Select(p => new Punto2D(X(p.X), Y(p.Y))).ToList(), ml, mt, ml + pw, mt + ph))
                {
                    if (pedazo.Count >= 2)
                    {
                        e.Primitivas.Add(new Polilinea(pedazo, color, grueso, false) { Capa = "serie" });
                    }
                }
            }
        }

        // El titulo del eje X, abajo y centrado.
        var yAbajo = mt + ph + 5 + (LetraNumeros * MedidasDeTexto.AltoDeRenglon) + 1;

        if (g.EjeX.Titulo.Length > 0 && !g.EjeX.Oculto)
        {
            e.Primitivas.Add(new Texto(new Punto2D(ml + (pw / 2), yAbajo), g.EjeX.Titulo.ToUpperInvariant(), Negro, LetraEjes,
                AlineacionHorizontal.Centro, AlineacionVertical.Arriba, true) { Capa = "titulo-eje" });
            yAbajo += (LetraEjes * MedidasDeTexto.AltoDeRenglon) + 6;
        }

        if (renglones.Count > 0 && leyendaAbajo)
        {
            Leyenda(e, renglones, yAbajo);
        }

        return e;
    }

    // ---------------------------------------------------------------- la leyenda

    private const double AltoDeLeyenda = 16;

    private const double Muestra = 18;

    private const double EntreMuestraYTexto = 4;

    private const double EntreSeries = 14;

    private static double AnchoDe(SerieDibujada s) => Muestra + EntreMuestraYTexto + EmfDeEscena.AnchoEnArial(s.Nombre, LetraLeyenda);

    private static List<List<SerieDibujada>> RenglonesDeLeyenda(IReadOnlyList<SerieDibujada> series, double ancho)
    {
        var res = new List<List<SerieDibujada>>();
        var usado = 0.0;

        foreach (var s in series)
        {
            var w = AnchoDe(s);

            if (res.Count == 0 || usado + EntreSeries + w > ancho)
            {
                res.Add(new List<SerieDibujada> { s });
                usado = w;
            }
            else
            {
                res[^1].Add(s);
                usado += EntreSeries + w;
            }
        }

        return res;
    }

    private static void Leyenda(Escena2D e, List<List<SerieDibujada>> renglones, double y)
    {
        foreach (var r in renglones)
        {
            var w = r.Sum(AnchoDe) + (EntreSeries * (r.Count - 1));
            var x = (e.Ancho - w) / 2;
            var medio = y + (AltoDeLeyenda / 2);

            foreach (var s in r)
            {
                e.Primitivas.Add(new Linea(new Punto2D(x, medio), new Punto2D(x + Muestra, medio), Color32.DeHex(s.Color), Math.Max(1, s.AnchoPt / 0.75))
                {
                    Capa = "leyenda",
                });
                e.Primitivas.Add(new Texto(new Punto2D(x + Muestra + EntreMuestraYTexto, medio), s.Nombre, Negro, LetraLeyenda,
                    AlineacionHorizontal.Izquierda, AlineacionVertical.Centro) { Capa = "leyenda" });
                x += AnchoDe(s) + EntreSeries;
            }

            y += AltoDeLeyenda;
        }
    }

    // ---------------------------------------------------------------- las escalas

    /// <summary>Una escala: de donde a donde, el paso y donde van las marcas.</summary>
    public sealed record EscalaDeEje(double Min, double Max, double Paso, IReadOnlyList<double> Marcas);

    /// <summary>
    /// Con pasos redondos (1, 2 o 5 por potencia de 10, unas 6 marcas), respetando el minimo y el maximo del libro; «cero»:
    /// empieza en 0 si todo es positivo. La misma cuenta que la grafica de la vista de la hoja (GeneradorApp, «escala»).
    /// </summary>
    public static EscalaDeEje Escala(EjeDeGrafica eje, double lo, double hi, bool cero)
    {
        ArgumentNullException.ThrowIfNull(eje);
        var min = eje.Minimo ?? (cero && lo >= 0 ? 0 : lo);
        var max = eje.Maximo ?? hi;

        if (!(max > min))
        {
            var r0 = Math.Abs(max) > 0 ? Math.Abs(max) : 1;
            min -= r0 / 2;
            max += r0 / 2;
        }

        var r = max - min;
        var p = Math.Pow(10, Math.Floor(Math.Log10(r / 6)));
        var en = r / 6 / p;
        var paso = (en < 1.5 ? 1 : en < 3 ? 2 : en < 7 ? 5 : 10) * p;

        if (eje.Minimo is null)
        {
            min = Math.Floor((min / paso) + 1e-9) * paso;
        }

        if (eje.Maximo is null)
        {
            max = Math.Ceiling((max / paso) - 1e-9) * paso;
        }

        var marcas = new List<double>();

        for (var x = Math.Ceiling((min / paso) - 1e-9) * paso; x <= max + (paso * 1e-6) && marcas.Count < 200; x += paso)
        {
            marcas.Add(Math.Round(x, 12));
        }

        return new EscalaDeEje(min, max, paso, marcas);
    }

    /// <summary>El numero de una marca con el formato del eje («0.00», «0%») o con los decimales del paso.</summary>
    public static string Numero(double v, string? formato, double paso)
    {
        if (Math.Abs(v) < paso * 1e-9)
        {
            v = 0;
        }

        if (!string.IsNullOrEmpty(formato))
        {
            var punto = formato.IndexOf('.');
            var dec = 0;

            if (punto >= 0)
            {
                while (punto + 1 + dec < formato.Length && formato[punto + 1 + dec] == '0')
                {
                    dec++;
                }
            }

            return formato.Contains('%', StringComparison.Ordinal)
                ? (v * 100).ToString("F" + dec.ToString(Inv), Inv) + "%"
                : v.ToString("F" + dec.ToString(Inv), Inv);
        }

        var decimales = Math.Clamp(-(int)Math.Floor(Math.Log10(paso) + 1e-9), 0, 6);
        return v.ToString("F" + decimales.ToString(Inv), Inv);
    }

    // ---------------------------------------------------------------- el recorte

    /// <summary>
    /// Una linea quebrada recortada a un rectangulo (Liang–Barsky en cada tramo): los pedazos que quedan adentro, con los
    /// puntos de las orillas donde sale y entra.
    /// </summary>
    public static List<List<Punto2D>> RecortarAlRectangulo(IReadOnlyList<Punto2D> puntos, double x0, double y0, double x1, double y1)
    {
        ArgumentNullException.ThrowIfNull(puntos);
        var res = new List<List<Punto2D>>();
        List<Punto2D>? actual = null;

        bool Dentro(Punto2D p) => p.X >= x0 - 1e-9 && p.X <= x1 + 1e-9 && p.Y >= y0 - 1e-9 && p.Y <= y1 + 1e-9;

        if (puntos.Count == 1 && Dentro(puntos[0]))
        {
            res.Add(new List<Punto2D> { puntos[0] });
            return res;
        }

        for (var i = 0; i + 1 < puntos.Count; i++)
        {
            var a = puntos[i];
            var b = puntos[i + 1];
            var dx = b.X - a.X;
            var dy = b.Y - a.Y;
            double t0 = 0, t1 = 1;
            var queda = true;

            foreach (var (p, q) in new[] { (-dx, a.X - x0), (dx, x1 - a.X), (-dy, a.Y - y0), (dy, y1 - a.Y) })
            {
                if (Math.Abs(p) < 1e-12)
                {
                    if (q < -1e-9)
                    {
                        queda = false;
                        break;
                    }

                    continue;
                }

                var t = q / p;

                if (p < 0)
                {
                    t0 = Math.Max(t0, t);
                }
                else
                {
                    t1 = Math.Min(t1, t);
                }

                if (t0 > t1)
                {
                    queda = false;
                    break;
                }
            }

            if (!queda)
            {
                actual = null;
                continue;
            }

            var pa = t0 <= 0 ? a : new Punto2D(a.X + (dx * t0), a.Y + (dy * t0));
            var pb = t1 >= 1 ? b : new Punto2D(a.X + (dx * t1), a.Y + (dy * t1));

            if (actual is null || t0 > 0)
            {
                actual = new List<Punto2D> { pa };
                res.Add(actual);
            }

            actual.Add(pb);

            if (t1 < 1)
            {
                actual = null;
            }
        }

        return res;
    }
}
