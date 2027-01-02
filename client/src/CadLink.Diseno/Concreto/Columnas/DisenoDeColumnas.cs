using System.Globalization;

namespace CadLink.Diseno.Concreto.Columnas;

// ============================================================================
//  EL DISEÑO AUTOMÁTICO DE UNA COLUMNA
//
//  LONGITUDINAL (rectangular y circular). Se arman todos los acomodos posibles con el catálogo
//  mexicano —una varilla en las esquinas y otra, igual o más delgada, en las intermedias de cada
//  cara, siempre simétricos— que cumplan la cuantía mínima y máxima del grado de ductilidad
//  (6.4.3.1.1, 8.4.4.1), la separación libre de 14.2.3 y la separación máxima entre centros
//  (7.4.4.1.1 en media y alta; en baja la norma no la pide y se usan 30 cm como criterio). Se
//  ordenan por área y se busca el de menor área con relación demanda/capacidad ≤ 1 en todas las
//  combinaciones (con la esbeltez); entre los que no pasan de 10 % más de área, el de menos barras,
//  que se arman mejor. Es lo que hacía el programa original (subir la cuantía desde el mínimo y
//  quedarse con el primero que resiste), con la cuantía mínima de la NTC (no la «inicial» de 1 % del
//  original) y el catálogo #4 a #12.
//
//  TRANSVERSAL. Para cada estribo (del mínimo de 14.7.3.3 al #5) se prueban grapas, de menos a más,
//  hasta que el soporte lateral cumpla 14.7.3.4 y hx (y todas las barras soportadas con carga
//  alta). Con ese arreglo, so es la menor de la de detallado, la que pide Ash en alta (tabla
//  8.4.5.4), la del cortante en lo (con Vc = 0 si toca) y la del Av mínimo; la central, lo mismo
//  fuera de lo con la tabla 6.4.4.4.5.1. Se redondean hacia abajo a 2.5 cm y lo hacia arriba a 5 cm.
//  Si so queda por debajo de 7.5 cm se prueba con más grapas o un estribo más grueso.
//
//  LA SALIDA se lleva a la tabla de secciones de CadLink: esquinas y su varilla, intermedias por
//  cara en cada dirección y su varilla (o, en la circular, el total y su varilla), el estribo, las
//  grapas y las separaciones «so-s-so» con la longitud confinada.
//
//  Adaptado de motor/columnas/armado.py (sugerir_armado, _elegir), motor/columnas_engine.py
//  (armado_propuesto, _candidatos_armado, _transversal_propuesto) y motor/columnas/diseno.py
//  (_s_por_corte, _juntar_estribos) de STRUCTURAL DESIGN (© 2026 Luis Maldonado de la Torre,
//  licencia MIT; ver AGRADECIMIENTOS.md). Las ecuaciones son las de la NTC-Concreto 2023.
// ============================================================================

/// <summary>Las opciones del diseño automático.</summary>
public sealed class OpcionesDeDisenoDeColumna
{
    /// <summary>Las varillas longitudinales permitidas, de menor a mayor.</summary>
    public IReadOnlyList<VarillaCorrugada> Diametros { get; init; } = new[] { 4.0, 5, 6, 8, 10, 12 }.Select(CatalogoVarillas.Numero).ToList();

    /// <summary>El estribo; si no se da, el mínimo de 14.7.3.3 y, si no alcanza, uno más grueso hasta el #5.</summary>
    public VarillaCorrugada? Estribo { get; init; }

    /// <summary>A qué múltiplo se redondean hacia abajo las separaciones, cm.</summary>
    public double PasoDeSeparacion { get; init; } = 2.5;

    /// <summary>A qué múltiplo se redondea hacia arriba la longitud confinada, cm.</summary>
    public double PasoDeLongitud { get; init; } = 5.0;

    /// <summary>
    /// Por debajo de esta separación se prueban más grapas o un estribo más grueso, cm. No es de la
    /// norma: es para no proponer estribos a 5 cm cuando con una grapa más quedan a 10.
    /// </summary>
    public double SeparacionMinimaPractica { get; init; } = 7.5;

