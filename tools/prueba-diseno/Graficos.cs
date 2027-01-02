using System.Xml;
using CadLink.Diseno;
using CadLink.Diseno.Concreto.Columnas;
using CadLink.Diseno.Concreto.Muros;
using CadLink.Diseno.Graficos;
using CadLink.Diseno.Integracion;

namespace CadLink.Pruebas.Diseno;

// ============================================================================
//  EL DIAGRAMA DE INTERACCIÓN 3D (CadLink.Diseno.Graficos)
//
//  La malla de la superficie, las demandas con su D/C, la vista 3D (proyección ortográfica, encuadre,
//  giro, zoom y el orden del pintor), el contorno a la Pu de una demanda, el SVG, las secciones desde
//  las tablas de CadLink y las demandas desde un texto o desde el modelo de ETABS. Datos comunes:
//    f'c = 250 kg/cm², fy = 4 200 kg/cm² (Grado 42).
//    Una #6 (db = 6/8·2.54 = 1.905 cm, A = π·1.905²/4 = 2.850230 cm²) con recubrimiento libre de 4 cm
//    y estribo #3 (0.9525 cm) queda con su centro a 4 + 0.9525 + 0.9525 = 5.905 cm de la cara.
//    COLUMNA 40 × 40 CON 8#6, dada como la da la App (desde la esquina inferior izquierda): barras en
//    x, y ∈ {5.905, 20, 34.095} menos el centro; centrada queda con barras en (±14.095, ±14.095),
//    (0, ±14.095) y (±14.095, 0), la misma de Columnas.cs. Ast = 8·2.850230 = 22.80184 cm².
//    De Columnas.cs: PR,máx = 0.65·379 081.6 = 246 403.1 kg (excentricidad mínima de 2 cm, 5.3.2.1),
//    PR de tensión = 0.9·(−4 200·22.80184) = −86 190.94 kg, P0 = 430 922.3 kg y la tensión nominal
//    −95 767.71 kg. Con c = 20 cm en θ = 90°: P = 142 682.98 kg, Mx = 2 648 523.53 kg-cm y
//    FR = 0.659521 (transición).
// ============================================================================

internal static partial class Programa
{
    private const double GraficosDb6 = 1.905;
    private const double GraficosCara = 5.905;

    /// <summary>La 40 × 40 con 8#6, con las barras desde la esquina como las da la App.</summary>
    private static SeccionArmada GraficosColumna4040()
    {
        const double a = GraficosCara, m = 20, z = 40 - GraficosCara;
        var barras = new[] { (a, a), (m, a), (z, a), (z, m), (z, z), (m, z), (a, z), (a, m) }
            .Select(p => new BarraDada(p.Item1, p.Item2, GraficosDb6));
        return SeccionesDelDiagrama.Rectangular(40, 40, barras, 250, 4200);
    }

    /// <summary>
    /// La 40 × 60 con 10#6 como la da la App: tres por lecho (de esquina, paño a paño) y dos laterales
    /// por costado en el hueco de 60 − 2·5.905 = 48.19 cm, a 48.19/3 = 16.0633 cm: y = 21.9683 y 38.0317.
    /// </summary>
    private static List<BarraDada> GraficosBarras4060()
    {
        const double a = GraficosCara;
        var lista = new List<BarraDada>
        {
            new(a, a, GraficosDb6), new(20, a, GraficosDb6), new(40 - a, a, GraficosDb6),
            new(a, 60 - a, GraficosDb6), new(20, 60 - a, GraficosDb6), new(40 - a, 60 - a, GraficosDb6)
        };

        foreach (var y in new[] { a + (48.19 / 3), a + (2 * 48.19 / 3) })
        {
            lista.Add(new BarraDada(a, y, GraficosDb6));
            lista.Add(new BarraDada(40 - a, y, GraficosDb6));
        }

        return lista;
    }

    private static DemandaDeInteraccion GraficosT(string nombre, double pTon, double mxTm, double myTm) =>
        new(nombre, UnidadesMks.TonAKg(pTon), UnidadesMks.TonMetroAKgCm(mxTm), UnidadesMks.TonMetroAKgCm(myTm));

    [Seccion(90, "Diagrama de interacción 3D")]
    private static void GraficosDiagrama3D()
    {
        var s = GraficosColumna4040();
        var prMax = s.Superficie(36).PRMaxima;

        // Tres demandas: axial a la mitad de PR,máx, axial a 1.3 PR,máx y 0.8 de un punto de diseño. El
        // PR,máx de la superficie es 246 325.6 kg (ver el resumen, abajo).
        //   AXIAL:  Pu = 246 325.6/2 = 123 162.8 kg → D/C = Pu/PR,máx = 0.50 (sin momento el rayo sale por el tope).
        //   EXCESO: Pu = 1.3·PR,máx → D/C = 1.30.
        //   DENTRO: 0.8·FR·(P, Mx) del estado c = 20 cm en θ = 90° (sobre el meridiano de 90°) → D/C = 0.80.
        var e = s.Estado(Math.PI / 2, 20);
        var fr = s.FactorDeResistencia(e);
        var demandas = new[]
        {
            new DemandaDeInteraccion("AXIAL", 0.5 * prMax, 0, 0),
            new DemandaDeInteraccion("EXCESO", 1.3 * prMax, 0, 0),
            new DemandaDeInteraccion("DENTRO", 0.8 * fr * e.P, 0.8 * fr * e.Mx, 0)
        };
        var d = new DiagramaDeInteraccion3D(s, demandas, titulo: "40 × 40 · 8#6");

        GraficosMalla(d, s);
        GraficosDemandas(d, s);
        GraficosVista(d);
        GraficosPintor(d);
        GraficosSvg(d);
        GraficosContorno(d);
        GraficosSecciones(s);
        GraficosTexto();
        GraficosModelo();
    }

    /// <summary>La malla: meridianos, puntos por meridiano, los extremos y la simetría.</summary>
    private static void GraficosMalla(DiagramaDeInteraccion3D d, SeccionArmada s)
    {
        Igual("la malla tiene los 36 meridianos pedidos", d.Malla.Count, 36);
        Check("y 32 puntos en todos", d.Malla.All(f => f.Count == 32), string.Join(",", d.Malla.Select(f => f.Count).Distinct()));
        var otra = new DiagramaDeInteraccion3D(s, Array.Empty<DemandaDeInteraccion>(), meridianos: 24, puntosPorMeridiano: 20);
        Check("con 24 meridianos y 20 puntos: 24 filas de 20", otra.Malla.Count == 24 && otra.Malla.All(f => f.Count == 20));

        // El primer punto de cada meridiano de diseño es la compresión pura bajada al tope de 5.3.2
        // (PR,máx = 246 403.1 kg, con la tolerancia de la interpolación de la superficie) y el último la
        // tensión pura de diseño, 0.9·(−4 200·22.80184) = −86 190.94 kg.
        CasiRel("el primer punto de los meridianos: PR,máx = 246 403.1 kg", d.Malla.Max(f => f[0].P), 246_403.06, 1e-3);
        Check("en todos los meridianos el primero es PR,máx de la superficie", d.Malla.All(f => f[0].P == d.Superficie.PRMaxima));
        CasiRel("el último: PR de tensión = −86 190.94 kg", d.Malla[0][^1].P, -86_190.94, 1e-6);
        Check("en todos los meridianos el último es PR de tensión", d.Malla.All(f => Math.Abs(f[^1].P - d.Superficie.PRTension) <= 1e-6));

        // La 40 × 40 con 8#6 es simétrica respecto de x, de y y de la diagonal. El meridiano θ (cada 10°)
        // y el −θ son reflejos en y: misma P y My, Mx opuesto (k ↔ 36 − k). El cambio x ↔ y lleva θ a
        // 90° − θ y cambia Mx por My (k ↔ 9 − k).
        var tol = 1e-6 * d.MomentoMaximo;
        var reflejoY = true;
        var diagonal = true;

        for (var k = 0; k < 36; k++)
        {
            var r = d.Malla[(36 - k) % 36];
            var q = d.Malla[(9 - k + 36) % 36];

            for (var j = 0; j < 32; j++)
            {
                var p = d.Malla[k][j];
                reflejoY &= Math.Abs(p.P - r[j].P) <= 1e-6 * d.CargaMaxima && Math.Abs(p.My - r[j].My) <= tol && Math.Abs(p.Mx + r[j].Mx) <= tol;
                diagonal &= Math.Abs(p.P - q[j].P) <= 1e-6 * d.CargaMaxima && Math.Abs(p.Mx - q[j].My) <= tol && Math.Abs(p.My - q[j].Mx) <= tol;
            }
        }

        Check("los meridianos θ y −θ de la columna simétrica salen reflejados (Mx opuesto)", reflejoY);
        Check("y los θ y 90° − θ, con Mx y My cambiados (simetría en la diagonal)", diagonal);
        Casi("el meridiano de θ = 0° (comprime +x) solo tiene My", d.Malla[0].Max(p => Math.Abs(p.Mx)), 0, tol);

        // El tope plano de 5.3.2 es un anillo de la malla: los primeros puntos están todos en PR,máx.
        Check("el segundo punto de cada meridiano también está en el tope plano", d.Malla.All(f => f[1].P == d.Superficie.PRMaxima));

        // La nominal arranca en P0 = 430 922.3 kg y termina en −fy·Ast = −95 767.71 kg (sin tope ni FR).
        var nominal = new DiagramaDeInteraccion3D(s, Array.Empty<DemandaDeInteraccion>(), TipoDeResistencia.Nominal);
        CasiRel("la malla nominal arranca en P0 = 430 922.3 kg", nominal.Malla[5][0].P, 430_922.323, 1e-8);
        CasiRel("y termina en −fy·Ast = −95 767.71 kg", nominal.Malla[5][^1].P, -95_767.714, 1e-8);

        // La escala de la escena: el mayor |M| de la malla y la mayor |P| (aquí PR,máx, sin demandas mayores... salvo EXCESO).
        CasiRel("CargaMaxima es la de EXCESO, 1.3·PR,máx", d.CargaMaxima, 1.3 * d.Superficie.PRMaxima, 1e-12);
        Check("MomentoMaximo es el mayor |Mx| o |My| de la malla (las demandas son menores)",
            Math.Abs(d.MomentoMaximo - d.Malla.SelectMany(f => f).Max(p => Math.Max(Math.Abs(p.Mx), Math.Abs(p.My)))) <= 1e-9);
    }

