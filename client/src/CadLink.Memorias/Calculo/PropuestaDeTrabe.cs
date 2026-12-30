using System.Globalization;
using CadLink.Diseno;
using CadLink.Diseno.Concreto;
using CadLink.Diseno.Concreto.Vigas;

namespace CadLink.Memorias.Calculo;

// ============================================================================
//  LA PROPUESTA DEL MOTOR PARA LA TRABE DE LA HOJA TRABE (TRABES DE CONCRETO - NTC 2023)
//
//  Los botones «DISEÑAR TODAS LAS TRABES» y «DISEÑAR TRABE» (Macros/CadLinkTrabes.bas) ponen en la hoja
//  TRABE la envolvente de los frames de una sección del modelo, como «CALCULAR TODAS LAS TRABES», y le
//  piden aquí el armado al detallador de vigas de CadLink (CadLink.Diseno: DetalladorDeVigas.Detallar).
//  Después el botón escribe el armado en los datos de la hoja y la hoja lo revisa.
//
//  Los datos del motor salen de las celdas de la hoja (la hoja no tiene nombres definidos; antes de llamar
//  aquí, el botón comprueba que TRABE sea la hoja que conoce: HojaTrabeConocida). Es un solo tramo, de
//  paño a paño (Ln = F34), sobre dos columnas de c1 y c2, con:
//    - los materiales (f'c F10, fy F12, el agregado F109), el recubrimiento libre al estribo (F27) y el
//      tamaño del agregado (F11, en mm);
//    - ductilidad baja (capítulo 6): es la de la hoja, que revisa con 6.3 (las trabes dúctiles tienen su
//      propio libro);
//    - las envolventes que usa la hoja: los momentos «usados» a cada décimo (AX y AY: los de ETABS o, sin
//      ellos, la parábola de la hoja), pasados al paño, con Mu(−) izq y der (F37, F41) en los paños y
//      Mu(+) (F39) en el máximo positivo, que es como la hoja revisa; el cortante en línea recta de Vu izq
//      (F43) a Vu der (F44); la torsión Tu (F46) en todo el claro;
//    - las varillas de la tabla de la hoja (AN7:AN14): corridas y bastones del #4 al #8 (la hoja pide
//      «mín 2 #4» y el motor propone hasta el #8), estribos del #3 al #5;
//    - los bastones en la capa de las corridas cuando caben, porque así cuenta la hoja la separación libre
//      (F90, F92, F94), y las separaciones de los estribos redondeadas al «Redondeo» de la hoja (X98).
//
//  Lo que devuelve son los datos de la hoja: la varilla y la cantidad de las corridas de cada lecho (dos
//  varillas por lecho: las de esquina y las intermedias, como B66/G66 y B67/G67), la varilla de cada
//  bastón (su cantidad la sigue calculando la hoja con su fórmula, «escriba un número para forzarla»), el
//  estribo, sus ramas y la varilla de piel. La separación de los estribos también la calcula la hoja.
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>Lo que dio el motor para la trabe que tiene ahora la hoja TRABE, en los términos de sus datos.</summary>
public sealed class PropuestaDeTrabe
{
    /// <summary>Hay propuesta; si no, <see cref="Motivo"/> dice por qué.</summary>
    public bool SePropuso { get; init; }

    /// <summary>Por qué no hay propuesta (vacío si la hay).</summary>
    public string Motivo { get; init; } = string.Empty;

    /// <summary>Los datos con que se le pidió al motor (null si no se pudieron armar).</summary>
    public VigaContinuaDeConcreto? Datos { get; init; }

    /// <summary>Lo que dio el detallador (null si no se le pudo pedir).</summary>
    public ArmadoDeVigaContinua? Armado { get; init; }

    /// <summary>Las corridas superiores (B66/G66 y B67/G67).</summary>
    public CorridoPropuesto? Superior => Armado?.Superior;

    /// <summary>Las corridas inferiores (B70/G70 y B71/G71).</summary>
    public CorridoPropuesto? Inferior => Armado?.Inferior;

    /// <summary>El bastón superior del apoyo izquierdo (B77), o null si el motor no lo pide.</summary>
    public BastonPropuesto? BastonIzquierdo => Baston(Lecho.Superior, UbicacionDeBaston.ExtremoIzquierdo);

