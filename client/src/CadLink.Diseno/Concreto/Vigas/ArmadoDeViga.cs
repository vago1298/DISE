namespace CadLink.Diseno.Concreto.Vigas;

// ============================================================================
//  LA VIGA Y SU ARMADO (NTC-Concreto 2023, 6.3, 7.3, 8.3 y 14.2)
//
//  Los datos que comparten todas las revisiones de vigas: la sección de concreto, los
//  materiales, el grado de ductilidad, el recubrimiento y el estribo; y cómo va el acero
//  longitudinal en cada lecho, en una o dos capas.
//
//  De aquí salen el peralte efectivo de cada lecho y las capas de acero que la capa común
//  (Flexion.Resistencia) necesita para el análisis por compatibilidad de deformaciones, para
//  momento positivo (lecho inferior en tensión) y negativo (lecho superior en tensión).
//
//  Dos convenciones que vale la pena tener presentes:
//
//    - Las varillas de la capa 1 de un lecho se apoyan en el estribo: su centro queda a
//      recubrimiento + estribo + db/2 de la cara. La capa 2 va a la separación libre entre
//      capas de 14.2.2 (el mayor de db y 2 cm), pero no a menos de la «cama de bastones» de
//      CadLink (2.5 cm, CadLink.Cad.Bastones.SeparacionCamaCm), que es como se dibuja.
//    - En una viga T el patín es la losa, arriba. Trabaja a compresión con momento positivo; con
//      momento negativo queda en tensión y la sección que resiste es el alma, bw × h (el acero
//      de la losa dentro del ancho efectivo no se cuenta: queda del lado de la seguridad para MR
//      negativo, pero no para el cortante por capacidad, y se avisa allí).
//
//  Adaptado de motor/core/seccion.py, motor/core/flexion.py (peralte_efectivo) y
//  motor/core/armadura.py de STRUCTURAL DESIGN (© 2026 Luis Maldonado de la Torre, licencia MIT;
//  ver AGRADECIMIENTOS.md). Las ecuaciones son las de la NTC-Concreto 2023.
// ============================================================================

/// <summary>El lecho de una viga.</summary>
public enum Lecho
{
    /// <summary>Arriba: trabaja a tensión con momento negativo (en los apoyos).</summary>
    Superior,

    /// <summary>Abajo: trabaja a tensión con momento positivo (en el claro).</summary>
    Inferior
}

/// <summary>Varillas iguales de una capa: cuántas y de qué número.</summary>
/// <param name="Cantidad">Número de varillas.</param>
/// <param name="Diametro">La varilla del catálogo mexicano (el «Diametro» de CadLink: #4, #6…).</param>
public sealed record GrupoDeBarras(int Cantidad, VarillaCorrugada Diametro)
{
    /// <summary>Área del grupo, cm².</summary>
    public double Area => Cantidad * Diametro.AreaCm2;

    /// <summary>Como se escribe en un plano: «3#6».</summary>
    public override string ToString() => $"{Cantidad}{Diametro.Nombre}";
}

/// <summary>
/// Las varillas de un lecho, en una capa o en dos. Cada capa puede llevar grupos de diámetros
/// distintos (las corridas de esquina y las intermedias, por ejemplo).
/// </summary>
/// <param name="Capa1">La capa pegada al estribo.</param>
/// <param name="Capa2">La segunda capa, hacia el centro de la viga (vacía si no la hay).</param>
public sealed record LechoDeBarras(IReadOnlyList<GrupoDeBarras> Capa1, IReadOnlyList<GrupoDeBarras> Capa2)
{
    /// <summary>Un lecho sin varillas.</summary>
    public static LechoDeBarras Vacio { get; } = new(Array.Empty<GrupoDeBarras>(), Array.Empty<GrupoDeBarras>());

    /// <summary>Un lecho de una sola capa con varillas iguales.</summary>
    public static LechoDeBarras De(int cantidad, VarillaCorrugada varilla) =>
        cantidad <= 0 ? Vacio : new(new[] { new GrupoDeBarras(cantidad, varilla) }, Array.Empty<GrupoDeBarras>());

    /// <summary>El mismo lecho con más varillas en la capa 1.</summary>
    public LechoDeBarras MasEnCapa1(int cantidad, VarillaCorrugada varilla) =>
        cantidad <= 0 ? this : this with { Capa1 = Capa1.Append(new GrupoDeBarras(cantidad, varilla)).ToArray() };