    /// <summary>Las demandas: D/C, color, contorno a su Pu, la gobernante, la etiqueta y el resumen.</summary>
    private static void GraficosDemandas(DiagramaDeInteraccion3D d, SeccionArmada s)
    {
        var axial = d.Demandas[0];
        var exceso = d.Demandas[1];
        var dentro = d.Demandas[2];
        Casi("una axial a la mitad de PR,máx da D/C = 0.5", axial.Relacion, 0.5, 1e-12);
        Casi("una axial a 1.3·PR,máx da D/C = 1.3", exceso.Relacion, 1.3, 1e-12);
        CasiRel("0.8 del punto de diseño de c = 20 cm da D/C = 0.8", dentro.Relacion, 0.8, 2e-3);
        Check("la de dentro cumple y la de fuera no", axial.Cumple && dentro.Cumple && !exceso.Cumple);
        Igual("gobierna la de fuera", d.Gobernante?.Demanda.Nombre, "EXCESO");
        Igual("y su índice es el 1", d.IndiceDelGobernante, 1);

        // El contorno a la Pu: un punto por meridiano dentro del intervalo y nada fuera de él.
        Igual("el contorno a la Pu de AXIAL tiene un punto por meridiano", axial.Contorno.Count, 36);
        Igual("el de EXCESO (Pu > PR,máx) está vacío", exceso.Contorno.Count, 0);
        Igual("y uno con más tensión que PR de tensión, también", d.Superficie.Contorno(-90_000).Count, 0);
        Igual("en PR,máx exacto todavía hay contorno (el tope)", d.Superficie.Contorno(d.Superficie.PRMaxima).Count, 36);

        // La etiqueta: 123 162.8 kg = 123.2 t; los momentos en t·m con el menos tipográfico.
        Igual("la etiqueta de AXIAL", axial.Etiqueta, "AXIAL · Pu = 123.2 t · Mx = 0.00 t·m · My = 0.00 t·m · D/C 0.50");
        var conSigno = new DiagramaDeInteraccion3D(s, new[] { GraficosT("COMB1", 123.4, 5.6, -7.8) }).Demandas[0];
        Check("la etiqueta con signos: «COMB1 · Pu = 123.4 t · Mx = 5.60 t·m · My = −7.80 t·m · D/C …»",
            conSigno.Etiqueta.StartsWith("COMB1 · Pu = 123.4 t · Mx = 5.60 t·m · My = \u22127.80 t·m · D/C ", StringComparison.Ordinal), conSigno.Etiqueta);

        // El resumen: Ag = 1 600 cm², Ast = 22.80 cm², ρ = 22.80184/1 600 = 1.43 %; PR de tensión = −86.2 t y
        // PR,máx el de la superficie: interpola en línea recta entre las muestras de cada meridiano (la cuerda
        // queda adentro de la curva) y da 246 325.6 kg, 0.03 % menos que los 246 403.1 exactos (Columnas.cs
        // acepta 1e-3): 246.3 t. Tres demandas y una que no cumple.
        var resumen = string.Join(" | ", d.Resumen);
        Check("el resumen dice la sección", resumen.Contains("Ag = 1600 cm² · Ast = 22.80 cm² · ρ = 1.43 %", StringComparison.Ordinal), resumen);
        Check("los materiales", resumen.Contains("f'c = 250 kg/cm² · fy = 4200 kg/cm²", StringComparison.Ordinal), resumen);
        CasiRel("el PR,máx de la superficie, 0.03 % abajo del exacto", d.Superficie.PRMaxima, 246_403.1, 4e-4);
        Check("PR máx y PR de tensión", resumen.Contains("PR máx = 246.3 t · PR de tensión = \u221286.2 t", StringComparison.Ordinal), resumen);
        Check("cuántas demandas y cuántas no cumplen", resumen.Contains("3 demandas · 1 no cumple", StringComparison.Ordinal), resumen);
        Check("y la que gobierna", d.Resumen[^1] == "Gobierna: " + exceso.Etiqueta, d.Resumen[^1]);

        // Otras demandas con la misma superficie: no se vuelve a calcular.
        var otra = d.ConDemandas(new[] { new DemandaDeInteraccion("SOLA", 50_000, 0, 0) });
        Check("ConDemandas reusa la superficie y la malla", ReferenceEquals(otra.Superficie, d.Superficie) && ReferenceEquals(otra.Malla, d.Malla));
        Check("con las demandas nuevas", otra.Demandas.Count == 1 && otra.Gobernante?.Demanda.Nombre == "SOLA" && otra.Demandas[0].Cumple);
        var vacio = d.ConDemandas(Array.Empty<DemandaDeInteraccion>());
        Check("sin demandas no hay gobernante", vacio.Gobernante is null && vacio.IndiceDelGobernante is null && vacio.Resumen[^1] == "Sin demandas");

        // Las D/C de una hoja de cálculo (la vista de la hoja de CadLink las toma de su tabla): AXIAL
        // con 0.70 en vez de 0.50, EXCESO sin la suya (se queda con 1.30 del motor) y DENTRO con 1.05,
        // que ya no cumple. Gobierna EXCESO (1.30 > 1.05) y no cumplen dos de tres.
        var conHoja = d.ConRelaciones(new double?[] { 0.7, null, 1.05 });
        Check("ConRelaciones reusa la superficie, la malla y el contorno de cada demanda",
            ReferenceEquals(conHoja.Superficie, d.Superficie) && ReferenceEquals(conHoja.Malla, d.Malla)
            && conHoja.Demandas.Zip(d.Demandas).All(z => ReferenceEquals(z.First.Contorno, z.Second.Contorno) && z.First.Demanda == z.Second.Demanda));
        Casi("la D/C de la hoja reemplaza a la del motor (AXIAL: 0.50 → 0.70)", conHoja.Demandas[0].Relacion, 0.7, 0);
        Casi("sin la de la hoja (null) se queda la del motor (EXCESO: 1.30)", conHoja.Demandas[1].Relacion, 1.3, 1e-12);
        Check("con 1.05 de la hoja, DENTRO ya no cumple (el motor daba 0.80)", !conHoja.Demandas[2].Cumple && d.Demandas[2].Cumple);
        Igual("gobierna la de mayor D/C con las de la hoja (EXCESO 1.30 > DENTRO 1.05)", conHoja.Gobernante?.Demanda.Nombre, "EXCESO");
        Check("el resumen cuenta con ellas: «3 demandas · 2 no cumplen»", string.Join(" | ", conHoja.Resumen).Contains("3 demandas · 2 no cumplen", StringComparison.Ordinal),
            string.Join(" | ", conHoja.Resumen));
        Check("el diagrama de origen no cambia", d.Demandas[0].Relacion == 0.5 && d.Demandas[2].Cumple && d.Resumen.Contains("3 demandas · 1 no cumple"));

        // Una lista más corta que las demandas: las que faltan, con la del motor.
        var gobiernaHoja = d.ConRelaciones(new double?[] { 2.0 });
        Igual("con una sola D/C de la hoja (AXIAL 2.00), las demás con la del motor y AXIAL gobierna", gobiernaHoja.IndiceDelGobernante, 0);
        Check("su etiqueta y la gobernante del resumen dicen la de la hoja: «… D/C 2.00»",
            gobiernaHoja.Gobernante!.Etiqueta.EndsWith("D/C 2.00", StringComparison.Ordinal) && gobiernaHoja.Resumen[^1] == "Gobierna: " + gobiernaHoja.Gobernante.Etiqueta,
            gobiernaHoja.Resumen[^1]);
        Check("una D/C infinita de la hoja se acepta y no cumple («D/C ∞»)",
            d.ConRelaciones(new double?[] { double.PositiveInfinity }).Demandas[0] is { Cumple: false } inf && inf.Etiqueta.EndsWith("D/C ∞", StringComparison.Ordinal));

        // Lo que no es una D/C se rechaza (la hoja de CadLink lo avisa antes de llegar aquí).
        static bool Rechaza(Action a)
        {
            try
            {
                a();
                return false;
            }
            catch (ArgumentException)
            {
                return true;
            }
        }

        Check("ConRelaciones rechaza más relaciones que demandas, NaN y negativas",
            Rechaza(() => d.ConRelaciones(new double?[] { 1, 1, 1, 1 })) && Rechaza(() => d.ConRelaciones(new double?[] { double.NaN }))
            && Rechaza(() => d.ConRelaciones(new double?[] { 0.5, -0.1 })));
        var vista = new VistaDelDiagrama3D().Dibujar(conHoja, 600, 450);
        Igual("en la vista 3D el punto de DENTRO va rojo con la D/C de la hoja: dos rojos y uno verde",
            vista.Primitivas.OfType<Circulo>().Count(c => c.Capa == "demandas" && c.Relleno.Hex == "#DC2626"), 2);
    }

