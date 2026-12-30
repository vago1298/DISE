using System.Globalization;

namespace CadLink.Memorias.Calculo;

// ============================================================================
//  FRES Y FSIT COMO LOS CALCULA PRODISIS 4, CON LA a0r Y LA c QUE CAPTURA EL USUARIO
//
//  «Que calcule fres y fsit como prodisis» (el usuario, ronda 11). PRODISIS 4 (INEEL/CFE) da, con la
//  longitud y la latitud del sitio, la respuesta en roca: a0r, c, el periodo de retorno optimo y la
//  velocidad y el desplazamiento maximos. CadLink NO trae sus datos de peligro ni los lee (no se pueden
//  distribuir): el usuario corre su PRODISIS y captura lo que le da. Lo que sigue, del MDOC CFE 2015
//  (Diseño por Sismo, 3.1.6), es metodo y aqui se hace con codigo propio:
//
//    1. a0r y c se limitan (tabla 1.11, nivel de referencia): a0r_ED de 32 a 490 cm/s², c_ED de 80 a
//       1 225 cm/s².
//    2. La zona sale de a0r_ED (tabla 1.3): A < 50, B de 50 a 100, C de 100 a 200, D desde 200 cm/s².
//    3. Terreno tipo I (roca): FSit = 1 y FRes = c_ED / a0r_ED. El manual no da una formula para la roca:
//       PRODISIS usa el espectro del sitio (la meseta entre la aceleracion del terreno); la hoja de la
//       empresa, en cambio, toma un FRes fijo de su tabla (4.2, 2.81, 2.79...).
//       Terrenos II y III: las formulas lineales de las tablas 1.9 (FSit) y 1.10 (FRes), por zona, con
//       a0 = a0r_ED (abajo, en Factores).
//    4. a0 = a0r_ED · FSit y c = a0 · FRes, con los limites del terreno (tabla 1.11): I de 32 a 490 y de 80
//       a 1 225; II de 80 a 690 y de 320 a 2 000; III de 94 a 752 y de 390 a 2 256 cm/s². El FRes que
//       queda es c / a0 ya limitados.
//    5. a0 y c se multiplican por el factor de importancia FIE.
//
//  Es exactamente lo que hacen C8 y C9 de ESPECTRO (ER) MOC 2015 con el FSit de R16 y el FRes de S16: por
//  eso «como PRODISIS» pone FSit y FRes (los del paso 3) en R16 y S16 y la hoja hace lo demas
//  (RespuestaEnRocaDeHoja). Aqui no hay nada de la hoja: solo numeros.
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>Lo que calcula CadLink como PRODISIS con la a0r y la c del sitio, el terreno y el FIE (ver el encabezado del archivo).</summary>
/// <param name="A0r">La a0r capturada (cm/s²).</param>
/// <param name="C">La c capturada (cm/s²).</param>
/// <param name="Terreno">1, 2 o 3 (I, II, III).</param>
/// <param name="Fie">El factor de importancia.</param>
/// <param name="A0rEd">a0r limitada a 32-490.</param>
/// <param name="CEd">c limitada a 80-1 225.</param>
/// <param name="Zona">A, B, C o D, por a0r_ED (tabla 1.3).</param>
/// <param name="FSit">El factor de sitio (paso 3): el que va en la hoja.</param>
/// <param name="FRes">El factor de respuesta (paso 3): el que va en la hoja.</param>
/// <param name="A0Terreno">a0r_ED · FSit con los limites del terreno, sin FIE.</param>
/// <param name="CTerreno">A0Terreno · FRes con los limites del terreno, sin FIE.</param>
/// <param name="A0">a0 de diseño: A0Terreno · FIE.</param>
/// <param name="CDiseno">c de diseño: CTerreno · FIE.</param>
public sealed record FactoresDeSitio(double A0r, double C, int Terreno, double Fie, double A0rEd, double CEd, string Zona,
    double FSit, double FRes, double A0Terreno, double CTerreno, double A0, double CDiseno)
{
    /// <summary>El FRes que queda con a0 y c ya limitados por el terreno: c / a0.</summary>
    public double FResFinal => CTerreno / A0Terreno;

    /// <summary>I, II o III.</summary>
    public string TerrenoRomano => FactoresDeSitioMdoc.Romano(Terreno);

    public bool A0rLimitada => A0rEd != A0r;

    public bool CLimitada => CEd != C;

    /// <summary>El limite del terreno cambio a0 (a0r_ED · FSit no cabia).</summary>
    public bool A0Limitada => Math.Abs(A0Terreno - (A0rEd * FSit)) > 1e-9;

    /// <summary>El limite del terreno cambio c (a0 · FRes no cabia).</summary>
    public bool CDisenoLimitada => Math.Abs(CTerreno - (A0Terreno * FRes)) > 1e-9;
}

