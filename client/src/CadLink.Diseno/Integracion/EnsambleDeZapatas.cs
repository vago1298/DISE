using CadLink.Diseno.Cimentacion;

namespace CadLink.Diseno.Integracion;

// ============================================================================
//  EL ENSAMBLE DE LAS ZAPATAS AISLADAS: LAS REACCIONES DE LA BASE DE CADA COLUMNA
//
//  Cada nudo de la base que es el arranque de una columna da una zapata aislada: la columna que
//  baja (con sus lados, su giro o su diámetro) y, por combinación, la acción de la columna sobre
//  la zapata en la convención de CargaEnCimentacion. La reacción R que da ETABS (JointReact) es lo
//  que el apoyo ejerce sobre la estructura, en ejes globales; la columna ejerce −R sobre la zapata,
//  que es lo que recibe CargaEnCimentacion.DesdeVectores:
//
//      P = F3,   Mx = M1,   My = −M2,   Vx = −F1,   Vy = −F2.
//
//  LOS CORTANTES VAN SIEMPRE. El programa original descartaba el cortante de la base en su
//  análisis de la cimentación y perdía el momento V·H entre el punto donde ETABS da la reacción y
//  el fondo de la zapata (revisión técnica, problema 6). La NTC-Cimentaciones 2023, 3.2.1.2.6, pide
//  tomar explícitamente el cortante en la base y los momentos de volteo: aquí Vx y Vy viajan con
//  cada combinación y la zapata suma V·H (ZapataAislada).
//
//  LAS COMBINACIONES. Las de diseño llevan su marca de sismo y el factor de sus permanentes, con
//  el que la zapata factoriza su peso propio y el del dado; las de servicio van con factor
//  unitario (NTC-Cimentaciones 3.3.1). Una combinación de varios valores (espectral o envolvente)
//  se vuelve las ocho esquinas de la caja de P, Mx y My, con el signo de Vy junto al de Mx y el de
//  Vx junto al de My (así V·H suma al momento: los dos van juntos en el volteo). Es lo que pide
//  la NTC-Cimentaciones 3.2.1.2.3 y la NTC-Sismo 2.5: los signos más desfavorables.
//
//  Escrito desde cero para CadLink (el original leía las reacciones por caso en
//  extractor_completo.py y las combinaba con la E.060).
// ============================================================================

/// <summary>Una zapata aislada armada desde la reacción de la base de una columna.</summary>
public sealed class ZapataEnsamblada
{
    /// <summary>La columna que arranca en el nudo.</summary>
    public required BarraDelModelo Columna { get; init; }

    /// <summary>El nudo de la base con sus reacciones.</summary>
    public required ApoyoDelModelo Apoyo { get; init; }

    /// <summary>El eje («2-B»).</summary>
    public string Eje { get; init; } = string.Empty;

    /// <summary>«C3 (N1)»: la columna que baja.</summary>
    public string Nombre => Columna.Identificacion;

    /// <summary>Lo que baja a la zapata: la columna con sus lados y su giro respecto a x (la zapata va alineada con x–y).</summary>
    public required ElementoSobreZapata Elemento { get; init; }

    /// <summary>Las combinaciones últimas (factorizadas).</summary>
    public IReadOnlyList<CargaEnCimentacion> Ultimas { get; init; } = Array.Empty<CargaEnCimentacion>();

    /// <summary>Las de servicio.</summary>
    public IReadOnlyList<CargaEnCimentacion> Servicio { get; init; } = Array.Empty<CargaEnCimentacion>();

    /// <summary>Lo que hay que avisar.</summary>
    public List<string> Avisos { get; } = new();