    /// <summary>La vista 3D: proyección, giro, zoom, desplazamiento, encuadre, colores y DemandaEn.</summary>
    private static void GraficosVista(DiagramaDeInteraccion3D d)
    {
        const double w = 600, h = 450;
        var v = new VistaDelDiagrama3D();
        Check("la vista arranca en azimut −45°, elevación 26° y zoom 1", v.Azimut == -45 && v.Elevacion == 26 && v.Zoom == 1);

        // Con azimut 0 y elevación 0 la cámara está sobre +x mirando a −x: el eje P sale vertical hacia
        // arriba, My a la derecha y Mx de frente (en un punto).
        v.Azimut = 0;
        v.Elevacion = 0;
        var o = v.Proyectar(d, w, h, 0, 0, 0);
        var p = v.Proyectar(d, w, h, d.CargaMaxima, 0, 0);
        var my = v.Proyectar(d, w, h, 0, 0, d.MomentoMaximo);
        var mx = v.Proyectar(d, w, h, 0, d.MomentoMaximo, 0);
        Check("azimut 0 y elevación 0: el eje P sale vertical hacia arriba", Math.Abs(p.Pantalla.X - o.Pantalla.X) < 1e-9 && p.Pantalla.Y < o.Pantalla.Y - 100,
            $"{o.Pantalla} → {p.Pantalla}");
        Check("My hacia la derecha", my.Pantalla.X > o.Pantalla.X + 100 && Math.Abs(my.Pantalla.Y - o.Pantalla.Y) < 1e-9);
        Check("y Mx de frente: en el mismo punto que el origen y más cerca del ojo",
            Math.Abs(mx.Pantalla.X - o.Pantalla.X) < 1e-9 && Math.Abs(mx.Pantalla.Y - o.Pantalla.Y) < 1e-9 && mx.Profundidad < o.Profundidad);

        // Con elevación 89° se ve desde arriba: el eje P (1.4 de largo en la escena) se ve de 1.4·cos 89°
        // = 0.0244 contra 1 de un momento horizontal a lo ancho de la pantalla. Con azimut −45° la derecha
        // de la pantalla es (sen 45°, cos 45°, 0): Mx = My = 0.7071·Mmáx.
        v.Azimut = -45;
        v.Elevacion = 89;
        var o89 = v.Proyectar(d, w, h, 0, 0, 0).Pantalla;
        var p89 = v.Proyectar(d, w, h, d.CargaMaxima, 0, 0).Pantalla;
        var m89 = v.Proyectar(d, w, h, 0, d.MomentoMaximo * Math.Sqrt(0.5), d.MomentoMaximo * Math.Sqrt(0.5)).Pantalla;
        var razon = GraficosDistancia(o89, p89) / GraficosDistancia(o89, m89);
        Casi("con elevación 89° se ve desde arriba: P se ve 1.4·cos 89° = 0.0244 de un momento a lo ancho", razon, 1.4 * Math.Cos(89 * Math.PI / 180), 1e-9);
        Check("y ese momento queda a lo ancho de la pantalla, a la altura del origen", Math.Abs(m89.Y - o89.Y) < 1e-9 && m89.X > o89.X);
        v.Elevacion = 120;
        Igual("la elevación no pasa de 89°", v.Elevacion, 89.0);

        // Girar: 0.4° por píxel, arrastrar a la derecha baja el azimut y hacia abajo sube la elevación.
        v.Restablecer();
        v.Girar(10, 5);
        Check("Girar(10, 5): azimut −45 − 4 = −49 y elevación 26 + 2 = 28", Math.Abs(v.Azimut + 49) < 1e-12 && Math.Abs(v.Elevacion - 28) < 1e-12);
        v.Restablecer();
        var antes = v.Dibujar(d, w, h, 2);
        v.Girar(900, 0);
        Casi("girar 900 px = 360° deja el azimut en −45°", v.Azimut, -45, 1e-9);
        Check("y la vista igual", GraficosIguales(antes, v.Dibujar(d, w, h, 2), 1e-9));

        // El encuadre: todo dentro del lienzo, desde varias direcciones (los textos con su caja aproximada).
        var dentro = true;
        var detalle = string.Empty;

        foreach (var (az, el) in new[] { (-45.0, 26.0), (0, 0), (90, 60), (-170, -80), (135, 89), (30, -30) })
        {
            v.Restablecer();
            v.Azimut = az;
            v.Elevacion = el;

            foreach (var q in GraficosPuntos(v.Dibujar(d, w, h, 0)))
            {
                if (q.X < 0 || q.X > w || q.Y < 0 || q.Y > h)
                {
                    dentro = false;
                    detalle = $"az {az}, el {el}: {q}";
                }
            }
        }

        Check("el encuadre deja todo dentro del lienzo en cualquier giro", dentro, detalle);

        // La rueda: el punto bajo el cursor se queda bajo el cursor (DENTRO y el origen), con el zoom entre 0.3 y 8.
        v.Restablecer();
        var cursor = v.Proyectar(d, w, h, d.Demandas[2].Demanda.Pu, d.Demandas[2].Demanda.Mux, 0).Pantalla;
        var origen = v.Proyectar(d, w, h, 0, 0, 0).Pantalla;
        v.Acercar(1.5, cursor, w, h);
        var despues = v.Proyectar(d, w, h, d.Demandas[2].Demanda.Pu, d.Demandas[2].Demanda.Mux, 0).Pantalla;
        Check("Acercar deja fijo el punto bajo el cursor", GraficosDistancia(cursor, despues) < 1e-9, $"{cursor} → {despues}");
        Casi("y el zoom pasa a 1.5", v.Zoom, 1.5, 1e-12);
        Casi("los demás puntos se alejan del cursor 1.5 veces", GraficosDistancia(cursor, v.Proyectar(d, w, h, 0, 0, 0).Pantalla), 1.5 * GraficosDistancia(cursor, origen), 1e-9);
        v.Acercar(100, origen, w, h);
        Igual("el zoom no pasa de 8", v.Zoom, 8.0);
        v.Acercar(1e-6, origen, w, h);
        Igual("ni baja de 0.3", v.Zoom, 0.3);
        v.Restablecer();
        var o0 = v.Proyectar(d, w, h, 0, 0, 0).Pantalla;
        v.Desplazar(30, -20);
        var o1 = v.Proyectar(d, w, h, 0, 0, 0).Pantalla;
        Check("Desplazar mueve el dibujo lo mismo que el ratón", Math.Abs(o1.X - o0.X - 30) < 1e-9 && Math.Abs(o1.Y - o0.Y + 20) < 1e-9);
        v.Restablecer();
        Check("Restablecer vuelve a la vista inicial", v.Azimut == -45 && v.Elevacion == 26 && v.Zoom == 1 && v.DesplazamientoX == 0 && v.DesplazamientoY == 0);

        // DemandaEn: cada demanda en su punto proyectado; lejos de todas, ninguna.
        var bien = true;

        for (var i = 0; i < d.Demandas.Count; i++)
        {
            var q = d.Demandas[i].Demanda;
            bien &= v.DemandaEn(d, w, h, v.Proyectar(d, w, h, q.Pu, q.Mux, q.Muy).Pantalla) == i;
        }

        Check("DemandaEn encuentra cada demanda en su punto proyectado", bien);
        Check("a 20 px de todas no hay ninguna", v.DemandaEn(d, w, h, new Punto2D(5, 5)) is null);
        var axial = v.Proyectar(d, w, h, d.Demandas[0].Demanda.Pu, 0, 0).Pantalla;
        Igual("a 6 px todavía se encuentra (radio 7)", v.DemandaEn(d, w, h, new Punto2D(axial.X + 6, axial.Y)), 0);
        Check("a 8 px ya no", v.DemandaEn(d, w, h, new Punto2D(axial.X + 8, axial.Y)) is null);

        // Los colores del original.
        var escena = v.Dibujar(d, w, h, 2);
        var circulos = escena.Primitivas.OfType<Circulo>().Where(c => c.Capa == "demandas").ToList();
        Igual("un círculo por demanda", circulos.Count, 3);
        var rojo = circulos.Single(c => c.Profundidad is double z && Math.Abs(z - v.Proyectar(d, w, h, d.Demandas[1].Demanda.Pu, 0, 0).Profundidad) < 1e-12);
        Igual("la que no cumple, roja #DC2626", rojo.Relleno.Hex, "#DC2626");
        Check("las que cumplen, verdes #2E9D4A, todas con borde negro",
            circulos.Count(c => c.Relleno.Hex == "#2E9D4A") == 2 && circulos.All(c => c.Borde.Hex == "#000000" && Math.Abs(c.Radio - 4) < 1e-12));
        var caras = escena.Primitivas.OfType<Poligono>().Where(x => x.Capa == "superficie").ToList();
        Igual("una cara por cuadrilátero: 36·31", caras.Count, 36 * 31);
        Check("las caras con opacidad 0.82 (209/255)", caras.All(c => c.Relleno.A == 209));
        Check("y aristas gris oscuro con opacidad 0.16 (41/255) de 0.6 px", caras.All(c => c.Borde.Hex == "#1F2937" && c.Borde.A == 41 && Math.Abs(c.Grosor - 0.6) < 1e-12));
        Check("los polos dejan triángulos (36 arriba y 36 abajo)", caras.Count(c => c.Puntos.Count == 3) == 72 && caras.Count(c => c.Puntos.Count == 4) == 36 * 29);
        var contorno = escena.Primitivas.OfType<Polilinea>().SingleOrDefault(x => x.Capa == "contorno");
        Check("el contorno resaltado: 36 puntos, cerrado, #111111 de 2.4 px",
            contorno is { Cerrada: true } && contorno.Puntos.Count == 36 && contorno.Color.Hex == "#111111" && Math.Abs(contorno.Grosor - 2.4) < 1e-12);
        Check("y su demanda encima de todo, más grande (6.5 px)",
            escena.Primitivas.OfType<Circulo>().Any(c => c.Capa == "resaltada" && Math.Abs(c.Radio - 6.5) < 1e-12)
            && escena.Primitivas.IndexOf(contorno!) < escena.Primitivas.FindIndex(x => x.Capa == "resaltada"));
        Check("sin demanda resaltada no hay contorno", v.Dibujar(d, w, h).Primitivas.All(x => x.Capa != "contorno" && x.Capa != "resaltada"));
        var rotulos = escena.Primitivas.OfType<Texto>().Where(x => x.Capa == "rotulos").ToList();
        Igual("los rótulos de los ejes con su color", string.Join(" ", rotulos.Select(x => x.Cadena + x.Color.Hex)), "Mx#DC2626 My#16A34A P#2563EB");
        Igual("tres ejes con su flecha (línea y punta)", escena.Primitivas.Count(x => x.Capa == "ejes"), 6);
        Check("los ejes, el contorno y los rótulos van después de la superficie",
            escena.Primitivas.FindIndex(x => x.Capa == "ejes") > escena.Primitivas.FindLastIndex(x => x.Capa == "superficie"));
        v.Oscuro = true;
        v.Malla = false;
        var oscura = v.Dibujar(d, w, h);
        Check("tema oscuro: fondo #15191E", oscura.Fondo.Hex == "#15191E");
        Check("sin malla: las caras sin arista", oscura.Primitivas.OfType<Poligono>().Where(x => x.Capa == "superficie").All(c => !c.Borde.Visible));
    }