    /// <summary>La separación máxima entre centros de barras longitudinales en ductilidad baja, cm (criterio, no de la norma).</summary>
    public double SeparacionMaximaEnBaja { get; init; } = 30.0;

    /// <summary>Columna circular con zuncho (refuerzo helicoidal) en vez de estribos circulares.</summary>
    public bool Zuncho { get; init; }

    /// <summary>Cuánto más de área se acepta para usar menos barras (0.10: un 10 %).</summary>
    public double ToleranciaDeArea { get; init; } = 0.10;
}

/// <summary>El renglón de la tabla de secciones de concreto de CadLink (SeccionConcretoRow), con los mismos nombres.</summary>
public sealed record FilaDeSeccionCadLink
{
    /// <summary>«COLUMNA» o «COLUMNA CIRCULAR».</summary>
    public string Elemento { get; init; } = "COLUMNA";

    /// <summary>Base (en x), cm; el diámetro en la circular.</summary>
    public double BaseCm { get; init; }

    /// <summary>Altura (en y), cm.</summary>
    public double AlturaCm { get; init; }

    /// <summary>Barras de esquina del lecho superior.</summary>
    public int NEsqSup { get; init; }

    /// <summary>Su varilla: «#6».</summary>
    public string DiamEsqSup { get; init; } = string.Empty;

    /// <summary>Intermedias del lecho superior (cara de ancho b).</summary>
    public int NIntSup { get; init; }

    /// <summary>Su varilla.</summary>
    public string DiamIntSup { get; init; } = string.Empty;

    /// <summary>Barras de esquina del lecho inferior.</summary>
    public int NEsqInf { get; init; }

    /// <summary>Su varilla.</summary>
    public string DiamEsqInf { get; init; } = string.Empty;

    /// <summary>Intermedias del lecho inferior.</summary>
    public int NIntInf { get; init; }

    /// <summary>Su varilla.</summary>
    public string DiamIntInf { get; init; } = string.Empty;

    /// <summary>Intermedias laterales POR LADO (caras de alto h).</summary>
    public int NInter { get; init; }

    /// <summary>Su varilla.</summary>
    public string DiamInter { get; init; } = string.Empty;

    /// <summary>Circular: barras totales.</summary>
    public int NVarTotal { get; init; }

    /// <summary>Circular: su varilla.</summary>
    public string DiamVarTotal { get; init; } = string.Empty;

    /// <summary>Circular: «SI» si el zuncho sube en hélice.</summary>
    public string ZunchoHelicoidal { get; init; } = string.Empty;

    /// <summary>Recubrimiento libre al estribo, cm.</summary>
    public double RecubrimientoCm { get; init; }

    /// <summary>La varilla del estribo.</summary>
    public string Estribo { get; init; } = string.Empty;

    /// <summary>Las separaciones «so-s-so», cm.</summary>
    public string SeparacionCm { get; init; } = string.Empty;

    /// <summary>La longitud de cada zona confinada, cm.</summary>
    public double LongitudConfinadaCm { get; init; }

    /// <summary>Grapas paralelas a x (soportan barras de las caras laterales).</summary>
    public int GrapasParalelasAX { get; init; }

    /// <summary>Grapas paralelas a y (soportan barras de los lechos superior e inferior).</summary>
    public int GrapasParalelasAY { get; init; }

    /// <summary>f'c, como lo captura CadLink: «250».</summary>
    public string Fc { get; init; } = string.Empty;