    /// <summary>El bastón superior del apoyo derecho (B85), o null.</summary>
    public BastonPropuesto? BastonDerecho => Baston(Lecho.Superior, UbicacionDeBaston.ExtremoDerecho);

    /// <summary>El bastón inferior del centro (B81), o null.</summary>
    public BastonPropuesto? BastonCentral => Baston(Lecho.Inferior, UbicacionDeBaston.Centro);

    /// <summary>El estribo (F50).</summary>
    public VarillaCorrugada? Estribo => Armado?.Tramos.FirstOrDefault()?.Cortante.Estribo;

    /// <summary>Las ramas de los estribos (X91).</summary>
    public int Ramas => Armado?.Tramos.FirstOrDefault()?.Cortante.Ramas ?? 2;

    /// <summary>La varilla de piel (F99), o null si el motor no la pide.</summary>
    public VarillaCorrugada? Piel => Armado?.Tramos.FirstOrDefault() is { PielPorCara: > 0 } t ? t.Piel : null;

    /// <summary>Los estribos como los dice el motor: «25-25-20» (para el cuadro).</summary>
    public string Estribos => Armado?.Tramos.FirstOrDefault()?.Cortante.FormatoCadLink ?? string.Empty;

    private BastonPropuesto? Baston(Lecho lecho, UbicacionDeBaston donde)
    {
        var bastones = Armado?.Tramos.FirstOrDefault()?.BastonesDeLaPieza ?? Array.Empty<BastonPropuesto>();
        return bastones.FirstOrDefault(b => b.Lecho == lecho && (b.Ubicacion == donde
                                                                  || (donde != UbicacionDeBaston.Centro && b.Ubicacion == UbicacionDeBaston.AmbosExtremos)));
    }
}