    /// <summary>El pintor: las caras y las demandas de la más lejana a la más cercana.</summary>
    private static void GraficosPintor(DiagramaDeInteraccion3D d)
    {
        const double w = 600, h = 450;
        var v = new VistaDelDiagrama3D();
        var escena = v.Dibujar(d, w, h);
        var profundidades = escena.Primitivas.Where(x => x.Profundidad is not null).Select(x => x.Profundidad!.Value).ToList();
        Check("el pintor: caras y demandas de la más lejana a la más cercana",
            profundidades.Zip(profundidades.Skip(1)).All(z => z.First >= z.Second));

        // La misma cuenta por fuera, con Proyectar: la profundidad de cada cara es la media de la de sus
        // vértices distintos (los polos repiten vértice), y ordenadas de mayor a menor son las de la escena.
        var esperadas = new List<double>();
        var n = d.Malla.Count;
        var m = d.Malla[0].Count;

        for (var k = 0; k < n; k++)
        {
            for (var j = 0; j + 1 < m; j++)
            {
                var vertices = new List<PuntoDeMalla>();

                foreach (var q in new[] { d.Malla[k][j], d.Malla[(k + 1) % n][j], d.Malla[(k + 1) % n][j + 1], d.Malla[k][j + 1] })
                {
                    if (vertices.Count == 0 || vertices[^1] != q)
                    {
                        vertices.Add(q);
                    }
                }

                if (vertices.Count > 1 && vertices[0] == vertices[^1])
                {
                    vertices.RemoveAt(vertices.Count - 1);
                }

                esperadas.Add(vertices.Average(q => v.Proyectar(d, w, h, q.P, q.Mx, q.My).Profundidad));
            }
        }

        esperadas.Sort((a, b) => b.CompareTo(a));
        var deLaEscena = escena.Primitivas.Where(x => x.Capa == "superficie").Select(x => x.Profundidad!.Value).ToList();
        Check("las profundidades de las caras son las de sus vértices, en ese orden",
            esperadas.Count == deLaEscena.Count && esperadas.Zip(deLaEscena).All(z => Math.Abs(z.First - z.Second) <= 1e-9));

        // Desde arriba la más lejana es de abajo (azul: menor P) y la más cercana de arriba (roja).
        v.Elevacion = 89;
        var arriba = v.Dibujar(d, w, h).Primitivas.OfType<Poligono>().Where(x => x.Capa == "superficie").ToList();
        Check("desde arriba la primera cara que se pinta es azul (la de menor P)", arriba[0].Relleno.B > 2 * arriba[0].Relleno.R, arriba[0].Relleno.Hex);
        Check("y la última roja (la del tope)", arriba[^1].Relleno.R > 2 * arriba[^1].Relleno.B && arriba[^1].Relleno.G < 0.2 * arriba[^1].Relleno.R, arriba[^1].Relleno.Hex);
        // Lambert: el tope plano tiene la normal +z y la luz viene de (2, −3, 4)/√29: n·l = 4/√29 = 0.7428,
        // y el rojo puro del tope se multiplica por 0.75 + 0.25·0.7428 = 0.9357: 255·0.9357 = 238.6 → 239.
        Igual("el tope plano, sombreado con la luz del original: rojo 239 (0.9357 de 255)", (arriba[^1].Relleno.R, arriba[^1].Relleno.G, arriba[^1].Relleno.B), ((byte)239, (byte)0, (byte)0));

        // El color por la P media: HSL con matiz (1 − t)·240°: t = 0 azul (0, 0, 255), 0.5 verde, 1 rojo.
        Igual("Hsl(240°, 1, 0.5) es azul", Color32.Hsl(240, 1, 0.5).Hex, "#0000FF");
        Igual("Hsl(120°, 1, 0.5) es verde", Color32.Hsl(120, 1, 0.5).Hex, "#00FF00");
        Igual("Hsl(180°, 1, 0.5) es celeste", Color32.Hsl(180, 1, 0.5).Hex, "#00FFFF");
        Igual("Hsl(30°, 1, 0.5) es naranja", Color32.Hsl(30, 1, 0.5).Hex, "#FF8000");
        Igual("Rgb(46, 157, 74) es «#2E9D4A»", Color32.Rgb(46, 157, 74).Hex, "#2E9D4A");
    }

