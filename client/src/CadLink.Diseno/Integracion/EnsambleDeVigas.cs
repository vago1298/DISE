using System.Globalization;
using CadLink.Diseno.Concreto;
using CadLink.Diseno.Concreto.Vigas;

namespace CadLink.Diseno.Integracion;

// ============================================================================
//  EL ENSAMBLE DE LAS VIGAS CONTINUAS DESDE EL MODELO DE FUERZAS
//
//  En el modelo cada viga está partida en barras de nudo a nudo; el detallador quiere la viga
//  continua: sus apoyos con su ancho y sus tramos de paño a paño, con las envolventes en
//  estaciones medidas desde el paño izquierdo. Por nivel:
//
//    1. LÍNEAS. Las vigas horizontales del nivel se agrupan por dirección (1°) y alineación
//       (10 cm). La dirección de la línea se normaliza (ux > 0, o ux = 0 y uy > 0): «de izquierda
//       a derecha» es siempre lo mismo. Una barra dibujada al revés queda marcada como invertida.
//       Las inclinadas y las de sección no rectangular se avisan y no se diseñan.
//    2. APOYOS. Las columnas cuyo extremo superior está a la cota de la viga y cuya HUELLA (con su
//       ángulo y su punto de inserción) corta la línea; los muros (piers) del nivel, paralelos o
//       transversales. El ancho de un apoyo es lo que la huella ocupa a lo largo de la viga
//       (d2·|e2·u| + d3·|e3·u| en una columna girada; t/|sen θ| en un muro que la cruza
//       sesgado). Los apoyos que se tocan se funden.
//    3. CADENAS. Barras contiguas (5 cm), o separadas por un apoyo. Una viga que CRUZA a otra entre
//       columnas no es apoyo: la viga sigue continua (sus dos barras se encadenan).
//    4. APOYOS EN VIGAS Y VOLADIZOS. Fuera de las columnas y muros extremos —o en una cadena sin
//       ninguno, como una viga secundaria—, donde llega una viga de otra dirección la viga se apoya
//       en ella (apoyo «viga»); un extremo sin nada es la punta de un voladizo (apoyo «libre»).
//       Hace falta una columna o un muro, o dos vigas de apoyo, para diseñar.
//    5. TRAMOS de paño a paño (claro libre en vigas monolíticas, NTC-Concreto 2023, 6.3.2.1), con
//       las envolventes RECORTADAS EN EL PAÑO: Mu, Vu y Tu en el paño del apoyo (6.3.2.3.1,
//       6.3.2.4.1 y 6.3.2.5.2). Las estaciones son las de las barras dentro del claro más los dos
//       paños, interpolados; donde se unen dos barras se envuelve lo de las dos.
//
//  LOS SIGNOS. M3 no cambia con el sentido de la barra; V2 sí: en una barra invertida se cambia de
//  signo para que todo el claro quede con V = −dM/dx de izquierda a derecha. La torsión T, como la
//  fuerza axial, no depende del sentido del eje 1 (el original la cambiaba de signo; no tenía
//  efecto porque el diseño usa |T|). Una viga con el eje 2 girado 180° cambia el signo de M3 y V2;
//  girado 90° no se diseña (su flexión principal sería M2).
//
//  EL CORTANTE GRAVITACIONAL Vg DE 8.3.5.1. Es el cortante isostático de la carga gravitacional
//  factorizada de la combinación con sismo. Del análisis de la viga continua se obtiene sin
//  suponer la forma de la carga: V_iso(x) = V(x) + (M(Ln) − M(0))/Ln (se quita la parte de los
//  momentos de los extremos). Con la combinación gravitacional elegida es exacto. Si no se eligió,
//  se usa cada combinación de diseño con sismo: el sismo solo da momentos lineales en el claro, así
//  que su cortante es constante y la corrección lo quita entero; en una combinación espectral
//  (renglones Max y Min) la parte gravitacional es el promedio de los dos.
//
//  LA CARGA AXIAL de la combinación con sismo que pide el detallador (5.5.3.1, 8.3.5.2) se toma
//  como la MENOR compresión del claro (o la mayor tensión): aumentar Pu aumenta Vc, así que es el
//  lado seguro del cortante. La mayor compresión se reporta aparte para 6.3.1.1.
//
//  Adaptado de motor/etabs/oapi/conversor_edificio.py (_lineas, _cadenas, _apoyos, _apoyo_muro,
//  _viga_transversal, _apoyos_viga_y_libres, _portico, _tramo y _nombre_eje) de STRUCTURAL
//  DESIGN (© 2026 Luis Maldonado de la Torre, licencia MIT; ver AGRADECIMIENTOS.md). Las ecuaciones
//  son las de la NTC-Concreto 2023.
// ============================================================================

/// <summary>Las tolerancias del ensamble (las del programa original, en cm).</summary>
public sealed class OpcionesDeEnsamble
{
    /// <summary>Dos vigas con direcciones a menos de esto son paralelas, grados.</summary>
    public double ToleranciaDeAngulo { get; init; } = 1.0;

    /// <summary>Desplazamiento máximo entre los ejes de las vigas de una misma línea, cm.</summary>
    public double ToleranciaDeEje { get; init; } = 10.0;

    /// <summary>Separación máxima entre barras que se encadenan, cm.</summary>
    public double ToleranciaContigua { get; init; } = 5.0;

    /// <summary>Holgura para detectar y fundir apoyos, cm.</summary>
    public double ToleranciaDeApoyo { get; init; } = 3.0;

    /// <summary>Un claro más corto que esto se absorbe en el apoyo, cm.</summary>
    public double ClaroMinimo { get; init; } = 30.0;

    /// <summary>Distancia en planta entre columnas de una misma pila, cm.</summary>
    public double ToleranciaDePila { get; init; } = 10.0;

    /// <summary>Diferencia de cota para tomar el extremo de una columna a la altura de una viga, cm.</summary>
    public double ToleranciaDeCota { get; init; } = 10.0;
}

/// <summary>Un apoyo de una viga continua: su extensión a lo largo de la viga y qué es.</summary>
/// <param name="Inicio">Abscisa del borde izquierdo sobre la línea de la viga, cm.</param>
/// <param name="Fin">Abscisa del borde derecho, cm.</param>
/// <param name="Tipo">Columna, muro, viga o extremo libre.</param>
/// <param name="AnchoNormal">Dimensión normal a la viga, cm (la de la columna, para bw ≤ bc).</param>
/// <param name="Elementos">Los elementos que lo forman («C3 (N1)», «M1 (N1)»).</param>
public sealed record ApoyoEnsamblado(double Inicio, double Fin, TipoDeApoyo Tipo, double AnchoNormal, IReadOnlyList<string> Elementos)
{
    /// <summary>Lo que mide a lo largo de la viga, cm.</summary>
    public double Ancho => Fin - Inicio;