    /// <summary>
    /// El renglón para un armado y su refuerzo transversal; null en la T y la L, que la tabla de
    /// secciones de CadLink no tiene.
    /// </summary>
    public static FilaDeSeccionCadLink? De(ArmadoDeColumna armado, RefuerzoTransversal t)
    {
        var fc = armado.Seccion.Concreto.Fc.ToString("0.##", CultureInfo.InvariantCulture);

        if (armado.Forma == FormaDeColumna.Circular)
        {
            return new FilaDeSeccionCadLink
            {
                Elemento = "COLUMNA CIRCULAR",
                BaseCm = armado.B,
                AlturaCm = armado.B,
                NVarTotal = armado.NumeroDeBarras,
                DiamVarTotal = armado.MasGruesa.Nombre,
                ZunchoHelicoidal = t.Zuncho ? "SI" : string.Empty,
                RecubrimientoCm = armado.Recubrimiento,
                Estribo = t.Estribo.Nombre,
                SeparacionCm = t.Separaciones,
                LongitudConfinadaCm = t.LongitudConfinada,
                Fc = fc
            };
        }

        if (armado.Forma != FormaDeColumna.Rectangular || armado.Esquina is null)
        {
            return null;
        }

        return new FilaDeSeccionCadLink
        {
            BaseCm = armado.B,
            AlturaCm = armado.H,
            NEsqSup = 2,
            DiamEsqSup = armado.Esquina.Nombre,
            NIntSup = armado.IntermediasEnCaraX,
            DiamIntSup = armado.VarillaEnCaraX?.Nombre ?? string.Empty,
            NEsqInf = 2,
            DiamEsqInf = armado.Esquina.Nombre,
            NIntInf = armado.IntermediasEnCaraX,
            DiamIntInf = armado.VarillaEnCaraX?.Nombre ?? string.Empty,
            NInter = armado.IntermediasEnCaraY,
            DiamInter = armado.VarillaEnCaraY?.Nombre ?? string.Empty,
            RecubrimientoCm = armado.Recubrimiento,
            Estribo = t.Estribo.Nombre,
            SeparacionCm = t.Separaciones,
            LongitudConfinadaCm = t.LongitudConfinada,
            GrapasParalelasAX = t.GrapasParalelasAX,
            GrapasParalelasAY = t.GrapasParalelasAY,
            Fc = fc
        };
    }
}

/// <summary>Lo que propone el diseño automático.</summary>
public sealed class DisenoDeColumna
{
    /// <summary>El armado longitudinal propuesto.</summary>
    public required ArmadoDeColumna Armado { get; init; }

    /// <summary>El refuerzo transversal propuesto.</summary>
    public required RefuerzoTransversal Transversal { get; init; }

    /// <summary>La revisión completa con ese armado.</summary>
    public required ResultadoDeColumna Revision { get; init; }

    /// <summary>El renglón para la tabla de secciones de CadLink (null en T y L).</summary>
    public FilaDeSeccionCadLink? Fila { get; init; }

    /// <summary>Lo que hay que avisar del diseño.</summary>
    public List<string> Avisos { get; } = new();

    /// <summary>¿El diseño cumple todas las revisiones?</summary>
    public bool Cumple => Revision.Cumple;
}

/// <summary>El diseño automático de columnas.</summary>
public static class DisenoDeColumnas
{
    /// <summary>
    /// Diseña la columna: el armado longitudinal (rectangular y circular; en T y L se conserva el
    /// que trae) y el refuerzo transversal, y la revisa completa.
    /// </summary>
    /// <param name="plantilla">La columna con su forma, materiales y combinaciones; de su armado solo cuentan la forma, las medidas y el recubrimiento.</param>
    /// <param name="opciones">Las opciones; si no se dan, las de omisión.</param>
    public static DisenoDeColumna Disenar(ColumnaDeConcreto plantilla, OpcionesDeDisenoDeColumna? opciones = null)
    {
        opciones ??= new OpcionesDeDisenoDeColumna();
        var avisos = new List<string>();
        var armado = ArmadoLongitudinal(plantilla, opciones, avisos);
        var columna = plantilla with { Armado = armado };
        var superficie = armado.Seccion.Superficie(columna.Meridianos);
        var transversal = DisenarTransversal(columna, superficie, opciones, avisos);
        var revision = RevisionDeColumnas.Revisar(columna, superficie, transversal);
        var d = new DisenoDeColumna
        {
            Armado = armado,
            Transversal = transversal,
            Revision = revision,
            Fila = FilaDeSeccionCadLink.De(armado, transversal)
        };
        d.Avisos.AddRange(avisos);

        if (plantilla.Ductilidad == Ductilidad.Alta && revision.Traslape is not null)
        {
            d.Avisos.Add($"En el traslape ({revision.Traslape.Longitud:0} cm en la mitad central) los estribos van @{transversal.SeparacionEnTraslapeUsada:0.#} cm "
                         + "(8.4.4.5): la tabla de CadLink no tiene esa zona, se indica en el plano.");
        }

        return d;
    }