    /// <summary>El SVG: XML válido, un elemento por primitiva y los textos escapados.</summary>
    private static void GraficosSvg(DiagramaDeInteraccion3D d)
    {
        var v = new VistaDelDiagrama3D();

        foreach (var (nombre, escena) in new[] { ("de la vista 3D", v.Dibujar(d, 600, 450, 2)), ("del contorno", ContornoDelDiagrama.Dibujar(d, 0, 420, 520)) })
        {
            var xml = new XmlDocument();
            string? error = null;

            try
            {
                xml.LoadXml(SvgDeEscena.Escribir(escena));
            }
            catch (XmlException ex)
            {
                error = ex.Message;
            }

            Check($"el SVG {nombre} es XML válido", error is null, error ?? string.Empty);
            var grupo = xml.DocumentElement?.ChildNodes.OfType<XmlElement>().FirstOrDefault(x => x.GetAttribute("id") == "primitivas");
            Igual($"con un elemento por primitiva ({escena.Primitivas.Count})", grupo?.ChildNodes.OfType<XmlElement>().Count(), escena.Primitivas.Count);
        }

        var prueba = new Escena2D(100, 50);
        prueba.Primitivas.Add(new Texto(new Punto2D(10, 10), "A<B & \"C\" · ϕPn", Color32.Rgb(0, 0, 0), 12));
        prueba.Primitivas.Add(new Linea(new Punto2D(0, 0), new Punto2D(10, 10), Color32.Rgb(255, 0, 0).ConOpacidad(0.5), 1, true));
        var doc = new XmlDocument();
        doc.LoadXml(SvgDeEscena.Escribir(prueba));
        Igual("los textos van escapados y se leen igual", doc.GetElementsByTagName("text")[0]?.InnerText, "A<B & \"C\" · ϕPn");
        var linea = (XmlElement)doc.GetElementsByTagName("line")[0]!;
        Check("la opacidad va aparte y la punteada con su trazo", linea.GetAttribute("stroke") == "#FF0000" && linea.GetAttribute("stroke-opacity") == "0.502"
                                                               && linea.GetAttribute("stroke-dasharray") == "4 3");

        // El texto: Posicion es la orilla de arriba de su caja; la línea base va 1.079 em más abajo (Segoe UI).
        var texto = (XmlElement)doc.GetElementsByTagName("text")[0]!;
        Igual("la línea base de un texto anclado arriba: 10 + 1.079·12 = 22.95", texto.GetAttribute("y"), "22.95");
    }

    /// <summary>El contorno a la Pu de una demanda: título, escala común, el punto y lo que pasa fuera de la superficie.</summary>
    private static void GraficosContorno(DiagramaDeInteraccion3D d)
    {
        // El cuadro de 420 × 520: lado = mín(420 − 76, 520 − 26 − 34) = 344, centrado en y = (26 + 520 − 34)/2 = 256
        // y en x = 420/2 + 6 = 216: Mx = My = 0 cae en (216, 256).
        var axial = ContornoDelDiagrama.Dibujar(d, 0, 420, 520);
        var titulo = axial.Primitivas.OfType<Texto>().Single(x => x.Capa == "titulo");
        Igual("el título del contorno", titulo.Cadena, "P-MX-MY · Pu = 123.2 t · D/C 0.50");
        var punto = axial.Primitivas.OfType<Circulo>().Single(x => x.Capa == "demanda");
        Check("la demanda axial cae en el centro del cuadro (216, 256)", Math.Abs(punto.Centro.X - 216) < 1e-9 && Math.Abs(punto.Centro.Y - 256) < 1e-9, punto.Centro.ToString());
        Igual("verde porque cumple", punto.Relleno.Hex, "#2E9D4A");
        var marco = axial.Primitivas.OfType<Poligono>().Single(x => x.Capa == "marco");
        Check("el marco es el cuadrado de 344 px", Math.Abs(marco.Puntos[1].X - marco.Puntos[0].X - 344) < 1e-9 && Math.Abs(marco.Puntos[2].Y - marco.Puntos[1].Y - 344) < 1e-9);
        Igual("el contorno con un punto por meridiano", axial.Primitivas.OfType<Poligono>().Single(x => x.Capa == "contorno").Puntos.Count, 36);

        // La misma escala para todas las demandas: el marco y las marcas no cambian.
        var otra = ContornoDelDiagrama.Dibujar(d, 2, 420, 520);
        var marco2 = otra.Primitivas.OfType<Poligono>().Single(x => x.Capa == "marco");
        var numeros = string.Join(" ", axial.Primitivas.OfType<Texto>().Where(x => x.Capa == "numeros").Select(x => x.Cadena + "@" + x.Posicion));
        var numeros2 = string.Join(" ", otra.Primitivas.OfType<Texto>().Where(x => x.Capa == "numeros").Select(x => x.Cadena + "@" + x.Posicion));
        Check("la escala es la misma para todas las demandas (el marco y los números no cambian)", marco.Puntos.SequenceEqual(marco2.Puntos) && numeros == numeros2);
        var dentro = otra.Primitivas.OfType<Circulo>().Single(x => x.Capa == "demanda");
        Check("la demanda con Mx > 0 y My = 0 va a la derecha, sobre el eje", dentro.Centro.X > 216 + 20 && Math.Abs(dentro.Centro.Y - 256) < 1e-9);

        // Fuera de la superficie (Pu = 1.3 PR,máx): no hay contorno y lo dice.
        var fuera = ContornoDelDiagrama.Dibujar(d, 1, 420, 520);
        Check("con la Pu fuera de la superficie no hay contorno", fuera.Primitivas.All(x => x.Capa != "contorno"));
        Check("y el cuadro lo dice", fuera.Primitivas.OfType<Texto>().Any(x => x.Capa == "aviso" && x.Cadena.Contains("queda fuera de la superficie", StringComparison.Ordinal)));
        Igual("en rojo", fuera.Primitivas.OfType<Circulo>().Single(x => x.Capa == "demanda").Relleno.Hex, "#DC2626");
        Check("sin esa demanda: «Sin demandas.»", ContornoDelDiagrama.Dibujar(d, 7, 420, 520).Primitivas.OfType<Texto>().Single().Cadena == "Sin demandas.");
        Check("todo dentro del lienzo", GraficosPuntos(axial).All(q => q.X >= 0 && q.X <= 420 && q.Y >= 0 && q.Y <= 520));
        Check("tema oscuro: fondo #15191E", ContornoDelDiagrama.Dibujar(d, 0, 420, 520, oscuro: true).Fondo.Hex == "#15191E");
    }