    /// <summary>«C3 (N1)+M1 (N1)».</summary>
    public string Nombre => string.Join("+", Elementos.Distinct());

    /// <summary>El apoyo como lo pide el detallador.</summary>
    /// <param name="recubrimiento">Recubrimiento del apoyo hasta su núcleo, cm.</param>
    public ApoyoDeViga ParaElMotor(double recubrimiento = 4.0) =>
        new(Math.Max(0.0, Ancho), Tipo, Tipo == TipoDeApoyo.Columna ? AnchoNormal : 0.0, recubrimiento);
}

/// <summary>Una barra del modelo puesta sobre la línea de su viga continua.</summary>
/// <param name="Barra">La barra.</param>
/// <param name="Inicio">Abscisa de su extremo izquierdo sobre la línea, cm.</param>
/// <param name="Fin">Abscisa de su extremo derecho, cm.</param>
/// <param name="Invertida">El nudo I está a la derecha: la barra se dibujó de derecha a izquierda.</param>
public sealed record PiezaDeViga(BarraDelModelo Barra, double Inicio, double Fin, bool Invertida);

/// <summary>Un tramo de la viga continua, de paño a paño, con sus envolventes.</summary>
public sealed class TramoEnsamblado
{
    /// <summary>Su posición en la viga, desde 0.</summary>
    public int Indice { get; init; }

    /// <summary>«N1 Eje B, tramo 2 (B12)».</summary>
    public string Nombre { get; init; } = string.Empty;

    /// <summary>Abscisa del paño izquierdo sobre la línea, cm.</summary>
    public double CaraIzquierda { get; init; }

    /// <summary>Abscisa del paño derecho, cm.</summary>
    public double CaraDerecha { get; init; }

    /// <summary>Ln, cm.</summary>
    public double ClaroLibre => CaraDerecha - CaraIzquierda;

    /// <summary>La barra que pasa por el centro del tramo: da la sección y la etiqueta.</summary>
    public required BarraDelModelo BarraCentral { get; init; }

    /// <summary>Las barras del modelo que forman el tramo.</summary>
    public IReadOnlyList<string> Barras { get; init; } = Array.Empty<string>();

    /// <summary>La envolvente de las combinaciones de diseño, desde el paño izquierdo.</summary>
    public IReadOnlyList<EstacionDeEnvolvente> Estaciones { get; init; } = Array.Empty<EstacionDeEnvolvente>();

    /// <summary>Vg en el paño izquierdo (8.3.5.1), kg.</summary>
    public double CortanteGravitacionalIzquierdo { get; init; }

    /// <summary>Vg en el paño derecho, kg.</summary>
    public double CortanteGravitacionalDerecho { get; init; }

    /// <summary>De dónde salió Vg, para la memoria.</summary>
    public string OrigenDeVg { get; init; } = string.Empty;

    /// <summary>La menor compresión de las combinaciones con sismo, kg (negativa si es tensión).</summary>
    public double CargaAxial { get; init; }

    /// <summary>La mayor compresión de las combinaciones de diseño, kg (para 6.3.1.1).</summary>
    public double CargaAxialMaxima { get; init; }

    /// <summary>Todas las barras del tramo traen todas las combinaciones de diseño.</summary>
    public bool EnvolventeCompleta { get; init; } = true;

    /// <summary>El tramo como lo pide el detallador (sección rectangular b = t2, h = t3 de la barra central).</summary>
    public TramoDeVigaContinua ParaElMotor(TipoDeTorsion torsion = TipoDeTorsion.Compatibilidad) =>
        new(ClaroLibre, SeccionDeViga.Rectangular(BarraCentral.Seccion.T2, BarraCentral.Seccion.T3), Estaciones,
            CortanteGravitacionalIzquierdo, CortanteGravitacionalDerecho, CargaAxial, torsion,
            $"Tramo {Indice + 1} ({BarraCentral.Etiqueta})");
}

/// <summary>Una viga continua ensamblada desde el modelo.</summary>
public sealed class VigaEnsamblada
{
    /// <summary>«N1 Eje B»; con «-1», «-2» si en el mismo eje y nivel hay varias.</summary>
    public required string Nombre { get; init; }

    /// <summary>El nivel.</summary>
    public required string Nivel { get; init; }

    /// <summary>El eje de la cuadrícula en que está, o su coordenada («y=5.50»).</summary>
    public required string Eje { get; init; }

    /// <summary>«X» o «Y»: la dirección global más cercana a la de la viga.</summary>
    public string Direccion { get; init; } = "X";

    /// <summary>La dirección de la línea en planta (unitaria, de izquierda a derecha), x.</summary>
    public double Ux { get; init; }

    /// <summary>La dirección de la línea, y.</summary>
    public double Uy { get; init; }

    /// <summary>Distancia de la línea al origen: n·p con n = (−uy, ux), cm.</summary>
    public double Desplazamiento { get; init; }

    /// <summary>Las barras de la viga, de izquierda a derecha.</summary>
    public IReadOnlyList<PiezaDeViga> Piezas { get; init; } = Array.Empty<PiezaDeViga>();

    /// <summary>Los apoyos, de izquierda a derecha: uno más que los tramos.</summary>
    public IReadOnlyList<ApoyoEnsamblado> Apoyos { get; init; } = Array.Empty<ApoyoEnsamblado>();

    /// <summary>Los tramos, de izquierda a derecha.</summary>
    public IReadOnlyList<TramoEnsamblado> Tramos { get; init; } = Array.Empty<TramoEnsamblado>();

    /// <summary>Está en el perímetro de la planta (la primera o la última línea de su dirección): 6.3.7.7.1.</summary>
    public bool EsPerimetral { get; init; }

    /// <summary>Lo que hay que avisar de esta viga.</summary>
    public List<string> Avisos { get; } = new();

    /// <summary>El punto de la línea en la abscisa s, cm.</summary>
    public (double X, double Y) Punto(double s) => ((Ux * s) - (Uy * Desplazamiento), (Uy * s) + (Ux * Desplazamiento));