    /// <summary>
    /// El armado longitudinal de menor área que resiste todas las combinaciones (relación ≤ 1). Si
    /// ninguno alcanza, el de mayor área, con un aviso.
    /// </summary>
    public static ArmadoDeColumna ArmadoLongitudinal(ColumnaDeConcreto plantilla, OpcionesDeDisenoDeColumna opciones, List<string> avisos)
    {
        if (plantilla.Armado.Forma is FormaDeColumna.T or FormaDeColumna.L)
        {
            avisos.Add("T y L: se conserva el armado longitudinal de la plantilla; el diseño automático de su armado queda pendiente.");
            return plantilla.Armado;
        }

        var candidatos = Candidatos(plantilla, opciones);

        if (candidatos.Count == 0)
        {
            avisos.Add("No hay acomodo de barras que cumpla la cuantía y las separaciones con las varillas dadas: se conserva el armado de la plantilla.");
            return plantilla.Armado;
        }

        bool Resiste(ArmadoDeColumna a)
        {
            var columna = plantilla with { Armado = a };
            return RevisionDeColumnas.RelacionMaxima(columna, a.Seccion.Superficie(plantilla.Meridianos)) <= 1.0 + 1e-9;
        }

        var cache = new Dictionary<int, bool>();
        bool Pasa(int i) => cache.TryGetValue(i, out var v) ? v : cache[i] = Resiste(candidatos[i]);

        if (!Pasa(candidatos.Count - 1))
        {
            avisos.Add("Ni con la mayor cuantía permitida resiste todas las combinaciones: hay que agrandar la sección o subir f'c.");
            return candidatos[^1];
        }

        // D/C baja al crecer el área: búsqueda binaria del primero que pasa.
        int bajo = -1, alto = candidatos.Count - 1;

        while (alto - bajo > 1)
        {
            var medio = (bajo + alto) / 2;

            if (Pasa(medio))
            {
                alto = medio;
            }
            else
            {
                bajo = medio;
            }
        }

        // Entre los que no pasan de la tolerancia de área, el de menos barras que también resista.
        var area = candidatos[alto].Seccion.Ast;
        var elegido = alto;

        for (var i = alto + 1; i < candidatos.Count && candidatos[i].Seccion.Ast <= area * (1 + opciones.ToleranciaDeArea) + 1e-9; i++)
        {
            if (candidatos[i].NumeroDeBarras < candidatos[elegido].NumeroDeBarras && Pasa(i))
            {
                elegido = i;
            }
        }

        return candidatos[elegido];
    }

