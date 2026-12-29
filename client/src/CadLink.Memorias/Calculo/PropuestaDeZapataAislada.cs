using System.Globalization;
using CadLink.Diseno;
using CadLink.Diseno.Cimentacion;

namespace CadLink.Memorias.Calculo;

// ============================================================================
//  LA PROPUESTA DEL MOTOR PARA UNA ZAPATA DE LA HOJA ZAPATA AISLADA - NTC 2023
//
//  El boton «PROPONER LAS ZAPATAS» de la hoja ETABS (Macros/CadLinkZapatas.bas) pone cada renglon en
//  ZAPATA AISLADA, como «CALCULAR TODAS LAS ZAPATAS», y le pide aqui su zapata al dimensionamiento
//  automatico de CadLink (CadLink.Diseno: DisenoDeZapataAislada.Proponer), con todas sus demandas de
//  una vez (el motor no tiene los 12 renglones de COMBINACIONES). Despues el boton escribe B, L, h y la
//  parrilla inferior en el renglon y lo calcula con la hoja.
//
//  Los datos del motor salen de la hoja por sus nombres definidos (za_...), como los arman las pruebas
//  que comparan la hoja con el motor (tools/prueba-hojas-ntc/ZapataAislada.cs, MotorZA): la columna, su
//  f'c y su posicion; el desplante, la altura de las fuerzas, el recubrimiento, los pesos y la carga
//  sobre el relleno; los materiales; el terreno (r de diseño, capacidad neta, parametros del suelo o
//  presion admisible, con su zona); los criterios (friccion con el suelo y en la junta, asentamiento,
//  colindancia, λs, elemento aislado). Y lo que la hoja tiene UNO PARA TODAS sus zapatas se le fija al
//  motor, para que la hoja revise la propuesta igual que el: la capa de abajo, la parrilla superior (la
//  de la hoja, o ninguna si dice «NO») y las espigas. La varilla de cada direccion es la del renglon
//  (o la de la hoja si el renglon no la trae): el motor elige su separacion. Asi B y L salen en pasos
//  de 5 cm (los volados), h en pasos de 5 cm y las separaciones en pasos de 2.5 cm. Solo si con esa
//  varilla no hay zapata que cumpla (ni a 10 cm da el acero que hace falta, y subir h sube el minimo)
//  se prueban las que siguen en la lista de la hoja (#3, #4, #5, #6, #8, #10, #12), y se dice.
//
//  Lo que el motor no resuelve y la hoja si: la columna desplazada del centro (x0, y0) en una direccion
//  sin colindancia (Proponer la pone al centro). Entonces no hay propuesta y se dice por que; tampoco si
//  un dato de la hoja no se entiende, si la hoja no tiene espigas (con cero nunca cumple 6.10.3.4.1) o si
//  el motor no encuentra una zapata que cumpla: una de lindero o de esquina que pide mas de 1.5 veces el
//  area de la centrada (lleva trabe de liga: su ancho efectivo no pasa mucho del de la columna). El boton
//  deja el renglon como estaba y lo dice.
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>Una demanda como la escribe «CALCULAR TODAS LAS ZAPATAS» en COMBINACIONES: t y t·m, P positiva en compresión.</summary>
public sealed record DemandaDeZapata(string Nombre, bool ConSismo, double FactorDePermanentes, double P, double Mx, double My, double Vx, double Vy);

/// <summary>Lo que dio el motor para una zapata de la hoja.</summary>
public sealed class PropuestaParaLaHoja
{
    /// <summary>Hay propuesta y cumple con el motor; si no, <see cref="Motivo"/> dice por qué.</summary>
    public bool SePropuso { get; init; }

    /// <summary>Por qué no hay propuesta (vacío si la hay).</summary>
    public string Motivo { get; init; } = string.Empty;

    /// <summary>Lo que hay que decir de una propuesta: que va con una varilla mayor que la del renglón (vacío si no).</summary>
    public string Aviso { get; init; } = string.Empty;

    /// <summary>Lo que dio Proponer (también cuando no cumple), o null si no se le pudo pedir.</summary>
    public ZapataAisladaPropuesta? Propuesta { get; init; }