    /// <summary>La viga continua como la pide el detallador.</summary>
    /// <param name="concreto">El concreto de la viga.</param>
    /// <param name="acero">El acero.</param>
    /// <param name="ductilidad">El grado de ductilidad.</param>
    /// <param name="recubrimiento">Recubrimiento libre al estribo, cm.</param>
    /// <param name="tamanoAgregado">Tamaño máximo del agregado, cm.</param>
    /// <param name="recubrimientoDeApoyos">Recubrimiento de las columnas hasta su núcleo, cm.</param>
    public VigaContinuaDeConcreto ParaElMotor(
        MaterialConcreto concreto, MaterialAcero acero, Ductilidad ductilidad, double recubrimiento = 4.0, double tamanoAgregado = 2.0,
        double recubrimientoDeApoyos = 4.0) =>
        new(Apoyos.Select(a => a.ParaElMotor(recubrimientoDeApoyos)).ToList(), Tramos.Select(t => t.ParaElMotor()).ToList(),
            concreto, acero, ductilidad, recubrimiento, tamanoAgregado, EsPerimetral);
}

/// <summary>Una viga del modelo que no forma una viga continua diseñable, y por qué.</summary>
/// <param name="Nivel">El nivel.</param>
/// <param name="Barras">Las barras.</param>
/// <param name="Motivo">Por qué no se diseña.</param>
public sealed record VigaSinDisenar(string Nivel, string Barras, string Motivo);

/// <summary>Lo que sale del ensamble de vigas.</summary>
public sealed class VigasDelModelo
{
    /// <summary>Las vigas continuas listas para el detallador.</summary>
    public List<VigaEnsamblada> Vigas { get; } = new();

    /// <summary>Las barras que no forman una viga diseñable.</summary>
    public List<VigaSinDisenar> SinDisenar { get; } = new();

    /// <summary>Lo que hay que avisar del ensamble en general.</summary>
    public List<string> Avisos { get; } = new();
}

/// <summary>El ensamble de las vigas continuas desde el modelo de fuerzas.</summary>
public static class EnsambleDeVigas
{
    private const double Eps = 1e-6;

    /// <summary>Una línea de vigas de un nivel.</summary>
    private sealed class Linea
    {
        public string Nivel = string.Empty;
        public double Ux;
        public double Uy;
        public double C;
        public double Z;
        public List<PiezaDeViga> Piezas = new();

        public double S(double x, double y) => (Ux * x) + (Uy * y);

        public double Dist(double x, double y) => (-Uy * x) + (Ux * y) - C;

        public (double X, double Y) Punto(double s) => ((Ux * s) - (Uy * C), (Uy * s) + (Ux * C));

        public bool Paralela(double ux, double uy, double senoTolerancia) => Math.Abs((Ux * uy) - (Uy * ux)) < senoTolerancia;
    }

    /// <summary>Un apoyo mientras se arma.</summary>
    private sealed class Apoyo
    {
        public double Inicio;
        public double Fin;
        public TipoDeApoyo TipoDelApoyo;
        public double AnchoNormal;
        public List<string> Elementos = new();

        public Apoyo Copia() => new() { Inicio = Inicio, Fin = Fin, TipoDelApoyo = TipoDelApoyo, AnchoNormal = AnchoNormal, Elementos = Elementos.ToList() };

        public ApoyoEnsamblado Final() => new(Inicio, Fin, TipoDelApoyo, AnchoNormal, Elementos.Distinct().ToList());
    }

    /// <summary>Lo que da una barra en una estación, ya en el sentido de la viga.</summary>
    private readonly record struct Valor(double S, double MMax, double MMin, double VMax, double VMin, double T, double PMax, double PMin)
    {
        public double MMedio => (MMax + MMin) / 2;

        public double VMedio => (VMax + VMin) / 2;
    }

    /// <summary>Ensambla las vigas continuas de todos los niveles con las combinaciones de diseño elegidas.</summary>
    public static VigasDelModelo Ensamblar(ModeloDeFuerzas m, SeleccionDeCombinaciones s, OpcionesDeEnsamble? opciones = null)
    {
        var o = opciones ?? new OpcionesDeEnsamble();
        var r = new VigasDelModelo();
        var diseno = s.Diseno.Where(d => m.Leidas.Contains(d.Nombre)).ToList();

        if (diseno.Count == 0)
        {
            r.Avisos.Add("No hay combinaciones de diseño con resultados: las envolventes de las vigas quedan vacías.");
        }

        var niveles = m.Niveles.Select(n => n.Nombre)
            .Concat(m.Barras.Where(b => b.Tipo != TipoDeBarra.Columna).Select(b => b.Nivel))
            .Distinct(StringComparer.Ordinal).ToList();

        foreach (var nivel in niveles)
        {
            var lineas = Lineas(m, nivel, o, r);
            var perimetrales = Perimetrales(lineas, o);
            var cacheDeApoyos = new Dictionary<Linea, List<Apoyo>>();

            List<Apoyo> ApoyosDe(Linea ln)
            {
                if (!cacheDeApoyos.TryGetValue(ln, out var a))
                {
                    a = Apoyos(m, ln, ln.Piezas.Min(q => q.Inicio), ln.Piezas.Max(q => q.Fin), o);
                    cacheDeApoyos[ln] = a;
                }

                return a;
            }

            // Primero las cadenas que forman una viga diseñable, con su eje; luego los nombres
            // (varias en el mismo eje y nivel llevan «-1», «-2» en orden de abscisa) y las vigas.
            var candidatas = new List<Candidata>();

            foreach (var linea in lineas)
            {
                var apoyosLinea = ApoyosDe(linea);

                foreach (var cadena in Cadenas(linea, apoyosLinea, o))
                {
                    var apoyos = ApoyosDeLaCadena(linea, cadena, apoyosLinea, lineas, ApoyosDe, o, r);

                    if (apoyos is not null)
                    {
                        candidatas.Add(new Candidata(linea, cadena, apoyos, NombreDelEje(m, linea, (cadena.Min(q => q.Inicio) + cadena.Max(q => q.Fin)) / 2, o)));
                    }
                }
            }

            foreach (var grupo in candidatas.GroupBy(c => c.Eje, StringComparer.Ordinal))
            {
                var lista = grupo.OrderBy(c => c.Cadena.Min(q => q.Inicio)).ToList();

                for (var i = 0; i < lista.Count; i++)
                {
                    var nombre = $"{nivel} Eje {lista[i].Eje}" + (lista.Count > 1 ? $"-{i + 1}" : string.Empty);
                    r.Vigas.Add(Construir(nombre, lista[i], s, diseno, perimetrales.Contains(lista[i].Linea)));
                }
            }
        }

        return r;
    }