/// <summary>La hoja TRABE → los datos del detallador de vigas, y su propuesta.</summary>
public static class PropuestaDeTrabeDeConcreto
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>
    /// El armado que propone el motor para lo que tiene ahora la hoja TRABE. «celda» da el valor de una celda de
    /// TRABE por su dirección («F10»): un número, un texto o null.
    /// </summary>
    public static PropuestaDeTrabe Proponer(Func<string, object?> celda)
    {
        var datos = Datos(celda, out var motivo);

        if (datos is null)
        {
            return new PropuestaDeTrabe { SePropuso = false, Motivo = motivo };
        }

        try
        {
            var armado = DetalladorDeVigas.Detallar(datos);
            return new PropuestaDeTrabe { SePropuso = true, Datos = datos, Armado = armado };
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or ArithmeticException)
        {
            return new PropuestaDeTrabe { SePropuso = false, Datos = datos, Motivo = "el detallador de vigas no pudo con estos datos: " + e.Message };
        }
    }

    /// <summary>
    /// Los datos del detallador para lo que tiene ahora la hoja TRABE, o null (y por qué) si falta algo: una
    /// medida que no es positiva, un claro libre sin largo, una tabla de varillas sin las que se proponen.
    /// </summary>
    public static VigaContinuaDeConcreto? Datos(Func<string, object?> celda, out string motivo)
    {
        motivo = string.Empty;

        double N(string c) => Numero(celda(c)) ?? 0;

        var fc = N("F10");
        var fy = N("F12");
        var b = N("F25");
        var h = N("F26");
        var r = N("F27");
        var c1 = N("F29");
        var c2 = N("F30");
        var ln = N("F34");

        foreach (var (que, v) in new[] { ("f'c", fc), ("Fy", fy), ("b", b), ("h", h), ("Ln", ln) })
        {
            if (v <= 0)
            {
                motivo = $"la hoja TRABE no tiene {que} positivo";
                return null;
            }
        }

        // Las varillas de la tabla de la hoja que se proponen.
        var tabla = new List<VarillaCorrugada>();

        for (var f = 7; f <= 14; f++)
        {
            if (Numero(celda("AN" + f.ToString(Inv))) is { } o && CatalogoVarillas.Por(o.ToString(Inv)) is { } v)
            {
                tabla.Add(v);
            }
        }

        var longitudinales = tabla.Where(v => v.Octavos >= 4 - 1e-9 && v.Octavos <= 8 + 1e-9).OrderBy(v => v.Octavos).ToList();
        var estribos = tabla.Where(v => v.Octavos >= 3 - 1e-9 && v.Octavos <= 5 + 1e-9).OrderBy(v => v.Octavos).ToList();

        if (longitudinales.Count == 0 || estribos.Count == 0)
        {
            motivo = "la tabla de varillas de la hoja TRABE (AN7:AN14) no tiene varillas del #4 al #8 o estribos del #3 al #5";
            return null;
        }

        // Las envolventes a cada décimo, del eje del apoyo izquierdo (AT, cm) y en t·m, pasadas al paño.
        var estaciones = new List<EstacionDeEnvolvente>();
        var vi = N("F43") * 1000;
        var vd = N("F44") * 1000;
        var tu = Math.Abs(N("F46")) * 1e5;
        double V(double x) => vi - ((vi + vd) * x / ln);

        var puntos = new List<(double X, double Neg, double Pos)>();

        for (var k = 0; k <= 10; k++)
        {
            var f = (7 + k).ToString(Inv);
            puntos.Add((N("AT" + f) - (c1 / 2), Math.Max(0, N("AX" + f)), Math.Max(0, N("AY" + f))));
        }

        double Interpolar(double x, Func<(double X, double Neg, double Pos), double> valor)
        {
            if (x <= puntos[0].X)
            {
                return valor(puntos[0]);
            }

            for (var i = 0; i < puntos.Count - 1; i++)
            {
                if (x <= puntos[i + 1].X)
                {
                    var dx = puntos[i + 1].X - puntos[i].X;
                    return dx < 1e-9 ? valor(puntos[i + 1]) : valor(puntos[i]) + ((valor(puntos[i + 1]) - valor(puntos[i])) * (x - puntos[i].X) / dx);
                }
            }

            return valor(puntos[^1]);
        }

        // Como revisa la hoja: Mu(−) izq y der en los paños y Mu(+) en el máximo positivo.
        var xs = new List<double> { 0 };
        xs.AddRange(puntos.Select(p => p.X).Where(x => x > 1e-6 && x < ln - 1e-6));
        xs.Add(ln);
        var maximo = xs.OrderByDescending(x => Interpolar(x, p => p.Pos)).First();
        var muPos = Math.Max(0, N("F39"));

        foreach (var x in xs)
        {
            var neg = x == 0 ? Math.Max(N("F37"), 0) : x == ln ? Math.Max(N("F41"), 0) : Interpolar(x, p => p.Neg);
            var pos = Interpolar(x, p => p.Pos);

            if (x == maximo)
            {
                pos = Math.Max(pos, muPos);
            }

            estaciones.Add(new EstacionDeEnvolvente(x, pos * 1e5, -neg * 1e5, V(x), V(x), tu));
        }

        var agregado = (Convert.ToString(celda("F109"), Inv) ?? string.Empty).Contains("BAS", StringComparison.OrdinalIgnoreCase)
            ? AgregadoGrueso.Basaltico
            : AgregadoGrueso.Calizo;
        var tma = N("F11") > 0 ? N("F11") / 10 : 2.0;
        var paso = N("X98") > 0 ? N("X98") : 2.5;

        return new VigaContinuaDeConcreto(
            new[] { new ApoyoDeViga(c1 > 0 ? c1 : 25), new ApoyoDeViga(c2 > 0 ? c2 : 25) },
            new[] { new TramoDeVigaContinua(ln, SeccionDeViga.Rectangular(b, h), estaciones, Nombre: "Trabe") },
            new MaterialConcreto(fc, Agregado: agregado), new MaterialAcero(fy), Ductilidad.Baja,
            Recubrimiento: r > 0 ? r : 2.5, TamanoAgregado: tma, PasoDeSeparacion: paso)
        {
            DiametrosCorridos = longitudinales,
            DiametrosBastones = longitudinales,
            DiametrosEstribos = estribos,
            BastonesEnCama = false,
        };
    }

    /// <summary>Un número de una celda (también un texto que es número); null si no lo es.</summary>
    private static double? Numero(object? v) => v switch
    {
        double d => d,
        int i => i,
        long l => l,
        string s when double.TryParse(s.Trim(), NumberStyles.Float, Inv, out var n) => n,
        _ => null,
    };
}