    /// <summary>El mismo lecho con más varillas en la capa 2.</summary>
    public LechoDeBarras MasEnCapa2(int cantidad, VarillaCorrugada varilla) =>
        cantidad <= 0 ? this : this with { Capa2 = Capa2.Append(new GrupoDeBarras(cantidad, varilla)).ToArray() };

    /// <summary>Área total del lecho, cm².</summary>
    public double Area => Capa1.Sum(g => g.Area) + Capa2.Sum(g => g.Area);

    /// <summary>Varillas en la capa 1.</summary>
    public int BarrasEnCapa1 => Capa1.Sum(g => g.Cantidad);

    /// <summary>Varillas en la capa 2.</summary>
    public int BarrasEnCapa2 => Capa2.Sum(g => g.Cantidad);

    /// <summary>Varillas del lecho.</summary>
    public int Barras => BarrasEnCapa1 + BarrasEnCapa2;

    /// <summary>¿Tiene varillas?</summary>
    public bool TieneBarras => Barras > 0;

    /// <summary>El diámetro de la varilla más gruesa del lecho, cm (0 si está vacío).</summary>
    public double DiametroMayor => Todas.Select(g => g.Diametro.DiametroCm).DefaultIfEmpty(0).Max();

    /// <summary>El diámetro de la varilla más delgada del lecho, cm (0 si está vacío).</summary>
    public double DiametroMenor => Todas.Select(g => g.Diametro.DiametroCm).DefaultIfEmpty(0).Min();

    /// <summary>Todos los grupos, de la capa 1 y de la capa 2.</summary>
    public IEnumerable<GrupoDeBarras> Todas => Capa1.Concat(Capa2);

    /// <summary>
    /// Las capas del lecho con su profundidad medida desde la cara de la viga de ese lecho, cm.
    /// Cada grupo es una capa para la capa común: sus centros quedan a alPanoDelEstribo + db/2
    /// (capa 1) o detrás de la varilla más gruesa de la capa 1 más la separación (capa 2).
    /// </summary>
    /// <param name="alPanoDelEstribo">Recubrimiento libre más el diámetro del estribo, cm.</param>
    /// <param name="separacionMinima">La separación libre mínima entre capas que se quiere respetar, cm.</param>
    public IReadOnlyList<CapaDeAcero> CapasDesdeLaCara(double alPanoDelEstribo, double separacionMinima)
    {
        var capas = new List<CapaDeAcero>();
        var db1 = Capa1.Select(g => g.Diametro.DiametroCm).DefaultIfEmpty(0).Max();

        foreach (var g in Capa1)
        {
            capas.Add(new CapaDeAcero(g.Area, alPanoDelEstribo + (g.Diametro.DiametroCm / 2)));
        }

        if (Capa2.Count > 0)
        {
            var db2 = Capa2.Max(g => g.Diametro.DiametroCm);
            var arranque = alPanoDelEstribo + db1 + SeparacionEntreCapas(db1, db2, separacionMinima);

            foreach (var g in Capa2)
            {
                capas.Add(new CapaDeAcero(g.Area, arranque + (g.Diametro.DiametroCm / 2)));
            }
        }

        return capas;
    }

    /// <summary>
    /// La separación libre vertical entre la capa 1 y la 2: el mayor de db y 2 cm (14.2.2), y no
    /// menos de <paramref name="separacionMinima"/>.
    /// </summary>
    public static double SeparacionEntreCapas(double db1, double db2, double separacionMinima) =>
        Math.Max(DoblecesYSeparaciones.EntreCapas(Math.Max(db1, db2)), separacionMinima);

    /// <summary>Distancia de la cara del lecho al centroide de su acero, cm.</summary>
    public double Centroide(double alPanoDelEstribo, double separacionMinima)
    {
        var capas = CapasDesdeLaCara(alPanoDelEstribo, separacionMinima);
        var area = capas.Sum(c => c.As);
        return area > 0 ? capas.Sum(c => c.As * c.Profundidad) / area : alPanoDelEstribo;
    }