    /// <summary>
    /// Los acomodos de barras que cumplen cuantías y separaciones, de menor a mayor área (en área
    /// igual, el de menos barras).
    /// </summary>
    public static IReadOnlyList<ArmadoDeColumna> Candidatos(ColumnaDeConcreto plantilla, OpcionesDeDisenoDeColumna opciones)
    {
        var base0 = plantilla.Armado;
        var s = base0.Seccion;
        var d = plantilla.Ductilidad;
        var rhoMax = ReglasDeColumnas.CuantiaMaxima(d);
        var estribo = opciones.Estribo ?? CatalogoVarillas.Numero(3);
        var lista = new List<(double Area, int Barras, int Diametros, ArmadoDeColumna Armado)>();
        double SeparacionMaxima(double dimension) =>
            d == Ductilidad.Baja ? opciones.SeparacionMaximaEnBaja : ReglasDeColumnas.SeparacionMaximaEntreBarras(dimension);

        if (base0.Forma == FormaDeColumna.Circular)
        {
            var dCol = base0.B;

            foreach (var v in opciones.Diametros)
            {
                var radio = (dCol / 2) - base0.Recubrimiento - estribo.DiametroCm - (v.DiametroCm / 2);

                for (var n = 6; n <= 48; n += 2)
                {
                    var centro = 2 * radio * Math.Sin(Math.PI / n);
                    var libre = centro - v.DiametroCm;

                    if (libre < DoblecesYSeparaciones.LibreEnColumnas(v.DiametroCm, plantilla.TamanoAgregado))
                    {
                        break;
                    }

                    var rho = n * v.AreaCm2 / s.Ag;

                    if (centro > SeparacionMaxima(dCol) || rho < ReglasDeColumnas.CuantiaMinima - 1e-12 || rho > rhoMax)
                    {
                        continue;
                    }

                    var a = ArmadosDeColumna.Circular(dCol, n, v, s.Concreto, s.Acero, opciones.Zuncho, base0.Recubrimiento, estribo);
                    lista.Add((a.Seccion.Ast, n, 1, a));
                }
            }
        }
        else if (base0.Forma == FormaDeColumna.Rectangular)
        {
            var b = base0.B;
            var h = base0.H;

            foreach (var vc in opciones.Diametros)
            {
                foreach (var vi in opciones.Diametros.Where(v => v.Octavos <= vc.Octavos))
                {
                    var inset = base0.Recubrimiento + estribo.DiametroCm + (vc.DiametroCm / 2);
                    var largoX = b - (2 * inset);
                    var largoY = h - (2 * inset);
                    var minima = DoblecesYSeparaciones.LibreEnColumnas(vc.DiametroCm, plantilla.TamanoAgregado);
                    var rangoX = Rango(largoX, vc.DiametroCm, minima, SeparacionMaxima(b));
                    var rangoY = Rango(largoY, vc.DiametroCm, minima, SeparacionMaxima(h));

                    foreach (var nx in rangoX)
                    {
                        foreach (var ny in rangoY)
                        {
                            if (nx == 0 && ny == 0 && vi.Octavos != vc.Octavos)
                            {
                                continue;
                            }

                            var area = (4 * vc.AreaCm2) + (2 * (nx + ny) * vi.AreaCm2);
                            var rho = area / s.Ag;

                            if (rho < ReglasDeColumnas.CuantiaMinima - 1e-12 || rho > rhoMax)
                            {
                                continue;
                            }

                            var a = ArmadosDeColumna.Rectangular(b, h, vc, nx, vi, ny, vi, s.Concreto, s.Acero, base0.Recubrimiento, estribo);
                            lista.Add((area, 4 + (2 * (nx + ny)), nx + ny > 0 && vi.Octavos != vc.Octavos ? 2 : 1, a));
                        }
                    }
                }
            }
        }

        return lista.OrderBy(x => Math.Round(x.Area, 6)).ThenBy(x => x.Barras).ThenBy(x => x.Diametros).Select(x => x.Armado).ToList();
    }

    /// <summary>
    /// Diseña el refuerzo transversal para el armado de la columna (rectangular y circular; en T y
    /// L, un estribo por brazo sin grapas, con aviso).
    /// </summary>
    public static RefuerzoTransversal DisenarTransversal(
        ColumnaDeConcreto columna, SuperficieDeInteraccion superficie, OpcionesDeDisenoDeColumna opciones, List<string> avisos)
    {
        var armado = columna.Armado;
        var minimo = ReglasDeColumnas.OctavosMinimosDelEstribo(armado.MasGruesa);
        var estribos = opciones.Estribo is VarillaCorrugada fijo
            ? new[] { fijo }
            : CatalogoVarillas.DeEstribos.Where(v => v.Octavos >= minimo).ToArray();

        var grapas = new List<(int X, int Y)> { (0, 0) };

        if (armado.Forma == FormaDeColumna.Rectangular)
        {
            grapas = Enumerable.Range(0, armado.IntermediasEnCaraY + 1)
                .SelectMany(gx => Enumerable.Range(0, armado.IntermediasEnCaraX + 1).Select(gy => (X: gx, Y: gy)))
                .OrderBy(g => g.X + g.Y).ThenBy(g => Math.Abs(g.X - g.Y)).ToList();
        }
        else if (armado.Forma != FormaDeColumna.Circular)
        {
            avisos.Add("T y L: se propone un estribo cerrado por brazo, sin grapas; el diseño automático de grapas en estas secciones queda pendiente. "
                       + "Revise el soporte lateral y hx en la revisión.");
        }

        var capacidades = new[]
        {
            CortanteDeColumnas.Capacidad(columna, superficie, DireccionDeCortante.X),
            CortanteDeColumnas.Capacidad(columna, superficie, DireccionDeCortante.Y)
        };
        RefuerzoTransversal? mejor = null;

        foreach (var e in estribos)
        {
            foreach (var (gx, gy) in grapas)
            {
                var t = Separaciones(columna, superficie, opciones, capacidades, new RefuerzoTransversal
                {
                    Estribo = e,
                    GrapasParalelasAX = gx,
                    GrapasParalelasAY = gy,
                    Zuncho = armado.Forma == FormaDeColumna.Circular && opciones.Zuncho
                });

                if (t is null)
                {
                    continue;
                }

                if (t.SeparacionConfinada >= opciones.SeparacionMinimaPractica - 1e-9)
                {
                    return t;
                }

                if (mejor is null || t.SeparacionConfinada > mejor.SeparacionConfinada)
                {
                    mejor = t;
                }
            }
        }

        if (mejor is null)
        {
            avisos.Add("Ningún arreglo de estribos y grapas cumple el soporte lateral y hx: se propone el estribo mínimo y hay que revisarlo.");
            return new RefuerzoTransversal
            {
                Estribo = estribos[0],
                SeparacionConfinada = opciones.SeparacionMinimaPractica,
                SeparacionCentral = opciones.SeparacionMinimaPractica,
                LongitudConfinada = Arriba(columna.AlturaLibre / 6, opciones.PasoDeLongitud)
            };
        }

        avisos.Add($"La separación en lo quedó en {mejor.SeparacionConfinada:0.#} cm, menos que {opciones.SeparacionMinimaPractica:0.#} cm: "
                   + "conviene una sección mayor o un estribo más grueso.");
        return mejor;
    }

