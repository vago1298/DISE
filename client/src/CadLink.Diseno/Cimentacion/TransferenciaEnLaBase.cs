using CadLink.Diseno.Concreto;

namespace CadLink.Diseno.Cimentacion;

// ============================================================================
//  TRANSFERENCIA COLUMNA–ZAPATA: APLASTAMIENTO Y ESPIGAS (NTC-Concreto 2023, 5.9, 6.10.3, 9.2.5)
//
//  APLASTAMIENTO (5.9.1.1, tabla 5.9.1.1). BR = FR·√(A2/A1)·0.85f'c·A1 ≤ 2·FR·0.85f'c·A1 si la
//  superficie de apoyo es más ancha que el área cargada en todos sus lados; FR·0.85f'c·A1 en los
//  demás casos (una columna de lindero al ras del borde). FR = 0.65 (tabla 3.8.2.1.e). A2 es la
//  base inferior de la pirámide (o el cono) de pendiente 1:2 (vertical:horizontal) contenida en el
//  apoyo y que tiene por base superior el área cargada: el área cargada desfasada e = mín(2h, la
//  distancia al borde), con aristas vivas, y para una columna girada su contorno real (no la
//  caja). En la base de la columna rige el menor de los dos aplastamientos: el del concreto de la
//  columna (sin confinamiento: FR·0.85f'c·A1) y el de la zapata (6.10.3.3.4).
//
//  ESPIGAS (6.10.3). El refuerzo que cruza la interfaz —las varillas de la columna prolongadas o
//  espigas— debe transmitir (6.10.3.1.2):
//    a) la compresión que excede BR: As ≥ (Pu − BR)/(FR·fy), con FR = 0.65 como el aplastamiento;
//    b) toda tensión que cruce la interfaz: As ≥ Tu/(0.9·fy);
//  y no ser menor que 0.005·Ag del elemento apoyado (6.10.3.4.1). La fuerza horizontal se revisa
//  por cortante por fricción (6.10.3.3.5 con 5.7): VR = FR·μ·(Avf·fy + Nu), fy ≤ 4 200, con la
//  compresión de la misma combinación (5.7.2.4) y los topes de la tabla 5.7.2.3. Las varillas se
//  anclan en la zapata con doblez estándar hacia el centro de la columna (9.2.5.6) una longitud
//  no menor que su longitud de desarrollo (9.2.5.7): Ldh a tensión (14.4.3) y Ldc a compresión,
//  recta, porque el doblez no cuenta a compresión (14.4.9, 14.4.1.2).
//
//  LO QUE NO SE REVISA AQUÍ: la flexocompresión de la interfaz con el momento (6.10.3.3.3, que
//  remite a 5.3). Si las espigas son las varillas de la columna prolongadas —lo usual,
//  6.10.3.5.1— esa revisión es la de la columna en su base (Concreto/Columnas). Con espigas de
//  menos área que la columna, se avisa.
//
//  El programa original revisaba el aplastamiento con la caja de la columna (no conservador en
//  columnas giradas) y no revisaba las espigas de 0.005·Ag (revisión, problema 18).
//
//  Adaptado de motor/cimentacion/verificacion.py (aplastamiento) y cimentacion_engine.py
//  (_anclaje_columnas) de STRUCTURAL DESIGN (© 2026 Luis Maldonado de la Torre,
//  licencia MIT; ver AGRADECIMIENTOS.md). Las ecuaciones son las de la NTC-Concreto 2023.
// ============================================================================

/// <summary>Las varillas que cruzan la interfaz columna–zapata: espigas o las de la columna prolongadas.</summary>
/// <param name="Cantidad">Cuántas.</param>
/// <param name="Varilla">De qué número.</param>
public sealed record EspigasDeColumna(int Cantidad, VarillaCorrugada Varilla)
{
    /// <summary>Su área total, cm².</summary>
    public double Area => Cantidad * Varilla.AreaCm2;

    /// <summary>Son las varillas de la columna prolongadas en la zapata (6.10.3.5.1); si no, espigas aparte.</summary>
    public bool SonLasDeLaColumna { get; init; } = true;

    /// <summary>Como se escribe en el plano: «8#6».</summary>
    public override string ToString() => $"{Cantidad}{Varilla.Nombre}";
}

/// <summary>El aplastamiento en una interfaz.</summary>
/// <param name="A1">Área cargada, cm².</param>
/// <param name="A2">Base de la pirámide de 1:2 dentro del apoyo, cm².</param>
/// <param name="BR">Resistencia de diseño al aplastamiento que rige (la menor de las dos caras), kg.</param>
/// <param name="ConConfinamiento">El apoyo es más ancho en todos sus lados (renglón a/b de la tabla 5.9.1.1).</param>
public sealed record AplastamientoEnLaBase(double A1, double A2, double BR, double BRDelApoyo, double BRDelElemento, bool ConConfinamiento);