    /// <summary>Los datos para DisenoDeZapataAislada.Proponer.</summary>
    /// <param name="concreto">El concreto de la zapata.</param>
    /// <param name="acero">El acero.</param>
    /// <param name="desplante">Profundidad de desplante, cm.</param>
    /// <param name="nombre">Cómo se llama.</param>
    /// <param name="alturaDeLasFuerzas">Altura, sobre la cara superior de la zapata, del nudo donde ETABS da la reacción, cm.</param>
    /// <param name="linderoX">−1, 0 o +1: la columna al ras del borde −x o +x (lindero), o volado en los dos lados.</param>
    /// <param name="linderoY">Lo mismo en y.</param>
    /// <param name="espigas">Las varillas de la columna que bajan; si no, las mínimas.</param>
    public DatosDeZapataAislada ParaElMotor(
        MaterialConcreto concreto, MaterialAcero acero, double desplante, string nombre = "", double alturaDeLasFuerzas = 0, int linderoX = 0,
        int linderoY = 0, EspigasDeColumna? espigas = null) => new()
        {
            Nombre = string.IsNullOrWhiteSpace(nombre) ? Nombre : nombre,
            Columna = Elemento,
            Desplante = desplante,
            Concreto = concreto,
            Acero = acero,
            AlturaDeLasFuerzas = alturaDeLasFuerzas,
            LinderoX = linderoX,
            LinderoY = linderoY,
            Espigas = espigas
        };
}

/// <summary>Lo que sale del ensamble de zapatas.</summary>
public sealed class ZapatasDelModelo
{
    /// <summary>Una por columna que arranca en un apoyo.</summary>
    public List<ZapataEnsamblada> Zapatas { get; } = new();

    /// <summary>Lo que hay que avisar.</summary>
    public List<string> Avisos { get; } = new();
}

/// <summary>El ensamble de las zapatas aisladas desde las reacciones de la base.</summary>
public static class EnsambleDeZapatas
{
    /// <summary>Una zapata por cada nudo de la base donde arranca una columna.</summary>
    public static ZapatasDelModelo Ensamblar(ModeloDeFuerzas m, SeleccionDeCombinaciones s, OpcionesDeEnsamble? opciones = null)
    {
        var o = opciones ?? new OpcionesDeEnsamble();
        var r = new ZapatasDelModelo();
        var diseno = s.Diseno.Where(d => m.Leidas.Contains(d.Nombre)).ToList();
        var servicio = s.Servicio.Where(m.Leidas.Contains).ToList();
        var columnas = m.Barras.Where(b => b.Tipo == TipoDeBarra.Columna).ToList();
        var sinColumna = 0;

        foreach (var a in m.Apoyos)
        {
            var c = columnas.FirstOrDefault(b => b.NudoInferior.Length > 0 && string.Equals(b.NudoInferior, a.Nudo, StringComparison.Ordinal))
                    ?? columnas.FirstOrDefault(b => Math.Abs(b.Inferior.X - a.Posicion.X) <= 1 && Math.Abs(b.Inferior.Y - a.Posicion.Y) <= 1
                                                    && Math.Abs(b.Inferior.Z - a.Posicion.Z) <= 1);

            if (c is null)
            {
                sinColumna++;
                continue;
            }

            if (c.Seccion.Forma == FormaDeSeccion.Otra || !c.Seccion.TieneMedidas)
            {
                r.Avisos.Add($"La columna {c.Identificacion} no es rectangular ni circular: su zapata no se propone.");
                continue;
            }

            var avisos = new List<string>();
            var ultimas = new List<CargaEnCimentacion>();
            var deServicio = new List<CargaEnCimentacion>();

            foreach (var d in diseno)
            {
                ultimas.AddRange(Cargas(a, d.Nombre, d.ConSismo, d.FactorDePermanentes, avisos));
            }

            foreach (var n in servicio)
            {
                deServicio.AddRange(Cargas(a, n, false, 1.0, avisos));
            }

            var z = new ZapataEnsamblada
            {
                Columna = c,
                Apoyo = a,
                Eje = EjeDeLaZapata(m, a.Posicion.X, a.Posicion.Y, o),
                Elemento = c.Seccion.Forma == FormaDeSeccion.Circular
                    ? ElementoSobreZapata.DeDiametro(c.Seccion.T3)
                    : ElementoSobreZapata.Rectangular(c.Seccion.T3, c.Seccion.T2, c.Angulo),
                Ultimas = ultimas,
                Servicio = deServicio
            };
            z.Avisos.AddRange(avisos.Distinct());
            r.Zapatas.Add(z);
        }

        if (sinColumna > 0)
        {
            r.Avisos.Add($"{sinColumna} nudo(s) de la base no son el arranque de una columna (muros u otros apoyos): su cimentación no se propone aquí.");
        }

        return r;
    }