    /// <summary>Lado en x, m.</summary>
    public double B => Propuesta is null ? 0 : Math.Round(Propuesta.Zapata.Lx / 100, 4);

    /// <summary>Lado en y, m.</summary>
    public double L => Propuesta is null ? 0 : Math.Round(Propuesta.Zapata.Ly / 100, 4);

    /// <summary>Peralte, cm.</summary>
    public double H => Propuesta?.Zapata.Espesor ?? 0;

    /// <summary>El número de la varilla de la parrilla inferior paralela a x.</summary>
    public double VarillaX => Propuesta?.Armado.InferiorX.Varilla.Octavos ?? 0;

    /// <summary>Su separación, cm.</summary>
    public double SeparacionX => Propuesta?.Armado.InferiorX.Separacion ?? 0;

    /// <summary>El número de la varilla paralela a y.</summary>
    public double VarillaY => Propuesta?.Armado.InferiorY.Varilla.Octavos ?? 0;

    /// <summary>Su separación, cm.</summary>
    public double SeparacionY => Propuesta?.Armado.InferiorY.Separacion ?? 0;

    /// <summary>El volumen de concreto de la zapata, m³.</summary>
    public double Volumen => B * L * H / 100;
}

/// <summary>Los datos de la hoja ZAPATA AISLADA para el motor y su propuesta.</summary>
public static class PropuestaDeZapataAislada
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>
    /// La propuesta del motor para la zapata que tiene ahora la hoja (<paramref name="valor"/> da el valor de un nombre definido
    /// za_..., como lo ve la macro), con esas demandas.
    /// </summary>
    public static PropuestaParaLaHoja Proponer(Func<string, object?> valor, IReadOnlyList<DemandaDeZapata> diseno, IReadOnlyList<DemandaDeZapata> servicio)
    {
        var malos = new List<string>();

        double Num(string nombre, string que, bool positivo = false)
        {
            var v = valor(nombre);

            if (Numero(v) is double d && double.IsFinite(d) && (!positivo || d > 0))
            {
                return d;
            }

            malos.Add($"{que} ({nombre}) {(Numero(v) is null ? "no es un número" : "no es positivo")}");
            return 0;
        }

        string Txt(string nombre) => Texto(valor(nombre)).Trim().ToUpperInvariant();
        bool Si(string nombre) => Txt(nombre) == "SI";

        VarillaCorrugada? Var(string nombre, string que)
        {
            var v = valor(nombre);
            var n = Numero(v);
            var varilla = n is double d ? CatalogoVarillas.Todas.FirstOrDefault(x => Math.Abs(x.Octavos - d) < 1e-9) : CatalogoVarillas.Por(Texto(v));

            if (varilla is null)
            {
                malos.Add($"{que} ({nombre} = «{Texto(v)}») no es una varilla del catálogo");
            }

            return varilla;
        }

        if (diseno.Count == 0)
        {
            return NoSe("no tiene demandas de diseño");
        }

        // La columna y dónde va (como _AUX de la hoja: lsx y lsy; el texto se compara sin mayúsculas, como Excel).
        var pos = Txt("za_pos");
        var circular = Txt("za_forma") == "CIRCULAR";
        var cx = Num("za_cx", "el lado de la columna en x", true);
        var cy = circular ? cx : Num("za_cy", "el lado de la columna en y", true);
        var fc = Num("za_fc", "el f'c de la zapata", true);
        var fcc = Num("za_fcc", "el f'c de la columna", true);
        var linderoX = pos is "LINDERO +X" or "ESQUINA +X +Y" or "ESQUINA +X -Y" ? 1 : pos is "LINDERO -X" or "ESQUINA -X +Y" or "ESQUINA -X -Y" ? -1 : 0;
        var linderoY = pos is "LINDERO +Y" or "ESQUINA +X +Y" or "ESQUINA -X +Y" ? 1 : pos is "LINDERO -Y" or "ESQUINA +X -Y" or "ESQUINA -X -Y" ? -1 : 0;
        var x0 = Num("za_x0", "el desplazamiento de la columna en x");
        var y0 = Num("za_y0", "el desplazamiento de la columna en y");

        // Lo que la hoja hace y el motor no: Proponer pone la columna al centro en la dirección sin colindancia.
        if ((linderoX == 0 && Math.Abs(x0) > 1e-9) || (linderoY == 0 && Math.Abs(y0) > 1e-9))
        {
            return NoSe($"la hoja ZAPATA AISLADA tiene la columna desplazada del centro ({(linderoX == 0 && Math.Abs(x0) > 1e-9 ? "x0" : "y0")} = "
                        + $"{Cifra(linderoX == 0 && Math.Abs(x0) > 1e-9 ? x0 : y0)} cm) y el dimensionamiento automático la pone al centro: ponga x0 = y0 = 0 en ZAPATA AISLADA o dé las medidas a mano");
        }

        var columna = circular ? ElementoSobreZapata.DeDiametro(cx) : ElementoSobreZapata.Rectangular(cx, cy);

        if (Math.Abs(fcc - fc) > 1e-9)
        {
            columna = columna with { Concreto = new MaterialConcreto(fcc) };
        }

        // El armado que fija la hoja: la varilla de cada dirección (la del renglón), la capa de abajo, la parrilla superior
        // y las espigas, las mismas para todas sus zapatas.
        var varX = Var("za_nbx", "la varilla en x");
        var varY = Var("za_nby", "la varilla en y");
        var sup = Si("za_sup");
        var supX = sup ? Var("za_nbsx", "la varilla superior en x") : null;
        var supY = sup ? Var("za_nbsy", "la varilla superior en y") : null;
        var ssx = sup ? Num("za_ssx", "la separación de la parrilla superior en x", true) : 0;
        var ssy = sup ? Num("za_ssy", "la separación de la parrilla superior en y", true) : 0;
        var nesp = Num("za_nesp", "el número de espigas");
        var varEsp = nesp > 0 ? Var("za_nbesp", "la varilla de las espigas") : null;

        // Sin espigas la hoja nunca cumple (6.10.3.4.1 pide 0.005·Ag que cruce la interfaz), y el motor supondría las mínimas.
        if (malos.Count == 0 && nesp <= 0)
        {
            return NoSe("la hoja ZAPATA AISLADA no tiene espigas (número = 0) y sin ellas no cumple «Acero que cruza la interfaz» (6.10.3.4.1): "
                        + "ponga las varillas de la columna que bajan a la zapata");
        }

        // El terreno, con su zona (la de la hoja: I, II o III).
        var zona = Txt("za_zona") switch { "III" => ZonaGeotecnica.III, "II" => ZonaGeotecnica.II, _ => ZonaGeotecnica.I };
        var forma = Txt("za_terr");
        TerrenoDeCimentacion? terreno = forma switch
        {
            "R DE DISEÑO" => TerrenoDeCimentacion.ConResistenciaDeDiseno(Num("za_r", "la capacidad de carga de diseño r", true) / 10, zona: zona),
            "CAPACIDAD NETA" => TerrenoDeCimentacion.ConCapacidadNeta(Num("za_qn", "la capacidad de carga neta", true) / 10, zona, Num("za_gs", "el peso volumétrico del suelo") * 1000),
            "PARÁMETROS DEL SUELO" => TerrenoDeCimentacion.ConParametros(new ParametrosDelSuelo
            {
                Comportamiento = Txt("za_suelo") == "COHESIVO" ? ComportamientoDelSuelo.Cohesivo : ComportamientoDelSuelo.Friccionante,
                CohesionAparente = Num("za_cu", "la cohesión") / 10, AnguloDeFriccion = Num("za_phi", "el ángulo de fricción"), PesoVolumetrico = Num("za_gs", "el peso volumétrico del suelo") * 1000,
                PesoSumergido = Num("za_gsum", "el peso volumétrico sumergido") * 1000,
                NivelFreatico = Si("za_hnaf") ? Num("za_naf", "la profundidad del nivel freático") * 100 : double.PositiveInfinity,
            }, zona),
            "PRESIÓN ADMISIBLE" => TerrenoDeCimentacion.ConPresionAdmisible(Num("za_qa", "la presión admisible", true) / 10, zona: zona),
            _ => null,
        };

        if (terreno is null)
        {
            malos.Add($"«{Texto(valor("za_terr"))}» no es una de las formas de dar el terreno de la hoja (za_terr)");
        }

        var criterios = new CriteriosDeZapata
        {
            PesoDelConcreto = Num("za_gc", "el peso volumétrico del concreto") * 1000, PesoDelRelleno = Num("za_gr", "el peso volumétrico del relleno") * 1000,
            CargaSobreElRelleno = Num("za_wp", "la carga sobre el relleno") * 1000,
            FriccionConElSuelo = Num("za_mus", "el coeficiente de fricción con el suelo") is var mu && mu > 0 ? mu : null,
            ModuloDelSuelo = Num("za_Es", "el módulo de elasticidad del suelo") is var es && es > 0 ? es / 10 : null, PoissonDelSuelo = Num("za_nu", "la relación de Poisson"),
            ConstruccionColindante = Si("za_colin"), FriccionEnLaJunta = Txt("za_junta") == "RUGOSA 6 MM" ? 1.0 : 0.6, DespreciarFactorDeTamano = Si("za_nols"),
            ElementoAislado = Si("za_aislado"),
        };
        var desplante = Num("za_Df", "la profundidad de desplante", true) * 100;
        var hf = Num("za_hf", "la altura de las fuerzas");
        var rec = Num("za_rec", "el recubrimiento", true);
        var fy = Num("za_fy", "el fy", true);

        if (malos.Count > 0 || varX is null || varY is null || terreno is null || (sup && (supX is null || supY is null)) || (nesp > 0 && varEsp is null))
        {
            return NoSe("datos de la hoja que el motor no entiende: " + string.Join("; ", malos.Distinct()));
        }

        var datos = new DatosDeZapataAislada
        {
            Nombre = Texto(valor("za_nombre")).Trim() is { Length: > 0 } n ? n : "Z-1",
            Columna = columna,
            Desplante = desplante,
            AlturaDeLasFuerzas = hf,
            Concreto = new MaterialConcreto(fc),
            Acero = new MaterialAcero(fy),
            Recubrimiento = rec,
            LinderoX = linderoX,
            LinderoY = linderoY,
            Espigas = nesp > 0 ? new EspigasDeColumna((int)Math.Round(nesp), varEsp!) : null,
            VarillaEnX = varX,
            VarillaEnY = varY,
            XEnLaCapaInferior = Txt("za_capa") != "Y",
            ParrillaSuperiorFija = true,
            SuperiorX = sup ? new ParrillaDeZapata(supX!, ssx) : null,
            SuperiorY = sup ? new ParrillaDeZapata(supY!, ssy) : null,
        };

        // Las demandas: las de diseño con su sismo y su factor de las permanentes; las de servicio con factor 1 (como la hoja).
        var ultimas = diseno.Select(d => CargaEnCimentacion.EnToneladas(d.Nombre, d.P, d.Mx, d.My, d.Vx, d.Vy) with
        {
            ConSismo = d.ConSismo, FactorDePermanentes = d.FactorDePermanentes,
        }).ToList();
        var deServicio = servicio.Select(d => CargaEnCimentacion.EnToneladas(d.Nombre, d.P, d.Mx, d.My, d.Vx, d.Vy) with { FactorDePermanentes = 1.0 }).ToList();
        var servicioOnull = deServicio.Count > 0 ? deServicio : null;
        var prop = DisenoDeZapataAislada.Proponer(datos, ultimas, terreno, criterios, servicioOnull);

        if (prop.Revision.Cumple)
        {
            return new PropuestaParaLaHoja { SePropuso = true, Propuesta = prop };
        }

        // No encontró una que cumpla: lo que dijo al dimensionar (la de lindero o de esquina que llegó a su tope de 1.5 veces el área
        // de la centrada, el lado máximo) o hasta dónde llegó, y lo que no cumple.
        var z = prop.Zapata;
        var tope = prop.Pasos.Any(p => p.Contains("1.5 veces el área", StringComparison.Ordinal));
        var ladoMaximo = prop.Pasos.Any(p => p.StartsWith("Se llegó al lado máximo", StringComparison.Ordinal));

        // Si no fue el terreno, la varilla del renglón no alcanzó (ni a 10 cm da el acero que hace falta, y subir h sube el mínimo):
        // se prueban las que siguen de la lista de la hoja, en las dos direcciones, hasta la primera con la que cumple. Se dice.
        if (!tope && !ladoMaximo)
        {
            var (bx, by) = (varX, varY);

            while (Siguiente(bx) is not null || Siguiente(by) is not null)
            {
                (bx, by) = (Siguiente(bx) ?? bx, Siguiente(by) ?? by);
                var otra = DisenoDeZapataAislada.Proponer(datos with { VarillaEnX = bx, VarillaEnY = by }, ultimas, terreno, criterios, servicioOnull);

                if (otra.Revision.Cumple)
                {
                    return new PropuestaParaLaHoja
                    {
                        SePropuso = true, Propuesta = otra,
                        Aviso = $"{TextoDeVarillas(bx, by)} (con {TextoDeVarillas(varX, varY)}, la del renglón, no había zapata que cumpliera)",
                    };
                }
            }
        }
        var fallas = string.Join(" · ", prop.Revision.Fallas.Select(f => f.Concepto).Distinct());
        string motivo;

        if (tope)
        {
            motivo = $"el dimensionamiento automático no encontró una zapata que cumpla: de {(linderoX != 0 && linderoY != 0 ? "esquina" : "lindero")}, con 1.5 veces el área "
                     + $"de la centrada ({z.Lx:0} × {z.Ly:0} cm) todavía no cumple con el terreno; lleva trabe de liga o va en una zapata combinada";
        }
        else if (ladoMaximo)
        {
            motivo = $"el dimensionamiento automático no encontró una zapata que cumpla: llegó al lado máximo ({z.Lx:0} × {z.Ly:0} cm) sin cumplir con el terreno";
        }
        else
        {
            motivo = $"el dimensionamiento automático no encontró una zapata que cumpla, ni con varillas mayores que {TextoDeVarillas(varX, varY)} (con las del renglón llegó a "
                     + $"{z.Lx:0} × {z.Ly:0} × {z.Espesor:0} cm)" + (fallas.Length > 0 ? "; no cumple: " + fallas : string.Empty);
        }

        return new PropuestaParaLaHoja { SePropuso = false, Motivo = motivo, Propuesta = prop };
    }

    private static PropuestaParaLaHoja NoSe(string motivo) => new() { SePropuso = false, Motivo = motivo };

    /// <summary>Las varillas de la lista de la hoja (VARILLAS de tools/hojas_ntc/zapata_aislada.py).</summary>
    private static readonly double[] DeLaHoja = { 3, 4, 5, 6, 8, 10, 12 };

    /// <summary>La varilla que sigue a esa en la lista de la hoja, o null si es la mayor.</summary>
    private static VarillaCorrugada? Siguiente(VarillaCorrugada v) =>
        DeLaHoja.Where(n => n > v.Octavos + 1e-9).Select(n => CatalogoVarillas.Numero(n)).FirstOrDefault();

    /// <summary>«#5 en x y en y» o «#5 en x y #6 en y».</summary>
    private static string TextoDeVarillas(VarillaCorrugada x, VarillaCorrugada y) => x == y ? $"{x.Nombre} en x y en y" : $"{x.Nombre} en x y {y.Nombre} en y";

    /// <summary>
    /// Un valor de la hoja como número (un texto que es número también; una celda vacía vale 0, como en las fórmulas de Excel); null si
    /// no lo es.
    /// </summary>
    private static double? Numero(object? v) => v switch
    {
        null => 0.0,
        string s when s.Trim().Length == 0 => 0.0,
        double d => d,
        int i => i,
        long l => l,
        short s => s,
        float f => f,
        decimal m => (double)m,
        string s when double.TryParse(s.Trim(), NumberStyles.Float, Inv, out var d) => d,
        _ => null,
    };

    private static string Texto(object? v) => v switch
    {
        null => string.Empty,
        string s => s,
        double d => d.ToString("R", Inv),
        IFormattable f => f.ToString(null, Inv),
        _ => v.ToString() ?? string.Empty,
    };

    private static string Cifra(double v) => v.ToString("0.##", Inv);
}