/// <summary>Las cuentas de transferencia de carga de la columna (o dado) a la zapata.</summary>
public static class TransferenciaEnLaBase
{
    /// <summary>
    /// A2 de 5.9.1.1: el área cargada desfasada e = mín(2·espesor, la mayor distancia que cabe en
    /// el apoyo), con aristas vivas (cono para un círculo). El desfase se busca por bisección.
    /// </summary>
    /// <param name="cargada">El área cargada, polígono antihorario (para un círculo, null y se usa <paramref name="diametro"/>).</param>
    /// <param name="apoyo">El apoyo, polígono convexo antihorario.</param>
    /// <param name="espesor">Espesor del apoyo, cm (la pirámide baja con pendiente 1:2).</param>
    public static double AreaA2(IReadOnlyList<PuntoEnPlanta>? cargada, double diametro, PuntoEnPlanta centro, IReadOnlyList<PuntoEnPlanta> apoyo, double espesor)
    {
        if (cargada is null)
        {
            // Cono: el círculo de radio D/2 + e debe caber en el apoyo.
            var r0 = diametro / 2;
            var distancia = DistanciaAlBorde(apoyo, centro);
            var e = Math.Max(0, Math.Min(2 * espesor, distancia - r0));
            return Math.PI * (r0 + e) * (r0 + e);
        }

        bool Cabe(double e) => PoligonosConvexos.Desfasar(cargada, e).All(p => PoligonosConvexos.Contiene(apoyo, p, 1e-6));

        var alto = 2 * espesor;

        if (Cabe(alto))
        {
            return PoligonosConvexos.Area(PoligonosConvexos.Desfasar(cargada, alto));
        }

        double lo = 0, hi = alto;

        for (var i = 0; i < 60; i++)
        {
            var m = (lo + hi) / 2;

            if (Cabe(m))
            {
                lo = m;
            }
            else
            {
                hi = m;
            }
        }

        return lo <= 1e-9 ? PoligonosConvexos.Area(cargada) : PoligonosConvexos.Area(PoligonosConvexos.Desfasar(cargada, lo));
    }

    /// <summary>La menor distancia del punto a los lados del polígono convexo, cm.</summary>
    private static double DistanciaAlBorde(IReadOnlyList<PuntoEnPlanta> poligono, PuntoEnPlanta p)
    {
        var min = double.PositiveInfinity;

        for (var i = 0; i < poligono.Count; i++)
        {
            var a = poligono[i];
            var b = poligono[(i + 1) % poligono.Count];
            var lx = b.X - a.X;
            var ly = b.Y - a.Y;
            var largo = Math.Sqrt((lx * lx) + (ly * ly));
            min = Math.Min(min, Math.Abs((lx * (p.Y - a.Y)) - (ly * (p.X - a.X))) / largo);
        }

        return min;
    }

    /// <summary>
    /// El aplastamiento en la cara de contacto (tabla 5.9.1.1 y 6.10.3.3.4): el menor del concreto
    /// del elemento apoyado (FR·0.85f'c·A1) y del apoyo (con √(A2/A1) ≤ 2 si es más ancho en todos sus lados).
    /// </summary>
    /// <param name="a1">Área cargada, cm².</param>
    /// <param name="a2">A2 de 5.9.1.1, cm².</param>
    /// <param name="masAnchoEnTodosLados">El apoyo rebasa al área cargada en todos sus lados.</param>
    public static AplastamientoEnLaBase Aplastamiento(double a1, double a2, bool masAnchoEnTodosLados, MaterialConcreto elemento, MaterialConcreto apoyo)
    {
        const double fr = FactoresDeResistencia.Aplastamiento;
        var raiz = masAnchoEnTodosLados ? Math.Min(Math.Sqrt(Math.Max(a2, a1) / a1), 2.0) : 1.0;
        var brApoyo = fr * raiz * 0.85 * apoyo.Fc * a1;
        var brElemento = fr * 0.85 * elemento.Fc * a1;
        return new AplastamientoEnLaBase(a1, a2, Math.Min(brApoyo, brElemento), brApoyo, brElemento, masAnchoEnTodosLados);
    }