    /// <summary>
    /// Las cargas de una combinación en la convención de CargaEnCimentacion: una con un solo valor;
    /// las ocho esquinas con varios (ver el encabezado).
    /// </summary>
    public static IReadOnlyList<CargaEnCimentacion> Cargas(ApoyoDelModelo a, string combinacion, bool conSismo, double factorDePermanentes, List<string> avisos)
    {
        if (!a.Reacciones.TryGetValue(combinacion, out var renglones) || renglones.Count == 0)
        {
            avisos.Add($"El nudo {a.Nudo} no tiene reacción de «{combinacion}»: la zapata se revisa sin esa combinación.");
            return Array.Empty<CargaEnCimentacion>();
        }

        // La acción de la columna sobre la zapata (−R) en la convención del motor.
        var acciones = renglones.Select(x => CargaEnCimentacion.DesdeVectores(combinacion, -x.F3, -x.M1, -x.M2, -x.F1, -x.F2)).ToList();
        var pasos = renglones.Select(x => x.Paso.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count();

        if (pasos <= 1 && acciones.Count == 1)
        {
            return new[] { acciones[0] with { ConSismo = conSismo, FactorDePermanentes = factorDePermanentes } };
        }

        var salida = new List<CargaEnCimentacion>();
        var (pMax, pMin) = (acciones.Max(x => x.P), acciones.Min(x => x.P));
        var (mxMax, mxMin) = (acciones.Max(x => x.Mx), acciones.Min(x => x.Mx));
        var (myMax, myMin) = (acciones.Max(x => x.My), acciones.Min(x => x.My));
        var (vxMax, vxMin) = (acciones.Max(x => x.Vx), acciones.Min(x => x.Vx));
        var (vyMax, vyMin) = (acciones.Max(x => x.Vy), acciones.Min(x => x.Vy));

        foreach (var sp in new[] { 1, -1 })
        {
            foreach (var sx in new[] { 1, -1 })
            {
                foreach (var sy in new[] { 1, -1 })
                {
                    var nombre = $"{combinacion} (P{(sp > 0 ? "+" : "−")} Mx{(sx > 0 ? "+" : "−")} My{(sy > 0 ? "+" : "−")})";
                    salida.Add(new CargaEnCimentacion(nombre,
                        EnsambleDeColumnas.Esquina(pMax, pMin, sp),
                        EnsambleDeColumnas.Esquina(mxMax, mxMin, sx),
                        EnsambleDeColumnas.Esquina(myMax, myMin, sy),
                        EnsambleDeColumnas.Esquina(vxMax, vxMin, sy),
                        EnsambleDeColumnas.Esquina(vyMax, vyMin, sx))
                    {
                        ConSismo = conSismo,
                        FactorDePermanentes = factorDePermanentes
                    });
                }
            }
        }

        return salida;
    }

    private static string EjeDeLaZapata(ModeloDeFuerzas m, double x, double y, OpcionesDeEnsamble o) =>
        string.Join("-", m.Ejes.Where(e => e.Distancia(x, y) <= o.ToleranciaDeEje).OrderBy(e => Math.Abs(e.Ux)).Select(e => e.Nombre).Distinct(StringComparer.Ordinal));
}