    /// <summary>Las secciones desde los datos de las tablas de CadLink y de un muro de concreto armado.</summary>
    private static void GraficosSecciones(SeccionArmada s4040)
    {
        // La 40 × 60 con 10#6 desde la esquina: centrada en el origen, con las barras simétricas.
        var s = SeccionesDelDiagrama.Rectangular(40, 60, GraficosBarras4060(), 250, 4200);
        Casi("40 × 60: Ag = 2 400 cm²", s.Ag, 2400, 1e-9);
        CasiRel("Ast = 10·2.850230 = 28.50230 cm² (la suma de las barras)", s.Ast, 28.50230, 1e-6);
        Check("los momentos se toman en el centro (el centroide)", Math.Abs(s.Referencia.X) < 1e-12 && Math.Abs(s.Referencia.Y) < 1e-12);
        Casi("la barra de la esquina (5.905, 5.905) queda en (−14.095, −24.095)", s.Barras.Min(b => b.X + b.Y), -14.095 - 24.095, 1e-9);
        Check("barras simétricas → sección simétrica (no aplica 3.8.2.3)", !s.Asimetrica);

        // La 40 × 40 desde la esquina es la de ArmadosDeColumna (Columnas.cs): las mismas resistencias.
        var fabrica = ArmadosDeColumna.Rectangular(40, 40, CatalogoVarillas.Numero(6), 1, null, 1, null, new MaterialConcreto(250), new MaterialAcero()).Seccion;
        CasiRel("la 40 × 40 desde la esquina tiene la P0 de la de fábrica (430 922.3 kg)", s4040.P0, fabrica.P0, 1e-12);
        CasiRel("y el mismo estado con c = 20 cm en θ = 45°", s4040.Estado(Math.PI / 4, 20).Mx, fabrica.Estado(Math.PI / 4, 20).Mx, 1e-9);

        // Circular de 50 cm con 8#6 a 25 − 5.905 = 19.095 del centro, con zunchos: Ag = π·25² = 1 963.495 cm².
        var barras = Enumerable.Range(0, 8).Select(k => new BarraDada(19.095 * Math.Cos(k * Math.PI / 4), 19.095 * Math.Sin(k * Math.PI / 4), GraficosDb6));
        var c = SeccionesDelDiagrama.Circular(50, barras, 250, 4200, zunchos: true);
        CasiRel("circular: Ag = π·25² = 1 963.495 cm²", c.Ag, 1963.495, 1e-6);
        CasiRel("Ast = 8·2.850230 = 22.80184 cm²", c.Ast, 22.80184, 1e-6);
        Check("con zunchos el FR de compresión es 0.75 (tabla 3.8.2.2)", c.Zunchos && Math.Abs(c.FRCompresion - 0.75) < 1e-12 && c.Forma.EsCircular);

        // L de 60 × 60 con brazos de 20 (la forma especial de Columnas.cs): Ag = 2 000, centroide (22, 22).
        var contorno = new[] { new PuntoXY(0, 0), new PuntoXY(60, 0), new PuntoXY(60, 20), new PuntoXY(20, 20), new PuntoXY(20, 60), new PuntoXY(0, 60) };
        var l = SeccionesDelDiagrama.Poligonal(contorno, new[] { (5.0, 5.0), (30, 5), (55, 5), (55, 15), (15, 15), (5, 30), (5, 55), (15, 55) }
            .Select(p => new BarraDada(p.Item1, p.Item2, GraficosDb6)), 250, 4200);
        Check("la L: Ag = 2 000 cm², momentos en el centroide (22, 22) y asimétrica",
            Math.Abs(l.Ag - 2000) < 1e-9 && Math.Abs(l.Referencia.X - 22) < 1e-9 && Math.Abs(l.Referencia.Y - 22) < 1e-9 && l.Asimetrica);

        // El muro rectangular de 300 × 20 con #4@20 en dos capas, sin bordes: un solo paño con las dos
        // orillas libres; las verticales a 3 + 1.27 + 0.635 = 4.905 de la orilla, de −145.095 a 145.095
        // (290.19 cm): ⌈290.19/20⌉ = 15 tramos de 19.346, 16 posiciones, en y = ±(10 − 4.905) = ±5.095.
        // 32 barras: Ast = 32·1.266769 = 40.5366 cm².
        var datos = new DatosDeMuroDeConcreto { Largo = 300, Espesor = 20, VarillaVertical = 4, SeparacionVertical = 20, Capas = 2 };
        var muro = SeccionesDelDiagrama.Muro(datos);
        var n4 = CatalogoVarillas.Numero(4);
        var deFabrica = SeccionesDeMuro.Rectangular(300, 20, new MallaDePano(n4, 20, n4, 20, 2), new MaterialConcreto(250), new MaterialAcero(), null, 3).Armada;
        Igual("el muro 300 × 20 con #4@20 en dos capas: 32 barras", muro.Barras.Count, 32);
        Check("las mismas barras que da SeccionesDeMuro",
            muro.Barras.Zip(deFabrica.Barras).All(z => Math.Abs(z.First.X - z.Second.X) < 1e-12 && Math.Abs(z.First.Y - z.Second.Y) < 1e-12 && Math.Abs(z.First.Area - z.Second.Area) < 1e-12));
        CasiRel("Ast = 32·1.266769 = 40.5366 cm²", muro.Ast, 40.53661, 1e-6);
        var xs = muro.Barras.Select(b => b.X).Distinct().OrderBy(x => x).ToList();
        Check("de −145.095 a 145.095 cada 19.346 cm, en y = ±5.095",
            xs.Count == 16 && Math.Abs(xs[0] + 145.095) < 1e-9 && Math.Abs(xs[1] - xs[0] - 19.346) < 1e-9 && muro.Barras.All(b => Math.Abs(Math.Abs(b.Y) - 5.095) < 1e-9));

        // Con elementos de borde: 40 cm con 3 × 2 posiciones de #6 = 6 barras cada uno.
        var conBordes = datos with { ConBordes = true };
        Igual("la descripción del muro de concreto armado", conBordes.Descripcion, "Muro de concreto armado rectangular 300 × 20 cm · V #4@20, 2 capas · bordes 40 cm con 6 #6");
        var seccion = SeccionesDelDiagrama.SeccionDelMuro(conBordes);
        Check("dos elementos de borde de 6#6", seccion.Bordes.Count == 2 && seccion.Bordes.All(b => b.NumeroDeBarras == 6 && b.VarillaLongitudinal.Octavos == 6));

        // El muro en T: alma 300 × 20 y patín 200 × 20, con bordes en la punta del alma, en las dos puntas
        // del patín y en el encuentro: los mismos que da SeccionesDeMuro.T con esa plantilla.
        var t = conBordes with { Forma = FormaDeMuroDeConcreto.T, LargoPatin = 200 };
        var plantilla = new PlantillaDeBorde(40, CatalogoVarillas.Numero(6), 3, 2) { Separacion = 10 };
        var tFabrica = SeccionesDeMuro.T(300, 20, 200, 20, new MallaDePano(n4, 20, n4, 20, 2), new MallaDePano(n4, 20, n4, 20, 2),
            new MaterialConcreto(250), new MaterialAcero(), plantilla, plantilla, plantilla, 3);
        var tDiagrama = SeccionesDelDiagrama.SeccionDelMuro(t);
        Check("el muro en T: cuatro elementos de borde y las barras de SeccionesDeMuro.T",
            tDiagrama.Bordes.Count == 4 && tDiagrama.Barras.Count == tFabrica.Barras.Count
            && tDiagrama.Barras.Zip(tFabrica.Barras).All(z => Math.Abs(z.First.Barra.X - z.Second.Barra.X) < 1e-12 && Math.Abs(z.First.Barra.Y - z.Second.Barra.Y) < 1e-12));
        Igual("su descripción", t.Descripcion, "Muro de concreto armado en T: alma 300 × 20 cm, patín 200 × 20 cm · V #4@20, 2 capas · bordes 40 cm con 6 #6");
        Check("nunca «placa»: se dice muro de concreto armado",
            new[] { conBordes, t, t with { Forma = FormaDeMuroDeConcreto.L }, t with { Forma = FormaDeMuroDeConcreto.C } }
                .All(x => x.Descripcion.StartsWith("Muro de concreto armado", StringComparison.Ordinal) && !x.Descripcion.Contains("placa", StringComparison.OrdinalIgnoreCase)));
        Check("la L y la C también se arman", SeccionesDelDiagrama.Muro(t with { Forma = FormaDeMuroDeConcreto.L }).Ag > 0
                                               && SeccionesDelDiagrama.Muro(t with { Forma = FormaDeMuroDeConcreto.C }).Ag > 0);
    }