    /// <summary>«2#6 + 2#5 (2a capa)».</summary>
    public override string ToString()
    {
        var c1 = string.Join(" + ", Capa1.Select(g => g.ToString()));
        var c2 = string.Join(" + ", Capa2.Select(g => g.ToString()));
        return c2.Length == 0 ? (c1.Length == 0 ? "—" : c1) : $"{c1} + {c2} (2a capa)";
    }
}

/// <summary>El acero longitudinal de una sección de viga.</summary>
/// <param name="Superior">El lecho de arriba.</param>
/// <param name="Inferior">El lecho de abajo.</param>
/// <param name="PielPorCara">Varillas longitudinales en cada cara lateral (refuerzo de piel, 6.3.7.2.3); CadLink las guarda como NInter.</param>
/// <param name="Piel">El número de esas varillas (DiamInter de CadLink).</param>
public sealed record ArmadoDeSeccion(LechoDeBarras Superior, LechoDeBarras Inferior, int PielPorCara = 0, VarillaCorrugada? Piel = null)
{
    /// <summary>El lecho que se pide.</summary>
    public LechoDeBarras De(Lecho lecho) => lecho == Lecho.Superior ? Superior : Inferior;

    /// <summary>Un armado de dos lechos de una capa cada uno.</summary>
    public static ArmadoDeSeccion Simple(int nSup, VarillaCorrugada vSup, int nInf, VarillaCorrugada vInf) =>
        new(LechoDeBarras.De(nSup, vSup), LechoDeBarras.De(nInf, vInf));
}