public static class FactoresDeSitioMdoc
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Los limites de a0r y c del nivel de referencia (tabla 1.11), cm/s².</summary>
    public static readonly (double Min, double Max) LimitesA0r = (32, 490);

    public static readonly (double Min, double Max) LimitesC = (80, 1225);

    /// <summary>Los limites de a0 por tipo de terreno (tabla 1.11), cm/s².</summary>
    public static (double Min, double Max) LimitesA0(int terreno) => terreno switch
    {
        1 => (32, 490),
        2 => (80, 690),
        3 => (94, 752),
        _ => throw new ArgumentOutOfRangeException(nameof(terreno), "El tipo de terreno es 1, 2 o 3."),
    };

    /// <summary>Los limites de c por tipo de terreno (tabla 1.11), cm/s².</summary>
    public static (double Min, double Max) LimitesCDeTerreno(int terreno) => terreno switch
    {
        1 => (80, 1225),
        2 => (320, 2000),
        3 => (390, 2256),
        _ => throw new ArgumentOutOfRangeException(nameof(terreno), "El tipo de terreno es 1, 2 o 3."),
    };

    /// <summary>
    /// La zona por la a0r (tabla 1.3): A si 0 &lt; a0r &lt; 50, B de 50 a 100, C de 100 a 200, D desde 200 cm/s²; vacio si a0r no es
    /// positiva.
    /// </summary>
    public static string Zona(double a0r) =>
        !(a0r > 0) ? string.Empty : a0r < 50 ? "A" : a0r < 100 ? "B" : a0r < 200 ? "C" : "D";

    /// <summary>
    /// FRes y FSit (paso 3), con a0r_ED y c_ED ya limitados. Terreno I: FSit = 1 y FRes = c_ED / a0r_ED. Terrenos II y III, por la
    /// zona de a0r_ED (a = a0r_ED, tablas 1.9 y 1.10):
    /// <code>
    ///        terreno II                         terreno III
    ///   A    FSit 2.6        FRes 3.8          FSit 3.0        FRes 4.2
    ///   B    2.6 − 0.2·u     3.8 − 0.2·u       3.0 − 0.3·u     4.2 − 0.3·u      u = (a − 50) / 50
    ///   C    2.4 − 0.3·u     3.6 − 0.2·u       2.7 − 0.4·u     3.9 − 0.3·u      u = (a − 100) / 100
    ///   D    2.1 − 0.5·u     3.4 − 0.5·u       2.3 − 0.6·u     3.6 − 0.6·u      u = (a − 200) / 290
    /// </code>
    /// </summary>
    public static (double FRes, double FSit) Factores(double a0rEd, double cEd, int terreno)
    {
        if (terreno == 1)
        {
            return (cEd / a0rEd, 1.0);
        }

        if (terreno is not (2 or 3))
        {
            throw new ArgumentOutOfRangeException(nameof(terreno), "El tipo de terreno es 1, 2 o 3.");
        }

        var a = a0rEd;
        var ii = terreno == 2;

        switch (Zona(a))
        {
            case "A":
                return ii ? (3.8, 2.6) : (4.2, 3.0);
            case "B":
            {
                var u = (a - 50) / 50;
                return ii ? (3.8 - (0.2 * u), 2.6 - (0.2 * u)) : (4.2 - (0.3 * u), 3.0 - (0.3 * u));
            }
            case "C":
            {
                var u = (a - 100) / 100;
                return ii ? (3.6 - (0.2 * u), 2.4 - (0.3 * u)) : (3.9 - (0.3 * u), 2.7 - (0.4 * u));
            }
            default:
            {
                var u = (a - 200) / 290;
                return ii ? (3.4 - (0.5 * u), 2.1 - (0.5 * u)) : (3.6 - (0.6 * u), 2.3 - (0.6 * u));
            }
        }
    }

    /// <summary>
    /// Todo el calculo (pasos 1 a 5), o null si falta algo: a0r o c que no son numeros positivos, un terreno que no es 1, 2 o 3,
    /// o un FIE que no es positivo.
    /// </summary>
    public static FactoresDeSitio? Calcular(double a0r, double c, int terreno, double fie = 1.0)
    {
        if (!(a0r > 0) || !(c > 0) || !double.IsFinite(a0r) || !double.IsFinite(c) || terreno is not (1 or 2 or 3) || !(fie > 0) || !double.IsFinite(fie))
        {
            return null;
        }

        var a0rEd = Limitar(a0r, LimitesA0r);
        var cEd = Limitar(c, LimitesC);
        var (fres, fsit) = Factores(a0rEd, cEd, terreno);
        var a0 = Limitar(a0rEd * fsit, LimitesA0(terreno));
        var cc = Limitar(a0 * fres, LimitesCDeTerreno(terreno));
        return new FactoresDeSitio(a0r, c, terreno, fie, a0rEd, cEd, Zona(a0rEd), fsit, fres, a0, cc, a0 * fie, cc * fie);
    }

    /// <summary>«I», «II» o «III» (también «1», «Tipo II», «terreno III») como 1, 2 o 3; null si no es uno de esos.</summary>
    public static int? Terreno(string? texto)
    {
        var t = (texto ?? string.Empty).Trim().ToUpperInvariant();

        foreach (var quitar in new[] { "TERRENO", "TIPO", "DE", "SUELO" })
        {
            t = t.Replace(quitar, " ", StringComparison.Ordinal);
        }

        return t.Trim() switch
        {
            "I" or "1" => 1,
            "II" or "2" => 2,
            "III" or "3" => 3,
            _ => null,
        };
    }

    public static string Romano(int terreno) => terreno switch { 1 => "I", 2 => "II", 3 => "III", _ => "?" };

    private static double Limitar(double x, (double Min, double Max) l) => Math.Min(Math.Max(x, l.Min), l.Max);

    // ---------------------------------------------------------------- ¿de donde sale? (en palabras, con los numeros)

    /// <summary>De donde sale la zona: la tabla 1.3 con a0r_ED.</summary>
    public static string DeDondeZona(FactoresDeSitio f) =>
        $"Tabla 1.3 del MDOC con a0r = {N(f.A0rEd, 2)} cm/s²{(f.A0rLimitada ? $" (la capturada, {N(f.A0r, 2)}, limitada a 32-490)" : string.Empty)}: " +
        f.Zona switch
        {
            "A" => "menor que 50, zona A.",
            "B" => "de 50 a 100, zona B.",
            "C" => "de 100 a 200, zona C.",
            _ => "200 o más, zona D.",
        };

    /// <summary>De donde sale FSit, con sus numeros.</summary>
    public static string DeDondeFSit(FactoresDeSitio f)
    {
        if (f.Terreno == 1)
        {
            return "Terreno tipo I (roca): FSit = 1, como PRODISIS.";
        }

        var (texto, _) = Formulas(f);
        return $"Tabla 1.9, terreno tipo {f.TerrenoRomano}, zona {f.Zona} (a0r = {N(f.A0rEd, 2)} cm/s²): FSit = {texto} = {N(f.FSit, 3)}.";
    }

    /// <summary>De donde sale FRes, con sus numeros.</summary>
    public static string DeDondeFRes(FactoresDeSitio f)
    {
        if (f.Terreno == 1)
        {
            return $"Terreno tipo I (roca): FRes = c / a0r = {N(f.CEd, 2)} / {N(f.A0rEd, 2)} = {N(f.FRes, 3)}, como PRODISIS (el manual no da fórmula para la roca; " +
                   "PRODISIS usa el espectro del sitio)." + (f.CLimitada ? $" La c capturada ({N(f.C, 2)}) se limitó a 80-1 225 cm/s²." : string.Empty);
        }

        var (_, texto) = Formulas(f);
        return $"Tabla 1.10, terreno tipo {f.TerrenoRomano}, zona {f.Zona} (a0r = {N(f.A0rEd, 2)} cm/s²): FRes = {texto} = {N(f.FRes, 3)}.";
    }

    /// <summary>De donde sale a0 de diseño.</summary>
    public static string DeDondeA0(FactoresDeSitio f)
    {
        var (min, max) = LimitesA0(f.Terreno);
        return $"a0 = FSit · a0r = {N(f.FSit, 3)} · {N(f.A0rEd, 2)} = {N(f.A0rEd * f.FSit, 2)} cm/s²" +
               (f.A0Limitada ? $", limitada a {N(min, 0)}-{N(max, 0)} (tabla 1.11, terreno {f.TerrenoRomano}): {N(f.A0Terreno, 2)}" : string.Empty) +
               $"; por FIE = {N(f.Fie, 2)}: {N(f.A0, 2)} cm/s².";
    }

    /// <summary>De donde sale c de diseño.</summary>
    public static string DeDondeC(FactoresDeSitio f)
    {
        var (min, max) = LimitesCDeTerreno(f.Terreno);
        return $"c = FRes · a0 = {N(f.FRes, 3)} · {N(f.A0Terreno, 2)} = {N(f.A0Terreno * f.FRes, 2)} cm/s²" +
               (f.CDisenoLimitada ? $", limitada a {N(min, 0)}-{N(max, 0)} (tabla 1.11, terreno {f.TerrenoRomano}): {N(f.CTerreno, 2)}" : string.Empty) +
               $"; por FIE = {N(f.Fie, 2)}: {N(f.CDiseno, 2)} cm/s². El FRes que queda es c / a0 = {N(f.FResFinal, 3)}.";
    }

    /// <summary>Las formulas de FSit y FRes de los terrenos II y III, con el numero de a0r puesto.</summary>
    private static (string FSit, string FRes) Formulas(FactoresDeSitio f)
    {
        var a = N(f.A0rEd, 2);
        var ii = f.Terreno == 2;
        return f.Zona switch
        {
            "A" => ii ? ("2.6", "3.8") : ("3.0", "4.2"),
            "B" => ii ? ($"2.6 − 0.2·({a} − 50)/50", $"3.8 − 0.2·({a} − 50)/50") : ($"3.0 − 0.3·({a} − 50)/50", $"4.2 − 0.3·({a} − 50)/50"),
            "C" => ii ? ($"2.4 − 0.3·({a} − 100)/100", $"3.6 − 0.2·({a} − 100)/100") : ($"2.7 − 0.4·({a} − 100)/100", $"3.9 − 0.3·({a} − 100)/100"),
            _ => ii ? ($"2.1 − 0.5·({a} − 200)/290", $"3.4 − 0.5·({a} − 200)/290") : ($"2.3 − 0.6·({a} − 200)/290", $"3.6 − 0.6·({a} − 200)/290"),
        };
    }

    internal static string N(double v, int decimales) => v.ToString("F" + Math.Max(0, decimales).ToString(Inv), Inv);
}