    /// <summary>Las demandas desde un texto pegado: separadores, decimales, encabezado y renglones malos.</summary>
    private static void GraficosTexto()
    {
        var texto = "Combinación\tP (t)\tMx (t·m)\tMy (t·m)\r\n"   // 1: encabezado
                    + "COMB1\t120.5\t5.6\t-7.8\r\n"                // 2: tabuladores
                    + "\r\n"                                       // 3: vacío
                    + "COMB2;80,25;-3,5;2\r\n"                     // 4: punto y coma y coma decimal
                    + "1.1CM + 1.1CV + SX   95,5   12   \u22124,25\n" // 5: espacios, nombre con espacios y menos tipográfico
                    + "MALA\t12\tabc\t3\r\n"                       // 6: no se entiende
                    + "   \r\n"                                    // 7: en blanco
                    + "120 5 -3\r\n"                               // 8: sin nombre
                    + "GRANDE\t1,234.5\t1.234,5\t0\r\n"            // 9: con separador de miles
                    + "TOTAL\r\n";                                 // 10: sin números después de los datos
        var errores = new List<string>();
        var lista = DemandasDelDiagrama.DeTexto(texto, errores);
        Igual("cinco demandas", lista.Count, 5);
        Igual("los nombres (el del renglón sin nombre, por su número)", string.Join(" | ", lista.Select(x => x.Nombre)),
            "COMB1 | COMB2 | 1.1CM + 1.1CV + SX | Renglón 8 | GRANDE");

        // t → kg (×1 000) y t·m → kg-cm (×100 000).
        Check("tabuladores: 120.5 t, 5.6 t·m y −7.8 t·m → 120 500 kg, 560 000 y −780 000 kg-cm",
            GraficosCasiDemanda(lista[0], 120_500, 560_000, -780_000));
        Check("punto y coma y coma decimal: 80.25 t, −3.5 y 2 t·m", GraficosCasiDemanda(lista[1], 80_250, -350_000, 200_000));
        Check("espacios y menos tipográfico: 95.5 t, 12 y −4.25 t·m", GraficosCasiDemanda(lista[2], 95_500, 1_200_000, -425_000));
        Check("sin nombre: 120 t, 5 y −3 t·m", GraficosCasiDemanda(lista[3], 120_000, 500_000, -300_000));
        Check("«1,234.5» y «1.234,5» son 1 234.5", GraficosCasiDemanda(lista[4], 1_234_500, 123_450_000, 0));
        Igual("dos errores", errores.Count, 2);
        Check("el renglón malo con su número", errores.Count > 0 && errores[0].StartsWith("Renglón 6:", StringComparison.Ordinal), string.Join(" / ", errores));
        Check("y el renglón sin números después de los datos", errores.Count > 1 && errores[1].StartsWith("Renglón 10:", StringComparison.Ordinal), string.Join(" / ", errores));

        // De vuelta al texto: en t y t·m, con tabuladores; se lee igual.
        var vuelta = DemandasDelDiagrama.ATexto(lista);
        Igual("ATexto: un renglón por demanda con tabuladores", vuelta.Split("\r\n")[0], "COMB1\t120.5\t5.6\t-7.8");
        var errores2 = new List<string>();
        var otra = DemandasDelDiagrama.DeTexto(vuelta, errores2);
        Check("ATexto y DeTexto ida y vuelta", errores2.Count == 0 && otra.Count == lista.Count
                                               && otra.Zip(lista).All(z => z.First.Nombre == z.Second.Nombre && GraficosCasiDemanda(z.First, z.Second.Pu, z.Second.Mux, z.Second.Muy)));
    }