    /// <summary>Una cadena con sus apoyos, lista para volverse viga continua.</summary>
    private sealed record Candidata(Linea Linea, List<PiezaDeViga> Cadena, List<Apoyo> Apoyos, string Eje);

    // ------------------------------------------------------------------------------------
    //  1. Líneas
    // ------------------------------------------------------------------------------------

    private static List<Linea> Lineas(ModeloDeFuerzas m, string nivel, OpcionesDeEnsamble o, VigasDelModelo r)
    {
        var lineas = new List<Linea>();
        var seno = Math.Sin(o.ToleranciaDeAngulo * Math.PI / 180);
        var inclinadas = new List<string>();

        foreach (var b in m.Barras.Where(b => string.Equals(b.Nivel, nivel, StringComparison.Ordinal)))
        {
            if (b.Tipo == TipoDeBarra.Columna)
            {
                continue;
            }

            if (b.Tipo == TipoDeBarra.Diagonal)
            {
                inclinadas.Add(b.Identificacion);
                continue;
            }

            if (b.LongitudEnPlanta < 1.0)
            {
                continue;
            }

            if (b.Seccion.Forma != FormaDeSeccion.Rectangular || !b.Seccion.TieneMedidas)
            {
                r.SinDisenar.Add(new VigaSinDisenar(nivel, b.Identificacion, $"la sección «{b.Seccion.Nombre}» no es rectangular o no trae medidas"));
                continue;
            }

            if (Giro(b) is null)
            {
                r.SinDisenar.Add(new VigaSinDisenar(nivel, b.Identificacion,
                    $"su eje local 2 está girado {b.Angulo.ToString("0.#", CultureInfo.InvariantCulture)}°: su flexión principal no es M3"));
                continue;
            }

            var dx = b.J.X - b.I.X;
            var dy = b.J.Y - b.I.Y;
            var l = Math.Sqrt((dx * dx) + (dy * dy));
            var (ux, uy) = (dx / l, dy / l);

            if (ux < -Eps || (Math.Abs(ux) <= Eps && uy < 0))
            {
                (ux, uy) = (-ux, -uy);
            }

            var linea = lineas.FirstOrDefault(ln => ln.Paralela(ux, uy, seno) && Math.Abs(ln.Dist(b.I.X, b.I.Y)) < o.ToleranciaDeEje);

            if (linea is null)
            {
                linea = new Linea { Nivel = nivel, Ux = ux, Uy = uy, C = (-uy * b.I.X) + (ux * b.I.Y), Z = (b.I.Z + b.J.Z) / 2 };
                lineas.Add(linea);
            }

            var si = linea.S(b.I.X, b.I.Y);
            var sj = linea.S(b.J.X, b.J.Y);
            linea.Piezas.Add(new PiezaDeViga(b, Math.Min(si, sj), Math.Max(si, sj), si > sj));
        }

        if (inclinadas.Count > 0)
        {
            r.Avisos.Add($"{nivel}: {inclinadas.Count} viga(s) inclinada(s) no se diseñan ({string.Join(", ", inclinadas.Take(5))}{(inclinadas.Count > 5 ? ", …" : "")}).");
        }

        return lineas;
    }

    /// <summary>+1 si el eje 2 de la viga va hacia arriba, −1 si está girado 180°, null si está girado de lado.</summary>
    private static int? Giro(BarraDelModelo b)
    {
        var a = ((b.Angulo % 360) + 360) % 360;

        if (a < 1 || a > 359)
        {
            return 1;
        }

        return Math.Abs(a - 180) < 1 ? -1 : null;
    }

    /// <summary>Las líneas extremas de cada dirección del nivel: las del perímetro de la planta.</summary>
    private static HashSet<Linea> Perimetrales(List<Linea> lineas, OpcionesDeEnsamble o)
    {
        var seno = Math.Sin(o.ToleranciaDeAngulo * Math.PI / 180);
        var salida = new HashSet<Linea>();

        foreach (var l in lineas)
        {
            var paralelas = lineas.Where(x => x.Paralela(l.Ux, l.Uy, seno)).ToList();
            var cMin = paralelas.Min(x => x.C);
            var cMax = paralelas.Max(x => x.C);

            if (Math.Abs(l.C - cMin) < o.ToleranciaDeEje || Math.Abs(l.C - cMax) < o.ToleranciaDeEje)
            {
                salida.Add(l);
            }
        }

        return salida;
    }

    // ------------------------------------------------------------------------------------
    //  2. Apoyos: columnas y muros
    // ------------------------------------------------------------------------------------

    private static List<Apoyo> Apoyos(ModeloDeFuerzas m, Linea linea, double s0, double s1, OpcionesDeEnsamble o)
    {
        var (nx, ny) = (-linea.Uy, linea.Ux);
        var tol = o.ToleranciaDeApoyo;
        var crudos = new List<Apoyo>();

        foreach (var c in m.Barras.Where(b => b.Tipo == TipoDeBarra.Columna && Math.Abs(b.Superior.Z - linea.Z) <= o.ToleranciaDeCota))
        {
            var (par, perp) = Huella(c, linea.Ux, linea.Uy, nx, ny);
            var x = c.Superior.X + c.CorrimientoX;
            var y = c.Superior.Y + c.CorrimientoY;
            var sc = linea.S(x, y);

            if (Math.Abs(linea.Dist(x, y)) <= (perp / 2) + tol && sc >= s0 - (par / 2) - tol && sc <= s1 + (par / 2) + tol)
            {
                crudos.Add(new Apoyo { Inicio = sc - (par / 2), Fin = sc + (par / 2), TipoDelApoyo = TipoDeApoyo.Columna, AnchoNormal = perp, Elementos = { c.Identificacion } });
            }
        }

        foreach (var w in m.Piers.Where(p => string.Equals(p.Nivel, linea.Nivel, StringComparison.Ordinal)))
        {
            var a = ApoyoDeMuro(linea, w, tol);

            if (a is not null && a.Fin >= s0 - tol && a.Inicio <= s1 + tol)
            {
                crudos.Add(a);
            }
        }

        var fundidos = new List<Apoyo>();

        foreach (var a in crudos.OrderBy(a => a.Inicio))
        {
            if (fundidos.Count > 0 && a.Inicio <= fundidos[^1].Fin + tol)
            {
                Fundir(fundidos[^1], a);
            }
            else
            {
                fundidos.Add(a.Copia());
            }
        }

        return fundidos;
    }

    /// <summary>
    /// Lo que la huella de una columna mide a lo largo de la línea (u) y normal a ella (n): un
    /// rectángulo de d2 = t3 sobre el eje 2 y d3 = t2 sobre el 3, girado el ángulo de la barra; o un círculo.
    /// </summary>
    private static (double Paralela, double Normal) Huella(BarraDelModelo c, double ux, double uy, double nx, double ny)
    {
        var sec = c.Seccion;

        if (sec.Forma == FormaDeSeccion.Circular)
        {
            return (sec.T3, sec.T3);
        }

        var g = c.Angulo * Math.PI / 180;
        var (e2x, e2y) = (Math.Cos(g), Math.Sin(g));
        var (e3x, e3y) = (-Math.Sin(g), Math.Cos(g));
        var d2 = sec.T3;
        var d3 = sec.T2 > 0 ? sec.T2 : sec.T3;
        var par = (d2 * Math.Abs((e2x * ux) + (e2y * uy))) + (d3 * Math.Abs((e3x * ux) + (e3y * uy)));
        var perp = (d2 * Math.Abs((e2x * nx) + (e2y * ny))) + (d3 * Math.Abs((e3x * nx) + (e3y * ny)));
        return (par, perp);
    }

    private static Apoyo? ApoyoDeMuro(Linea linea, PierDelModelo w, double tol)
    {
        var largo = w.LongitudSuperior > 0 ? w.LongitudSuperior : w.LongitudInferior;
        var t = w.EspesorSuperior > 0 ? w.EspesorSuperior : w.EspesorInferior;
        var centro = w.LongitudSuperior > 0 ? w.CentroSuperior : w.CentroInferior;

        if (largo <= 0 || t <= 0)
        {
            return null;
        }

        var g = w.Angulo * Math.PI / 180;
        var (wx, wy) = (Math.Cos(g), Math.Sin(g));
        var (x1, y1) = (centro.X - (wx * largo / 2), centro.Y - (wy * largo / 2));
        var (x2, y2) = (centro.X + (wx * largo / 2), centro.Y + (wy * largo / 2));
        var (nx, ny) = (-linea.Uy, linea.Ux);
        var nw = (nx * wx) + (ny * wy);
        var seno = Math.Abs(nw);

        if (seno < 0.1)
        {
            // Muro paralelo: la viga corre sobre él.
            if (Math.Abs(linea.Dist(centro.X, centro.Y)) > (t / 2) + tol)
            {
                return null;
            }

            var a = linea.S(x1, y1);
            var b = linea.S(x2, y2);
            return new Apoyo { Inicio = Math.Min(a, b), Fin = Math.Max(a, b), TipoDelApoyo = TipoDeApoyo.Muro, AnchoNormal = t, Elementos = { w.Identificacion } };
        }

        // Muro que cruza la línea: dónde la corta su eje y cuánto ocupa a lo largo de la viga.
        var lambda = -linea.Dist(x1, y1) / nw;

        if (lambda < (-t / 2) - tol || lambda > largo + (t / 2) + tol)
        {
            return null;
        }

        var si = linea.S(x1 + (lambda * wx), y1 + (lambda * wy));
        var media = t / (2 * seno);
        return new Apoyo { Inicio = si - media, Fin = si + media, TipoDelApoyo = TipoDeApoyo.Muro, AnchoNormal = largo, Elementos = { w.Identificacion } };
    }

    private static void Fundir(Apoyo a, Apoyo b)
    {
        a.Fin = Math.Max(a.Fin, b.Fin);
        a.Inicio = Math.Min(a.Inicio, b.Inicio);
        a.TipoDelApoyo = a.TipoDelApoyo == TipoDeApoyo.Muro || b.TipoDelApoyo == TipoDeApoyo.Muro ? TipoDeApoyo.Muro : TipoDeApoyo.Columna;
        a.AnchoNormal = Math.Max(a.AnchoNormal, b.AnchoNormal);
        a.Elementos.AddRange(b.Elementos);
    }

    // ------------------------------------------------------------------------------------
    //  3. Cadenas
    // ------------------------------------------------------------------------------------

    private static List<List<PiezaDeViga>> Cadenas(Linea linea, List<Apoyo> apoyos, OpcionesDeEnsamble o)
    {
        var cadenas = new List<List<PiezaDeViga>>();

        foreach (var q in linea.Piezas.OrderBy(q => q.Inicio))
        {
            if (cadenas.Count > 0)
            {
                var fin = cadenas[^1].Max(x => x.Fin);
                var porApoyo = apoyos.Any(a => a.Inicio - o.ToleranciaDeApoyo <= fin && q.Inicio <= a.Fin + o.ToleranciaDeApoyo);

                if (q.Inicio <= fin + o.ToleranciaContigua || porApoyo)
                {
                    cadenas[^1].Add(q);
                    continue;
                }
            }

            cadenas.Add(new List<PiezaDeViga> { q });
        }

        return cadenas;
    }

    // ------------------------------------------------------------------------------------
    //  4 y 5. La viga continua de una cadena
    // ------------------------------------------------------------------------------------

    /// <summary>
    /// Los apoyos de una cadena (columnas, muros, vigas y puntas de voladizo), o null si la cadena no
    /// forma una viga diseñable (entonces queda en <see cref="VigasDelModelo.SinDisenar"/>).
    /// </summary>
    private static List<Apoyo>? ApoyosDeLaCadena(
        Linea linea, List<PiezaDeViga> cadena, List<Apoyo> apoyosLinea, List<Linea> lineas, Func<Linea, List<Apoyo>> apoyosDe,
        OpcionesDeEnsamble o, VigasDelModelo r)
    {
        var tol = o.ToleranciaDeApoyo;
        var s0 = cadena.Min(q => q.Inicio);
        var s1 = cadena.Max(q => q.Fin);
        var apoyos = apoyosLinea.Where(a => a.Fin >= s0 - tol && a.Inicio <= s1 + tol).Select(a => a.Copia()).OrderBy(a => a.Inicio).ToList();

        // Tramos demasiado cortos: los apoyos se funden.
        for (var k = 0; k < apoyos.Count - 1;)
        {
            if (apoyos[k + 1].Inicio - apoyos[k].Fin < o.ClaroMinimo)
            {
                Fundir(apoyos[k], apoyos[k + 1]);
                apoyos.RemoveAt(k + 1);
            }
            else
            {
                k++;
            }
        }

        // Apoyos en vigas de otra dirección y puntas de voladizo, fuera de los apoyos verticales extremos.
        var extra = ApoyosEnVigasYLibres(linea, cadena, apoyos, lineas, apoyosDe, o);
        var todos = apoyos.Concat(extra).OrderBy(a => a.Inicio).ThenBy(a => a.Fin).ToList();
        var limpios = new List<Apoyo>();

        foreach (var a in todos)
        {
            var corto = limpios.Count > 0 && a.Inicio - limpios[^1].Fin < o.ClaroMinimo;

            if (corto && a.TipoDelApoyo is not (TipoDeApoyo.Columna or TipoDeApoyo.Muro))
            {
                continue;
            }

            if (corto && limpios[^1].TipoDelApoyo is TipoDeApoyo.Viga or TipoDeApoyo.Libre)
            {
                limpios.RemoveAt(limpios.Count - 1);
            }

            limpios.Add(a);
        }

        // Hace falta una columna o un muro, o dos vigas de apoyo: un voladizo que sale de una sola
        // viga solo se sostendría con la torsión de esa viga.
        var reales = limpios.Where(a => a.TipoDelApoyo != TipoDeApoyo.Libre).ToList();

        if (reales.Any(a => a.TipoDelApoyo is TipoDeApoyo.Columna or TipoDeApoyo.Muro) || reales.Count >= 2)
        {
            apoyos = limpios;
        }

        if (apoyos.Count < 2)
        {
            r.SinDisenar.Add(new VigaSinDisenar(linea.Nivel, string.Join(", ", cadena.Select(q => q.Barra.Identificacion)),
                apoyos.Count == 0 ? "sin apoyos" : "un solo apoyo"));
            return null;
        }

        // Lo que queda fuera de los apoyos extremos no se diseña con esta viga.
        foreach (var q in cadena)
        {
            if (q.Inicio < apoyos[0].Inicio - o.ToleranciaContigua || q.Fin > apoyos[^1].Fin + o.ToleranciaContigua)
            {
                r.SinDisenar.Add(new VigaSinDisenar(linea.Nivel, q.Barra.Identificacion, "parte fuera de los apoyos extremos de su viga continua"));
            }
        }

        return apoyos;
    }

    /// <summary>La viga continua de una cadena con sus apoyos: los tramos de paño a paño y sus envolventes.</summary>
    private static VigaEnsamblada Construir(string nombre, Candidata c, SeleccionDeCombinaciones s, List<CombinacionElegida> diseno, bool perimetral)
    {
        var avisos = new List<string>();
        var series = Series(c.Cadena, diseno.Select(d => d.Nombre).ToList(), s.ParaCortanteGravitacional, avisos);
        var tramos = new List<TramoEnsamblado>();

        for (var k = 0; k < c.Apoyos.Count - 1; k++)
        {
            tramos.Add(Tramo(nombre, k, c.Apoyos[k].Fin, c.Apoyos[k + 1].Inicio, c.Cadena, series, diseno, s.ParaCortanteGravitacional, avisos));
        }

        var viga = new VigaEnsamblada
        {
            Nombre = nombre,
            Nivel = c.Linea.Nivel,
            Eje = c.Eje,
            Direccion = Math.Abs(c.Linea.Ux) >= Math.Abs(c.Linea.Uy) ? "X" : "Y",
            Ux = c.Linea.Ux,
            Uy = c.Linea.Uy,
            Desplazamiento = c.Linea.C,
            Piezas = c.Cadena.OrderBy(q => q.Inicio).ToList(),
            Apoyos = c.Apoyos.Select(a => a.Final()).ToList(),
            Tramos = tramos,
            EsPerimetral = perimetral
        };
        viga.Avisos.AddRange(avisos.Distinct());
        return viga;
    }

    private static List<Apoyo> ApoyosEnVigasYLibres(
        Linea linea, List<PiezaDeViga> cadena, List<Apoyo> verticales, List<Linea> lineas, Func<Linea, List<Apoyo>> apoyosDe, OpcionesDeEnsamble o)
    {
        var tol = o.ToleranciaDeApoyo;
        var s0 = cadena.Min(q => q.Inicio);
        var s1 = cadena.Max(q => q.Fin);
        bool Fuera(double x) => verticales.Count == 0 || x < verticales[0].Inicio - o.ToleranciaContigua || x > verticales[^1].Fin + o.ToleranciaContigua;

        var extra = new List<Apoyo>();

        foreach (var x in cadena.SelectMany(q => new[] { q.Inicio, q.Fin }).Distinct().OrderBy(x => x))
        {
            if (!Fuera(x) || extra.Any(a => a.Inicio - tol <= x && x <= a.Fin + tol))
            {
                continue;
            }

            if (VigaTransversal(linea, x, lineas, apoyosDe, verticales.Count > 0, o) is { } w)
            {
                extra.Add(new Apoyo { Inicio = x - (w.Ancho / 2), Fin = x + (w.Ancho / 2), TipoDelApoyo = TipoDeApoyo.Viga, Elementos = { w.Nombre } });
            }
        }

        if (verticales.Count == 0 && extra.Count == 0)
        {
            return extra;
        }

        foreach (var x in new[] { s0, s1 })
        {
            if (!Fuera(x) || extra.Any(a => a.Inicio - tol <= x && x <= a.Fin + tol))
            {
                continue;
            }

            // La punta del voladizo: si llega una viga de borde, el voladizo termina en su paño; si no, libre.
            if (VigaTransversal(linea, x, lineas, apoyosDe, false, o) is { } w)
            {
                extra.Add(new Apoyo { Inicio = x - (w.Ancho / 2), Fin = x + (w.Ancho / 2), TipoDelApoyo = TipoDeApoyo.Libre, Elementos = { w.Nombre } });
            }
            else
            {
                extra.Add(new Apoyo { Inicio = x, Fin = x, TipoDelApoyo = TipoDeApoyo.Libre, Elementos = { "voladizo" } });
            }
        }

        return extra;
    }

    /// <summary>
    /// La viga de otra dirección que pasa por la abscisa x de la línea, o null. Con
    /// <paramref name="entreApoyos"/> solo vale si en ese punto está entre columnas o muros de su
    /// propia línea (si no, es ella la que se apoya en esta).
    /// </summary>
    private static (double Ancho, string Nombre)? VigaTransversal(
        Linea linea, double x, List<Linea> lineas, Func<Linea, List<Apoyo>> apoyosDe, bool entreApoyos, OpcionesDeEnsamble o)
    {
        var tol = o.ToleranciaDeApoyo;
        var (px, py) = linea.Punto(x);
        var seno = Math.Sin(o.ToleranciaDeAngulo * Math.PI / 180);

        foreach (var ln in lineas)
        {
            if (ReferenceEquals(ln, linea) || ln.Paralela(linea.Ux, linea.Uy, seno) || Math.Abs(ln.Dist(px, py)) > o.ToleranciaDeEje)
            {
                continue;
            }

            var st = ln.S(px, py);

            if (entreApoyos)
            {
                var ap = apoyosDe(ln);

                if (!(ap.Any(a => a.Fin <= st + tol) && ap.Any(a => a.Inicio >= st - tol)))
                {
                    continue;
                }
            }

            foreach (var q in ln.Piezas)
            {
                if (q.Inicio - tol <= st && st <= q.Fin + tol)
                {
                    return (q.Barra.Seccion.T2, q.Barra.Identificacion);
                }
            }
        }

        return null;
    }

    // ------------------------------------------------------------------------------------
    //  Las series de cada barra en el sentido de la viga
    // ------------------------------------------------------------------------------------

    /// <summary>Por barra y combinación, los valores en sus estaciones ya en el sentido de la viga (V = −dM/dx de izquierda a derecha).</summary>
    private static Dictionary<(PiezaDeViga, string), List<Valor>> Series(List<PiezaDeViga> cadena, List<string> diseno, string? vg, List<string> avisos)
    {
        var series = new Dictionary<(PiezaDeViga, string), List<Valor>>();
        var nombres = diseno.ToList();

        if (!string.IsNullOrWhiteSpace(vg) && !nombres.Contains(vg!))
        {
            nombres.Add(vg!);
        }

        foreach (var q in cadena)
        {
            var g = Giro(q.Barra) ?? 1;
            var fv = (q.Invertida ? -1 : 1) * g;
            var largo = q.Barra.Longitud;
            var k = largo > 0 ? (q.Fin - q.Inicio) / largo : 1.0;

            foreach (var c in nombres)
            {
                if (!q.Barra.Fuerzas.TryGetValue(c, out var renglones) || renglones.Count == 0)
                {
                    if (diseno.Contains(c))
                    {
                        avisos.Add($"La barra {q.Barra.Identificacion} no tiene resultados de «{c}»: su envolvente se hace sin esa combinación.");
                    }

                    continue;
                }

                var lista = new List<Valor>();

                foreach (var e in CombinacionesDelModelo.Envolver(renglones))
                {
                    var x = q.Invertida ? q.Fin - (e.Distancia * k) : q.Inicio + (e.Distancia * k);
                    var (mMax, mMin) = g > 0 ? (e.M3Max, e.M3Min) : (-e.M3Min, -e.M3Max);
                    var (vMax, vMin) = fv > 0 ? (e.V2Max, e.V2Min) : (-e.V2Min, -e.V2Max);
                    lista.Add(new Valor(x, mMax, mMin, vMax, vMin, Math.Max(Math.Abs(e.TMax), Math.Abs(e.TMin)), e.PMax, e.PMin));
                }

                series[(q, c)] = lista.OrderBy(v => v.S).ToList();
            }
        }

        return series;
    }

    /// <summary>La serie interpolada en x (lineal entre estaciones; en los extremos, el valor extremo).</summary>
    private static Valor Interpolar(List<Valor> serie, double x)
    {
        if (x <= serie[0].S)
        {
            return serie[0] with { S = x };
        }

        for (var i = 1; i < serie.Count; i++)
        {
            if (x <= serie[i].S)
            {
                var a = serie[i - 1];
                var b = serie[i];
                var t = b.S > a.S ? (x - a.S) / (b.S - a.S) : 0.0;
                double L(double p, double q) => p + ((q - p) * t);
                return new Valor(x, L(a.MMax, b.MMax), L(a.MMin, b.MMin), L(a.VMax, b.VMax), L(a.VMin, b.VMin), L(a.T, b.T), L(a.PMax, b.PMax), L(a.PMin, b.PMin));
            }
        }

        return serie[^1] with { S = x };
    }

    /// <summary>Las piezas de la cadena que contienen la abscisa x (las dos si x es un nudo entre barras).</summary>
    private static List<PiezaDeViga> PiezasEn(List<PiezaDeViga> cadena, double x)
    {
        var dentro = cadena.Where(q => q.Inicio - 0.01 <= x && x <= q.Fin + 0.01).ToList();
        return dentro.Count > 0 ? dentro : new List<PiezaDeViga> { cadena.MinBy(q => Math.Min(Math.Abs(x - q.Inicio), Math.Abs(x - q.Fin)))! };
    }

    private static TramoEnsamblado Tramo(
        string nombreViga, int k, double izq, double der, List<PiezaDeViga> cadena, Dictionary<(PiezaDeViga, string), List<Valor>> series,
        List<CombinacionElegida> diseno, string? vg, List<string> avisos)
    {
        var ln = der - izq;
        var enElClaro = cadena.Where(q => q.Fin >= izq - 0.01 && q.Inicio <= der + 0.01).ToList();
        var central = PiezasEn(cadena, (izq + der) / 2)[0];
        var nombres = diseno.Select(d => d.Nombre).ToList();

        // Las abscisas: los dos paños y las estaciones de las barras dentro del claro.
        var xs = new List<double> { 0.0, ln };

        foreach (var q in enElClaro)
        {
            foreach (var c in nombres)
            {
                if (series.TryGetValue((q, c), out var serie))
                {
                    xs.AddRange(serie.Where(v => v.S > izq + CombinacionesDelModelo.MismaEstacion && v.S < der - CombinacionesDelModelo.MismaEstacion).Select(v => v.S - izq));
                }
            }
        }

        xs = Unicas(xs);
        var estaciones = new List<EstacionDeEnvolvente>();
        var completa = true;

        foreach (var x in xs)
        {
            double mMax = double.NegativeInfinity, mMin = double.PositiveInfinity, vMax = double.NegativeInfinity, vMin = double.PositiveInfinity, t = 0;
            var hay = false;

            foreach (var q in PiezasEn(enElClaro.Count > 0 ? enElClaro : cadena, izq + x))
            {
                foreach (var c in nombres)
                {
                    if (!series.TryGetValue((q, c), out var serie) || serie.Count == 0)
                    {
                        completa = false;
                        continue;
                    }

                    var v = Interpolar(serie, izq + x);
                    mMax = Math.Max(mMax, v.MMax);
                    mMin = Math.Min(mMin, v.MMin);
                    vMax = Math.Max(vMax, v.VMax);
                    vMin = Math.Min(vMin, v.VMin);
                    t = Math.Max(t, v.T);
                    hay = true;
                }
            }

            estaciones.Add(hay ? new EstacionDeEnvolvente(x, mMax, mMin, vMax, vMin, t) : new EstacionDeEnvolvente(x, 0, 0, 0, 0));
        }

        // Vg: de la combinación gravitacional elegida o de las de diseño con sismo.
        var origen = string.Empty;
        double vgI = 0, vgD = 0;
        var paraVg = !string.IsNullOrWhiteSpace(vg) ? new List<string> { vg! } : diseno.Where(d => d.ConSismo).Select(d => d.Nombre).ToList();

        foreach (var c in paraVg)
        {
            var mi = Medio(cadena, series, c, izq);
            var md = Medio(cadena, series, c, der);

            if (mi is null || md is null)
            {
                continue;
            }

            var gradiente = (md.Value.MMedio - mi.Value.MMedio) / ln;
            vgI = Math.Max(vgI, Math.Abs(mi.Value.VMedio + gradiente));
            vgD = Math.Max(vgD, Math.Abs(md.Value.VMedio + gradiente));
            origen = !string.IsNullOrWhiteSpace(vg)
                ? $"cortante isostático de «{vg}»"
                : "cortante isostático de la parte gravitacional de las combinaciones con sismo (promedio de Max y Min, sin el gradiente de los momentos de los extremos)";
        }

        // La carga axial: la menor compresión con sismo (del lado seguro para Vc) y la mayor de todas (6.3.1.1).
        var conSismo = diseno.Where(d => d.ConSismo).Select(d => d.Nombre).ToList();
        var paraAxial = conSismo.Count > 0 ? conSismo : nombres;
        var pMax = double.NegativeInfinity;
        var pMin = double.PositiveInfinity;

        foreach (var q in enElClaro)
        {
            foreach (var c in paraAxial)
            {
                if (series.TryGetValue((q, c), out var serie))
                {
                    foreach (var v in serie.Where(v => v.S >= izq - 0.01 && v.S <= der + 0.01))
                    {
                        pMax = Math.Max(pMax, v.PMax);
                    }
                }
            }

            foreach (var c in nombres)
            {
                if (series.TryGetValue((q, c), out var serie))
                {
                    foreach (var v in serie.Where(v => v.S >= izq - 0.01 && v.S <= der + 0.01))
                    {
                        pMin = Math.Min(pMin, v.PMin);
                    }
                }
            }
        }

        var secciones = enElClaro.Select(q => q.Barra.Seccion.Nombre).Distinct(StringComparer.Ordinal).ToList();

        if (secciones.Count > 1)
        {
            avisos.Add($"El tramo {k + 1} junta barras de secciones distintas ({string.Join(", ", secciones)}): se diseña con la del centro, «{central.Barra.Seccion.Nombre}».");
        }

        return new TramoEnsamblado
        {
            Indice = k,
            Nombre = $"{nombreViga}, tramo {k + 1} ({central.Barra.Etiqueta})",
            CaraIzquierda = izq,
            CaraDerecha = der,
            BarraCentral = central.Barra,
            Barras = enElClaro.Select(q => q.Barra.Identificacion).ToList(),
            Estaciones = estaciones,
            CortanteGravitacionalIzquierdo = vgI,
            CortanteGravitacionalDerecho = vgD,
            OrigenDeVg = origen,
            CargaAxial = double.IsFinite(pMax) ? -pMax : 0.0,
            CargaAxialMaxima = double.IsFinite(pMin) ? Math.Max(0.0, -pMin) : 0.0,
            EnvolventeCompleta = completa
        };
    }

    /// <summary>Los valores medios (la parte que no es del sismo espectral) de una combinación en x, de la barra que entra al claro.</summary>
    private static Valor? Medio(List<PiezaDeViga> cadena, Dictionary<(PiezaDeViga, string), List<Valor>> series, string c, double x)
    {
        foreach (var q in PiezasEn(cadena, x))
        {
            if (series.TryGetValue((q, c), out var serie) && serie.Count > 0)
            {
                return Interpolar(serie, x);
            }
        }

        return null;
    }

    private static List<double> Unicas(List<double> xs)
    {
        var orden = xs.OrderBy(x => x).ToList();
        var salida = new List<double>();

        foreach (var x in orden)
        {
            if (salida.Count == 0 || x - salida[^1] > CombinacionesDelModelo.MismaEstacion)
            {
                salida.Add(x);
            }
        }

        // El último paño exacto (la estación vecina pudo haber quedado en su lugar).
        if (orden.Count > 0 && Math.Abs(salida[^1] - orden[^1]) > 1e-9)
        {
            salida[^1] = orden[^1];
        }

        return salida;
    }

    // ------------------------------------------------------------------------------------
    //  Nombres
    // ------------------------------------------------------------------------------------

    /// <summary>
    /// El eje de la cuadrícula en que está la línea (paralelo y a menos de 10 cm), con el origen y
    /// el giro de su sistema ya aplicados; si no hay, su coordenada en metros.
    /// </summary>
    private static string NombreDelEje(ModeloDeFuerzas m, Linea linea, double sMedio, OpcionesDeEnsamble o)
    {
        var seno = Math.Sin(o.ToleranciaDeAngulo * Math.PI / 180);
        var (px, py) = linea.Punto(sMedio);
        var eje = m.Ejes.Where(e => linea.Paralela(e.Ux, e.Uy, seno) && e.Distancia(px, py) <= o.ToleranciaDeEje)
            .OrderBy(e => e.Distancia(px, py)).FirstOrDefault();

        if (eje is not null)
        {
            return eje.Nombre;
        }

        var inv = CultureInfo.InvariantCulture;

        if (Math.Abs(linea.Uy) < 1e-3)
        {
            return "y=" + (py / 100).ToString("0.00", inv);
        }

        if (Math.Abs(linea.Ux) < 1e-3)
        {
            return "x=" + (px / 100).ToString("0.00", inv);
        }

        return (Math.Atan2(linea.Uy, linea.Ux) * 180 / Math.PI).ToString("0", inv) + "° c=" + (linea.C / 100).ToString("0.00", inv);
    }
}