    /// <summary>
    /// Revisa la transferencia en una interfaz para todas las combinaciones y agrega las revisiones
    /// al resultado: compresión (aplastamiento más espigas), tensión, área mínima, cortante por
    /// fricción y anclaje de las espigas en la zapata.
    /// </summary>
    /// <param name="interfaz">Cómo se llama en la memoria: «columna–zapata», «dado–zapata».</param>
    /// <param name="agElemento">Ag del elemento apoyado, cm² (para 0.005·Ag).</param>
    /// <param name="disponible">La longitud vertical en que se anclan las espigas, cm (espesor menos recubrimiento y parrilla).</param>
    /// <param name="mu">Coeficiente de fricción de la tabla 5.7.2.1: 0.6 en una junta sin rugosidad intencional, 1.0 con rugosidad de 6 mm.</param>
    /// <param name="concretoDelApoyo">El concreto donde se anclan las espigas.</param>
    public static void Revisar(
        ResultadoDeRevision r, string interfaz, AplastamientoEnLaBase ap, EspigasDeColumna? espigas, double agElemento,
        IEnumerable<CargaEnCimentacion> combinaciones, double cargaAdicional, double disponible, double mu,
        MaterialConcreto concretoDelApoyo, MaterialAcero acero)
    {
        const string n = "NTC-Concreto 2023, ";
        var lista = combinaciones.ToList();
        var area = espigas?.Area ?? 0;

        // a) Compresión: aplastamiento más el acero que cruza (6.10.3.1.2.a).
        var peorCompresion = lista.Count == 0 ? null : lista.MaxBy(c => c.P + cargaAdicional);

        if (peorCompresion is not null)
        {
            var pu = peorCompresion.P + cargaAdicional;
            var resistencia = ap.BR + (FactoresDeResistencia.Aplastamiento * area * acero.Fy);
            r.Agregar(Revision.Resistencia($"Compresión en la interfaz {interfaz} (aplastamiento más espigas)",
                n + "5.9.1.1, 6.10.3.1.2.a y 6.10.3.3.4", pu, resistencia, "kg",
                $"{peorCompresion.Nombre}: BR = {ap.BR:0} kg (A1 = {ap.A1:0} cm², A2 = {ap.A2:0} cm²{(ap.ConConfinamiento ? "" : ", sin confinamiento")}); "
                + $"la compresión que pase de BR la toman las espigas con FR = 0.65"));
        }

        // b) Tensión en la interfaz (6.10.3.1.2.b).
        var peorTension = lista.Count == 0 ? null : lista.MinBy(c => c.P + cargaAdicional);

        if (peorTension is not null && peorTension.P + cargaAdicional < 0)
        {
            r.Agregar(Revision.Resistencia($"Tensión en la interfaz {interfaz}", n + "6.10.3.1.2.b",
                -(peorTension.P + cargaAdicional), FactoresDeResistencia.ControladaPorTension * area * acero.Fy, "kg",
                $"{peorTension.Nombre}: la tensión neta la toman las espigas con FR = 0.9"));
        }

        // Área mínima (6.10.3.4.1).
        r.Agregar(Revision.Minimo($"Acero que cruza la interfaz {interfaz}", n + "6.10.3.4.1", area, 0.005 * agElemento, "cm²",
            espigas is null ? "no se dieron espigas" : $"{espigas}: As ≥ 0.005·Ag = 0.005·{agElemento:0} cm²"));

        // Cortante por fricción en la junta (6.10.3.3.5 y 5.7).
        var peorCortante = lista.Count == 0 ? null
            : lista.MaxBy(c => c.CortanteHorizontal / Math.Max(1e-9, mu * ((area * Math.Min(acero.Fy, 4200.0)) + Math.Max(0, c.P + cargaAdicional))));

        if (peorCortante is not null && peorCortante.CortanteHorizontal > 0)
        {
            var nu = Math.Max(0, peorCortante.P + cargaAdicional);
            var vr = FactoresDeResistencia.Cortante * mu * ((area * Math.Min(acero.Fy, 4200.0)) + nu);
            var rugosa = mu >= 1.0 - 1e-9;
            var fc = concretoDelApoyo.Fc;
            var tope = rugosa
                ? Math.Min(0.2 * fc * ap.A1, Math.Min((34 + (0.08 * fc)) * ap.A1, 110 * ap.A1))
                : Math.Min(0.2 * fc * ap.A1, 55 * ap.A1);
            vr = Math.Min(vr, FactoresDeResistencia.Cortante * tope);
            r.Agregar(Revision.Resistencia($"Cortante por fricción en la junta {interfaz}", n + "6.10.3.3.5 y 5.7.2", peorCortante.CortanteHorizontal, vr, "kg",
                $"{peorCortante.Nombre}: VR = FR·μ(Avf·fy + Nu) con μ = {mu:0.0#} y Nu = {nu:0} kg (5.7.2.4); tope de la tabla 5.7.2.3"));
        }

        if (espigas is null)
        {
            return;
        }

        // Anclaje en la zapata: Ldh a tensión con el doblez (9.2.5.6) y Ldc recta a compresión.
        var v = espigas.Varilla;
        var ldh = Desarrollo.Gancho(v, concretoDelApoyo, acero, recubrimientoAmplio: true);
        var ldc = Desarrollo.Compresion(v, concretoDelApoyo, acero);
        var requerido = Math.Max(ldh, ldc);
        r.Agregar(Revision.Minimo($"Longitud para anclar las espigas {v.Nombre} en el apoyo ({interfaz})", n + "9.2.5.6, 9.2.5.7, 14.4.3.1 y 14.4.9",
            disponible, requerido, "cm",
            $"Ldh = {ldh:0.0} cm (con doblez hacia el centro de la columna, ψr = 0.7) y Ldc = {ldc:0.0} cm (recta: el doblez no cuenta a compresión)"));

        if (!espigas.SonLasDeLaColumna)
        {
            r.Avisos.Add($"Las espigas de la interfaz {interfaz} no son las varillas de la columna prolongadas: revise además la flexocompresión de la interfaz con ellas (6.10.3.3.3 y 5.3).");
        }
    }
}