/// <summary>
/// Una viga de concreto reforzado: su sección, sus materiales, su grado de ductilidad y lo que
/// fija la posición del acero (recubrimiento, estribo y separación entre capas).
/// </summary>
/// <param name="Seccion">Rectangular o T con el patín arriba (5.2.1.4.2 para el ancho del patín).</param>
/// <param name="Concreto">El concreto: f'c, clase y agregado.</param>
/// <param name="Acero">El acero longitudinal.</param>
/// <param name="Ductilidad">Baja (capítulo 6), media (7) o alta (8).</param>
/// <param name="Recubrimiento">Recubrimiento libre al estribo, cm (4.13).</param>
/// <param name="Estribo">La varilla del estribo; si no se da, #3 (el mínimo de 14.7.3.3 con varillas hasta el #10).</param>
/// <param name="TamanoAgregado">Tamaño máximo del agregado, cm (14.2.1 y 14.7.3.2).</param>
/// <param name="AceroTransversal">El acero de los estribos, si es distinto del longitudinal.</param>
/// <param name="SeparacionEntreCapas">
/// Separación libre mínima entre capas que se usa además de 14.2.2, cm. Por omisión 2.5 cm, la
/// cama de bastones con que CadLink dibuja (CadLink.Cad.Bastones.SeparacionCamaCm).
/// </param>
/// <param name="Isostatica">
/// La viga es isostática: con el patín en tensión, el bw de As,mín es el menor de bf y 2bw (6.3.5.1.2).
/// </param>
public sealed record VigaDeConcreto(
    SeccionDeViga Seccion, MaterialConcreto Concreto, MaterialAcero Acero, Ductilidad Ductilidad,
    double Recubrimiento = 4.0, VarillaCorrugada? Estribo = null, double TamanoAgregado = 2.0,
    MaterialAcero? AceroTransversal = null, double SeparacionEntreCapas = 2.5, bool Isostatica = false)
{
    /// <summary>El estribo con que se calcula: el dado o el #3.</summary>
    public VarillaCorrugada EstriboDeCalculo => Estribo ?? CatalogoVarillas.Numero(3);

    /// <summary>El acero de los estribos.</summary>
    public MaterialAcero AceroDeEstribos => AceroTransversal ?? Acero;

    /// <summary>Ancho del alma, cm.</summary>
    public double Bw => Seccion.Bw;

    /// <summary>Peralte total, cm.</summary>
    public double H => Seccion.H;

    /// <summary>Ag, el área bruta de la sección (el alma más los patines de la T), cm².</summary>
    public double AreaBruta => Seccion.EsT ? (Bw * (H - Seccion.Hf)) + (Seccion.Bf * Seccion.Hf) : Bw * H;

    /// <summary>De la cara de la viga a la cara interior del estribo, donde se apoyan las varillas, cm.</summary>
    public double AlPanoDelEstribo => Recubrimiento + EstriboDeCalculo.DiametroCm;

    /// <summary>La misma viga con otro estribo.</summary>
    public VigaDeConcreto ConEstribo(VarillaCorrugada estribo) => this with { Estribo = estribo };

    /// <summary>
    /// La sección de concreto que trabaja con el momento que pone en tensión a ese lecho: la T
    /// completa con momento positivo; el alma rectangular con momento negativo.
    /// </summary>
    public SeccionDeViga SeccionPara(Lecho enTension) =>
        enTension == Lecho.Inferior ? Seccion : SeccionDeViga.Rectangular(Bw, H);

    /// <summary>
    /// Las capas de acero de la sección, con su profundidad medida desde la fibra comprimida,
    /// para el momento que pone en tensión al lecho dado.
    /// </summary>
    public IReadOnlyList<CapaDeAcero> Capas(ArmadoDeSeccion armado, Lecho enTension, double areaReservada = 0)
    {
        var tension = armado.De(enTension).CapasDesdeLaCara(AlPanoDelEstribo, SeparacionEntreCapas);
        var compresion = armado.De(Otro(enTension)).CapasDesdeLaCara(AlPanoDelEstribo, SeparacionEntreCapas);

        // El acero que se aparta para la torsión (6.2.3.4.3) no cuenta a flexión: se quita en
        // proporción del área de cada capa de tensión.
        var areaTension = tension.Sum(k => k.As);
        var factor = areaTension > 0 ? Math.Max(0, areaTension - areaReservada) / areaTension : 0;

        var capas = new List<CapaDeAcero>();
        capas.AddRange(tension.Select(k => new CapaDeAcero(k.As * factor, H - k.Profundidad)));
        capas.AddRange(compresion);
        return capas;
    }

    /// <summary>
    /// Peralte efectivo del lecho en tensión: de la fibra comprimida al centroide de su acero, cm.
    /// Si el lecho está vacío se supone una varilla #4 en una capa.
    /// </summary>
    public double PeralteEfectivo(LechoDeBarras enTension) =>
        enTension.TieneBarras
            ? H - enTension.Centroide(AlPanoDelEstribo, SeparacionEntreCapas)
            : H - AlPanoDelEstribo - (CatalogoVarillas.Numero(4).DiametroCm / 2);

    /// <summary>Peralte efectivo con el lecho dado en tensión, cm.</summary>
    public double PeralteEfectivo(ArmadoDeSeccion armado, Lecho enTension) => PeralteEfectivo(armado.De(enTension));

    /// <summary>
    /// Lo que resiste la sección a flexión con ese lecho en tensión, por compatibilidad de
    /// deformaciones (3.6 y 5.2), con el acero del otro lecho trabajando a compresión.
    /// </summary>
    /// <param name="armado">Las varillas de la sección.</param>
    /// <param name="enTension">El lecho que el momento pone en tensión.</param>
    /// <param name="areaReservada">Área del lecho en tensión que se aparta para la torsión, cm².</param>
    public ResultadoFlexion Resistencia(ArmadoDeSeccion armado, Lecho enTension, double areaReservada = 0) =>
        Flexion.Resistencia(SeccionPara(enTension), Capas(armado, enTension, areaReservada), Concreto, Acero);

    /// <summary>
    /// La resistencia probable a flexión, Mpr, kg-cm (8.2.4): con las hipótesis de 3.6, todo el
    /// acero que se desarrolla en la sección, un esfuerzo de fluencia de 1.25fy y FR = 1.
    /// </summary>
    /// <remarks>
    /// El 1.25fy es el de 8.2.4.b; el FR = 1 lo explica el comentario a 7.3.2: se busca el máximo
    /// momento que puede desarrollar la viga, no uno de diseño. 7.3.2.2.1 manda usarlo también en
    /// ductilidad media. Se calcula con la capa común cambiando fy: así el acero de compresión
    /// trabaja con su esfuerzo real y no con 1.25fy supuesto.
    /// </remarks>
    public double MomentoProbable(ArmadoDeSeccion armado, Lecho enTension) =>
        Flexion.Resistencia(SeccionPara(enTension), Capas(armado, enTension), Concreto,
            new MaterialAcero(1.25 * Acero.Fy, Acero.Es)).Mn;

    /// <summary>El otro lecho.</summary>
    public static Lecho Otro(Lecho lecho) => lecho == Lecho.Superior ? Lecho.Inferior : Lecho.Superior;
}