    /// <summary>
    /// Las separaciones para un estribo y unas grapas dados, o null si el arreglo no cumple el
    /// soporte lateral o hx.
    /// </summary>
    private static RefuerzoTransversal? Separaciones(
        ColumnaDeConcreto columna, SuperficieDeInteraccion superficie, OpcionesDeDisenoDeColumna opciones,
        IReadOnlyList<CapacidadACortante> capacidades, RefuerzoTransversal prueba)
    {
        var armado = columna.Armado;
        var sec = armado.Seccion;
        var c = sec.Concreto;
        var arreglo = ArregloTransversal.De(armado, prueba);
        var limites = RevisionDeColumnas.Limites(columna, arreglo, prueba.Estribo);
        var circular = armado.Forma == FormaDeColumna.Circular;
        var rectangular = armado.Forma == FormaDeColumna.Rectangular;

        if (rectangular)
        {
            if (!arreglo.AlternasSoportadas || arreglo.LibreMaxima > 15.0 + 1e-9)
            {
                return null;
            }

            if (limites.ExtremosConfinados && (arreglo.Hx > limites.HxMaximo + 1e-9 || (limites.CargaAlta && !arreglo.TodasSoportadas)))
            {
                return null;
            }
        }

        var so = limites.SeparacionConfinada;
        var s = limites.SeparacionCentral;
        var nudo = limites.SeparacionEnNudo;
        var puMax = RevisionDeColumnas.PuMaximaConSismo(columna);

        // Ash (alta) y ρs de los zunchos.
        if (columna.Ductilidad == Ductilidad.Alta && !circular)
        {
            var fyt = ReglasDeColumnas.FytDeConfinamiento(sec.Acero);
            var (valor, _) = ReglasDeColumnas.AshEntreSbc(sec.Ag, armado.AreaDelNucleo, c.Fc, fyt, limites.CargaAlta, puMax, arreglo.Nl);
            var porAsh = arreglo.Brazos.Min(b => Math.Min(b.AreaRamasX / (valor * b.BcRamasX), b.AreaRamasY / (valor * b.BcRamasY)));
            so = Math.Min(so, porAsh);
            nudo = Math.Min(nudo, (columna.NudoConfinadoPorVigas ? 2.0 : 1.0) * porAsh);
        }

        if (circular && (prueba.Zuncho || columna.Ductilidad == Ductilidad.Alta))
        {
            var fyt = ReglasDeColumnas.FytDeConfinamiento(sec.Acero);
            var dc = armado.B - (2 * armado.Recubrimiento);
            var (rhoS, _) = ReglasDeColumnas.CuantiaVolumetrica(columna.Ductilidad, sec.Ag, Math.PI * dc * dc / 4, c.Fc, fyt, limites.CargaAlta, puMax);
            so = Math.Min(so, 4 * prueba.Estribo.AreaCm2 / (dc * rhoS));

            if (prueba.Zuncho)
            {
                var (_, maximo) = ReglasDeColumnas.PasoLibreDelZuncho(columna.TamanoAgregado);
                so = Math.Min(so, maximo + prueba.Estribo.DiametroCm);
            }
        }

        // El cortante: la separación que pide cada zona con su Vc, y Av mínimo.
        var tanteo = new RefuerzoTransversal
        {
            Estribo = prueba.Estribo,
            GrapasParalelasAX = prueba.GrapasParalelasAX,
            GrapasParalelasAY = prueba.GrapasParalelasAY,
            Zuncho = prueba.Zuncho,
            SeparacionConfinada = Math.Max(so, 1.0),
            SeparacionCentral = Math.Max(s, 1.0),
            LongitudConfinada = limites.LongitudConfinada
        };

        foreach (var direccion in new[] { DireccionDeCortante.X, DireccionDeCortante.Y })
        {
            var v = CortanteDeColumnas.Revisar(columna, superficie, arreglo, tanteo, direccion, null, capacidades[(int)direccion]);
            var fytV = ReglasDeColumnas.FytDeCortante(sec.Acero, columna.Ductilidad);
            var porMinimo = v.Av / ReglasDeColumnas.AvMinimoEntreS(c, v.Bw, fytV);
            so = Math.Min(so, Math.Min(v.SeparacionRequeridaEnLo, porMinimo));
            s = Math.Min(s, Math.Min(v.SeparacionRequeridaFuera, porMinimo));

            if (v.VDiseno > v.FR * v.VcFuera)
            {
                var alto = (v.VDiseno / v.FR) - v.VcFuera > 1.1 * c.RaizFcCortante * v.Bw * v.D;
                s = Math.Min(s, ReglasDeColumnas.SeparacionPorCortante(v.D, alto));
            }
        }

        // La central nunca es menor que la de lo; el nudo sigue con la de lo si su propio límite es mayor.
        var paso = opciones.PasoDeSeparacion;
        var central = Abajo(s, paso);
        var soFinal = Math.Min(Abajo(so, paso), central);
        var enNudo = Abajo(nudo, paso);

        if (soFinal <= 0)
        {
            return null;
        }

        return new RefuerzoTransversal
        {
            Estribo = prueba.Estribo,
            GrapasParalelasAX = prueba.GrapasParalelasAX,
            GrapasParalelasAY = prueba.GrapasParalelasAY,
            Zuncho = prueba.Zuncho,
            SeparacionConfinada = soFinal,
            SeparacionCentral = central,
            LongitudConfinada = limites.ExtremosConfinados ? Arriba(limites.LongitudConfinada, opciones.PasoDeLongitud) : 0,
            SeparacionEnNudo = enNudo > 0 ? Math.Min(enNudo, soFinal) : soFinal,
            SeparacionEnTraslape = columna.Ductilidad == Ductilidad.Alta ? soFinal : 0
        };
    }

    /// <summary>Las cantidades de barras intermedias por cara que cumplen las separaciones libre mínima y entre centros máxima.</summary>
    private static IEnumerable<int> Rango(double largo, double db, double libreMinima, double centrosMaxima)
    {
        for (var n = 0; n <= 20; n++)
        {
            var centros = largo / (n + 1);

            if (centros - db < libreMinima - 1e-9)
            {
                yield break;
            }

            if (centros <= centrosMaxima + 1e-9)
            {
                yield return n;
            }
        }
    }

    private static double Abajo(double valor, double paso)
    {
        if (double.IsPositiveInfinity(valor))
        {
            return double.PositiveInfinity;
        }

        var r = Math.Floor((valor / paso) + 1e-9) * paso;
        return r > 0 ? r : Math.Floor((valor / (paso / 2)) + 1e-9) * (paso / 2);
    }

    private static double Arriba(double valor, double paso) => Math.Ceiling((valor / paso) - 1e-9) * paso;
}