    /// <summary>Las demandas desde el modelo de ETABS: una columna y un pier armados a mano.</summary>
    private static void GraficosModelo()
    {
        // La columna C3 de N1, de (0, 0, 0) a (0, 0, 300), con dos combinaciones:
        //   COMB1, de un solo valor: abajo P = −120 000, M2 = 150 000, M3 = −100 000; arriba P = −118 000,
        //     M2 = −200 000, M3 = 120 000. Con Pu = −P, Mx = −M2, My = M3 (EnsambleDeColumnas: la Pu es la
        //     de abajo en los dos extremos): abajo (120 000, −150 000, −100 000) y arriba (120 000, 200 000, 120 000).
        //   SISMO, de varios valores: abajo Max (P −80 000, M2 300 000, M3 250 000) y Min (−110 000,
        //     −260 000, −230 000); arriba Max (−78 000, 200 000, 150 000) y Min (−108 000, −180 000, −170 000).
        //     Pu entre 80 000 y 110 000 (G = 95 000, S = 15 000); abajo Mx = −M2 entre −300 000 y 260 000
        //     (G = −20 000, S = 280 000) y My entre −230 000 y 250 000; arriba Mx entre −200 000 y 180 000 y My
        //     entre −170 000 y 150 000. Esquina (P+ Mx+ My+): Pu = 110 000; abajo (260 000, 250 000), arriba
        //     (180 000, 150 000). Esquina (P− Mx− My−): Pu = 80 000; abajo (−300 000, −230 000).
        var columna = new BarraDelModelo
        {
            Nombre = "C3-N1", Etiqueta = "C3", Nivel = "N1", Seccion = new SeccionDeBarra("C40X60", FormaDeSeccion.Rectangular, 40, 60),
            I = new PuntoDelModelo(0, 0, 0), J = new PuntoDelModelo(0, 0, 300)
        };
        columna.Agregar("COMB1", new FuerzaEnEstacion(0, "", -120_000, 0, 0, 0, 150_000, -100_000));
        columna.Agregar("COMB1", new FuerzaEnEstacion(300, "", -118_000, 0, 0, 0, -200_000, 120_000));
        columna.Agregar("SISMO", new FuerzaEnEstacion(0, "Max", -80_000, 0, 0, 0, 300_000, 250_000));
        columna.Agregar("SISMO", new FuerzaEnEstacion(0, "Min", -110_000, 0, 0, 0, -260_000, -230_000));
        columna.Agregar("SISMO", new FuerzaEnEstacion(300, "Max", -78_000, 0, 0, 0, 200_000, 150_000));
        columna.Agregar("SISMO", new FuerzaEnEstacion(300, "Min", -108_000, 0, 0, 0, -180_000, -170_000));
        var avisos = new List<string>();
        var elegidas = new[] { new CombinacionElegida("COMB1"), new CombinacionElegida("SISMO", true, 1.1), new CombinacionElegida("FALTA") };
        var dc = DemandasDelDiagrama.DeColumna(columna, elegidas, avisos);
        Igual("la columna: 2 de COMB1 y 2·8 de las esquinas de SISMO", dc.Count, 18);
        Igual("COMB1 abajo", GraficosRenglon(dc[0]), "C3 (N1) · COMB1 · abajo: 120000 -150000 -100000");
        Igual("COMB1 arriba (con la Pu de abajo)", GraficosRenglon(dc[1]), "C3 (N1) · COMB1 · arriba: 120000 200000 120000");
        Igual("la esquina (P+ Mx+ My+) abajo", GraficosRenglon(dc.Single(x => x.Nombre == "C3 (N1) · SISMO (P+ Mx+ My+) · abajo")),
            "C3 (N1) · SISMO (P+ Mx+ My+) · abajo: 110000 260000 250000");
        Igual("y arriba", GraficosRenglon(dc.Single(x => x.Nombre == "C3 (N1) · SISMO (P+ Mx+ My+) · arriba")), "C3 (N1) · SISMO (P+ Mx+ My+) · arriba: 110000 180000 150000");
        Igual("la esquina (P− Mx− My−) abajo", GraficosRenglon(dc.Single(x => x.Nombre == "C3 (N1) · SISMO (P\u2212 Mx\u2212 My\u2212) · abajo")),
            "C3 (N1) · SISMO (P\u2212 Mx\u2212 My\u2212) · abajo: 80000 -300000 -230000");
        Check("el aviso de la combinación que falta", avisos.Count == 1 && avisos[0].Contains("«FALTA»", StringComparison.Ordinal) && avisos[0].StartsWith("C3 (N1)", StringComparison.Ordinal),
            string.Join(" / ", avisos));

        // En la etiqueta, en t y t·m: 120 000 kg = 120.0 t, −150 000 kg-cm = −1.50 t·m.
        var d = new DiagramaDeInteraccion3D(GraficosColumna4040(), dc);
        Check("la etiqueta en t y t·m", d.Demandas[0].Etiqueta.StartsWith("C3 (N1) · COMB1 · abajo · Pu = 120.0 t · Mx = \u22121.50 t·m · My = \u22121.00 t·m · D/C ", StringComparison.Ordinal),
            d.Demandas[0].Etiqueta);

        // El pier M1 de N1 (muro de concreto armado), con la misma conversión y cada lugar con su P:
        //   COMB1: abajo P = −40 000, M2 = 30 000, M3 = 2 500 000 → (40 000, −30 000, 2 500 000);
        //          arriba P = −30 000, M2 = 20 000, M3 = 600 000 → (30 000, −20 000, 600 000).
        //   SISMO, dos renglones en cada lugar (PierForce no dice cuál es Max): abajo P = −30 000 y −50 000,
        //   M2 = ±60 000, M3 = ±2 800 000 → Pu entre 30 000 y 50 000, Mx = −M2 entre −60 000 y 60 000, My
        //   entre −2 800 000 y 2 800 000. Esquina (P+ Mx+ My+) abajo: (50 000, 60 000, 2 800 000);
        //   (P+ Mx− My+): (50 000, −60 000, 2 800 000). Arriba P = −25 000 y −35 000, M2 = ±40 000,
        //   M3 = ±900 000 → (P+ Mx+ My+) arriba: (35 000, 40 000, 900 000).
        var pier = new PierDelModelo { Nombre = "M1", Nivel = "N1", LongitudInferior = 300, EspesorInferior = 20 };
        pier.Agregar("COMB1", new FuerzaDePier("Top", -30_000, 0, 0, 0, 20_000, 600_000));
        pier.Agregar("COMB1", new FuerzaDePier("Bottom", -40_000, 0, 0, 0, 30_000, 2_500_000));
        pier.Agregar("SISMO", new FuerzaDePier("Top", -25_000, 0, 0, 0, 40_000, 900_000));
        pier.Agregar("SISMO", new FuerzaDePier("Top", -35_000, 0, 0, 0, -40_000, -900_000));
        pier.Agregar("SISMO", new FuerzaDePier("Bottom", -30_000, 0, 0, 0, 60_000, 2_800_000));
        pier.Agregar("SISMO", new FuerzaDePier("Bottom", -50_000, 0, 0, 0, -60_000, -2_800_000));
        pier.Agregar("SOLO ABAJO", new FuerzaDePier("Bottom", -45_000, 0, 0, 0, 0, 1_000_000));
        var avisosMuro = new List<string>();
        var dm = DemandasDelDiagrama.DeMuro(pier, elegidas.Append(new CombinacionElegida("SOLO ABAJO")), avisosMuro);
        Igual("el pier: 2 de COMB1, 2·8 de SISMO y 1 de SOLO ABAJO", dm.Count, 19);
        Igual("COMB1 abajo", GraficosRenglon(dm[0]), "M1 (N1) · COMB1 · abajo: 40000 -30000 2500000");
        Igual("COMB1 arriba, con su propia P", GraficosRenglon(dm[1]), "M1 (N1) · COMB1 · arriba: 30000 -20000 600000");
        Igual("SISMO (P+ Mx+ My+) abajo", GraficosRenglon(dm.Single(x => x.Nombre == "M1 (N1) · SISMO (P+ Mx+ My+) · abajo")), "M1 (N1) · SISMO (P+ Mx+ My+) · abajo: 50000 60000 2800000");
        Igual("SISMO (P+ Mx− My+) abajo", GraficosRenglon(dm.Single(x => x.Nombre == "M1 (N1) · SISMO (P+ Mx\u2212 My+) · abajo")),
            "M1 (N1) · SISMO (P+ Mx\u2212 My+) · abajo: 50000 -60000 2800000");
        Igual("SISMO (P+ Mx+ My+) arriba", GraficosRenglon(dm.Single(x => x.Nombre == "M1 (N1) · SISMO (P+ Mx+ My+) · arriba")), "M1 (N1) · SISMO (P+ Mx+ My+) · arriba: 35000 40000 900000");
        Check("los avisos: la combinación que falta y la fuerza de arriba que falta",
            avisosMuro.Count == 2 && avisosMuro.Any(a => a.Contains("«FALTA»", StringComparison.Ordinal))
            && avisosMuro.Any(a => a.Contains("arriba («Top») de «SOLO ABAJO»", StringComparison.Ordinal)), string.Join(" / ", avisosMuro));

        // El muro de concreto armado del pier, con sus demandas: My es el momento en el plano (a lo largo de x).
        var muro = SeccionesDelDiagrama.Muro(new DatosDeMuroDeConcreto { Largo = 300, Espesor = 20, ConBordes = true });
        var dMuro = new DiagramaDeInteraccion3D(muro, dm);
        Check("en el muro, la misma My cuesta menos que la misma Mx (x es el largo del muro)",
            muro.Superficie(36).RelacionRadial(40_000, 0, 2_500_000) < muro.Superficie(36).RelacionRadial(40_000, 2_500_000, 0));
        Check("y el diagrama del muro se dibuja", new VistaDelDiagrama3D().Dibujar(dMuro, 600, 450, 0).Primitivas.Count > 1000);
    }

    // ------------------------------------------------------------------------------------

    private static string GraficosRenglon(DemandaDeInteraccion x) => $"{x.Nombre}: {x.Pu:0.###} {x.Mux:0.###} {x.Muy:0.###}";

    private static bool GraficosCasiDemanda(DemandaDeInteraccion x, double pu, double mux, double muy) =>
        Math.Abs(x.Pu - pu) <= 1e-6 && Math.Abs(x.Mux - mux) <= 1e-6 && Math.Abs(x.Muy - muy) <= 1e-6;

    private static double GraficosDistancia(Punto2D a, Punto2D b) => Math.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Y - b.Y) * (a.Y - b.Y)));

    /// <summary>Todos los puntos que ocupa una escena: vértices, extremos, círculos con su radio y textos con su caja aproximada.</summary>
    private static IEnumerable<Punto2D> GraficosPuntos(Escena2D e)
    {
        foreach (var p in e.Primitivas)
        {
            switch (p)
            {
                case Poligono g:
                    foreach (var q in g.Puntos) { yield return q; }
                    break;
                case Polilinea q:
                    foreach (var r in q.Puntos) { yield return r; }
                    break;
                case Linea l:
                    yield return l.A;
                    yield return l.B;
                    break;
                case Circulo c:
                    yield return new Punto2D(c.Centro.X - c.Radio, c.Centro.Y - c.Radio);
                    yield return new Punto2D(c.Centro.X + c.Radio, c.Centro.Y + c.Radio);
                    break;
                case Texto t:
                    var (x0, y0, x1, y1) = MedidasDeTexto.Caja(t);
                    yield return new Punto2D(x0, y0);
                    yield return new Punto2D(x1, y1);
                    break;
            }
        }
    }

    /// <summary>¿Las dos escenas tienen las mismas primitivas, con los puntos a menos de tol?</summary>
    private static bool GraficosIguales(Escena2D a, Escena2D b, double tol)
    {
        if (a.Primitivas.Count != b.Primitivas.Count)
        {
            return false;
        }

        for (var i = 0; i < a.Primitivas.Count; i++)
        {
            var p = a.Primitivas[i];
            var q = b.Primitivas[i];

            if (p.GetType() != q.GetType() || p.Capa != q.Capa)
            {
                return false;
            }

            var pp = GraficosPuntos(new Escena2D(1, 1) { Primitivas = { p } }).ToList();
            var qq = GraficosPuntos(new Escena2D(1, 1) { Primitivas = { q } }).ToList();

            if (pp.Count != qq.Count || pp.Zip(qq).Any(z => GraficosDistancia(z.First, z.Second) > tol))
            {
                return false;
            }
        }

        return true;
    }
}
