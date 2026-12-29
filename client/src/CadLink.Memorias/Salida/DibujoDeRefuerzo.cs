using CadLink.Diseno.Graficos;
using CadLink.Memorias.Calculo;
using P = CadLink.Memorias.Salida.PaletaDeRefuerzo;

namespace CadLink.Memorias.Salida;

// ============================================================================
//  LOS DIBUJOS DEL REFUERZO DEL MURO, COMO LOS DE STRUCTURAL DESIGN
//
//  Cada «lamina» es un juego de dibujos con sus notas de la norma. Los dibujos son escenas 2D del motor
//  (Escena2D, en pixeles, sobre papel blanco), asi que salen igual en la vista de la hoja (SVG) y en
//  la memoria (EMF). A escala, con las cotas, los cortes, los rotulos con su linea guia y los colores
//  de STRUCTURAL DESIGN (LienzoDeDetalle).
//
//  MAMPOSTERIA CONFINADA (Rev. Muros), una lamina por refuerzo (DATOS E69 elige cual o las dos):
//    - VARILLAS EN LAS JUNTAS (6.5.3): el alzado del muro tipico (castillos con sus barras y sus
//      estribos, con H0 en cada extremo; dalas; el tabique con su aparejo cuatrapeado y su dentado; las
//      varillas en las juntas a su separacion, continuas de castillo a castillo y con su doblez a 90°
//      dentro de cada castillo); el corte A-A (la varilla en la junta de mortero, con hj, la hilada, sh
//      y su recubrimiento) y la planta del anclaje en el castillo (la seccion critica, Ldh y lo que da el
//      castillo), como la figura 4.2.6.2.2 de la norma;
//    - MALLA ELECTROSOLDADA (6.5.4): el alzado con la malla sobre la cara, encima de castillos y dalas,
//      sus fijadores y el aplanado de mortero roto en diagonal para ver el tabique y la malla (la misma
//      idea que el detalle de Revit de CadLink: CadLink.Revit.Nucleo/MallaDeMuro.AplanadoRoto); y el
//      corte B-B en planta en la orilla del muro: el tabique, la malla con sus alambres, el aplanado y la
//      vuelta de la malla alrededor del castillo (4.2.6.3.3), como la figura 4.2.6.3.1.
//  CONCRETO ARMADO (MUROS DE CONCRETO ARMADO): la seccion en planta completa, el detalle de un
//  elemento de borde (estribos encadenados con sus ganchos de 135°, grapas, barras y las horizontales
//  ancladas en su nucleo) y el alzado del entrepiso de la base (las verticales, los estribos del borde en
//  su zona y la malla horizontal del alma), como la seccion y el alzado de STRUCTURAL DESIGN.
//
//  Las medidas son las del libro; lo que la hoja no trae (la dala, el aparejo) se dice en el rotulo.
//  Las cotas van en cm.
//
//  Adaptado de desktop_app/src/components/views/AlzadoMuro.tsx, MuroView.tsx (la seccion),
//  lib/planoAlbanileria.ts (el paño de ladrillo con su aparejo y su dentado, el refuerzo horizontal
//  anclado en las columnas), lib/mallaHorizontalMuro.ts (el recorrido de las horizontales con su
//  doblez de 1:6) y lib/coloresSeccion.ts de STRUCTURAL DESIGN (© 2026 Luis Maldonado de la Torre,
//  licencia MIT; ver AGRADECIMIENTOS.md). Las reglas son las de las NTC 2023 (ver GeometriaDeRefuerzo).
// ============================================================================

/// <summary>Un dibujo del refuerzo: su titulo, la escena y lo que dice para los lectores de pantalla.</summary>
public sealed record DibujoDelRefuerzo(string Titulo, Escena2D Escena, string Descripcion);

/// <summary>Una nota de la lamina: el texto y si cumple («cumple»), no cumple («no-cumple») o solo informa («»).</summary>
public sealed record NotaDelRefuerzo(string Texto, string Estado);

/// <summary>Una lamina: un juego de dibujos con su titulo y sus notas de la norma.</summary>
/// <param name="Clave">«varillas», «malla» o «concreto».</param>
public sealed record LaminaDeRefuerzo(string Clave, string Titulo, IReadOnlyList<DibujoDelRefuerzo> Dibujos, IReadOnlyList<NotaDelRefuerzo> Notas);

/// <summary>Arma las laminas del refuerzo del muro (ver el encabezado del archivo).</summary>
public static partial class DibujoDeRefuerzo
{
    private const double Renglon = 13;

    /// <summary>Las laminas de la parte: una por refuerzo del muro de mamposteria, o la del muro de concreto armado.</summary>
    public static IReadOnlyList<LaminaDeRefuerzo> Laminas(RefuerzoMuroApp parte)
    {
        ArgumentNullException.ThrowIfNull(parte);
        var res = new List<LaminaDeRefuerzo>();

        if (parte.Mamposteria is { } m)
        {
            if (parte.Opcion is RefuerzoHorizontalDeMuro.VarillasEnJuntas or RefuerzoHorizontalDeMuro.Ambos)
            {
                res.Add(LaminaDeVarillas(m));
            }

            if (parte.Opcion is RefuerzoHorizontalDeMuro.Malla or RefuerzoHorizontalDeMuro.Ambos)
            {
                res.Add(LaminaDeMalla(m));
            }
        }

        if (parte.Concreto is { } c)
        {
            res.Add(LaminaDeConcreto(c));
        }

        return res;
    }

    // ================================================================ mamposteria: las laminas

    private static LaminaDeRefuerzo LaminaDeVarillas(MuroDeMamposteriaTipico m)
    {
        var dibujos = new List<DibujoDelRefuerzo>
        {
            AlzadoDeMamposteria(m, malla: false),
            CorteDeLaJunta(m),
            PlantaDelAnclaje(m),
        };
        var a = GeometriaDeRefuerzo.Anclaje(m);
        var sh = m.SeparacionVarillas;
        var notas = new List<NotaDelRefuerzo>(NotasDelNumero2(m, juntas: true))
        {
            new($"Varilla #{m.Varilla} (Ø {Mm(m.DbVarilla)} mm), {Cuantas(m.VarillasPorJunta, "por junta")}, cada {m.Hiladas} {(m.Hiladas == 1 ? "hilada" : "hiladas")}: sh = {Cm(sh)} cm; " +
                "no más de 6 hiladas ni de 45 cm (6.5.3.2.1).", m.Hiladas <= 6 && sh <= 45 + 1e-9 ? "cumple" : "no-cumple"),
            new($"Diámetro de {Mm(m.DbVarilla)} mm: no menos de 3.5 mm ni más de 0.75 hj = {Mm(0.75 * m.Junta)} mm, para que quepa en la junta (4.2.2.2.1).",
                m.DbVarilla >= 0.35 - 1e-9 && m.DbVarilla <= (0.75 * m.Junta) + 1e-9 ? "cumple" : "no-cumple"),
            new($"fyh = {Kg(m.FyVarillas)} kg/cm²: no más de 6 000 (6.5.3.1.3).", m.FyVarillas <= 6000 + 1e-9 ? "cumple" : "no-cumple"),
            new("Continuas de castillo a castillo, sin traslapes (4.2.6.2.1 y 4.2.6.2.4); ancladas con un doblez a 90° vertical dentro de cada castillo, " +
                $"lo más lejos de la mampostería, con tramo recto de 12 db = {Cm(a.Gancho)} cm (4.2.6.2.2 y 4.2.5.1).", string.Empty),
            new($"Desarrollo desde la cara del castillo (sección crítica, 4.2.6.2.5): Ldh = {Cm(a.Requerido)} cm (NTC-Concreto 14.4.3.1, con los factores en 1, f'c = {Kg(m.Fc)}); " +
                $"el castillo de {Cm(m.Hc)} cm da {Cm(a.Disponible)} cm{(a.Desarrolla ? "." : ": el doblez no desarrolla fyh (la hoja no revisa el anclaje).")}",
                a.Desarrolla ? "cumple" : "no-cumple"),
            NotaDeEstribos(m),
        };
        return new LaminaDeRefuerzo("varillas", "Refuerzo horizontal con varillas en las juntas (NTC-Mampostería 6.5.3)", dibujos, notas);
    }

    private static LaminaDeRefuerzo LaminaDeMalla(MuroDeMamposteriaTipico m)
    {
        var dibujos = new List<DibujoDelRefuerzo>
        {
            AlzadoDeMamposteria(m, malla: true),
            PlantaDeLaMalla(m),
        };
        var s = m.SeparacionMalla;
        var k = GeometriaDeRefuerzo.CadaCuantosAlambres(s);
        var notas = new List<NotaDelRefuerzo>(NotasDelNumero2(m, juntas: false))
        {
            new($"Malla {m.Malla}: alambres de Ø {Mm(m.DbAlambre)} mm a {Cm(s)} cm en las dos direcciones, {(m.Caras == 2 ? "en las dos caras" : "en una cara")}" +
                (m.AreaMalla > 0 ? $", {N2(m.AreaMalla)} cm²/m por cara" : string.Empty) + "; la misma área en las dos direcciones (6.5.4.1.2).",
                m.MallaPareja ? "cumple" : "no-cumple"),
            new($"fyh = {Kg(m.FyMalla)} kg/cm²: no más de 5 000 (6.5.4.1.3).", m.FyMalla <= 5000 + 1e-9 ? "cumple" : "no-cumple"),
            new($"Recubierta con aplanado de mortero tipo I de {Cm(m.Aplanado * 10)} mm o más (6.5.4.1.5).", string.Empty),
            new("Anclada a la mampostería y a los castillos y dalas (4.2.6.3.1); rodea los bordes verticales del muro" +
                (m.Caras == 2 ? " (4.2.6.3.3)." : $" y, en una cara, la vuelta llega a 2s = {Cm(GeometriaDeRefuerzo.Rodeo(m))} cm o más sobre la otra (4.2.6.3.3)."), string.Empty),
            new($"Fijadores a no más de 45 cm (4.2.6.3.2): aquí uno cada {k} alambres, a {Cm(k * s)} cm.", k * s <= 45 + 1e-9 ? "cumple" : "no-cumple"),
            new($"Continua a lo largo, sin traslapes (4.2.7.7.1); si se une en la altura, el traslape abarca dos alambres y mide 2s + 50 mm = {Cm((2 * s) + 5)} cm o más (4.2.7.7.2 y 4.2.7.7.4).",
                string.Empty),
            NotaDeEstribos(m),
        };
        return new LaminaDeRefuerzo("malla", "Refuerzo horizontal con malla electrosoldada recubierta de mortero (NTC-Mampostería 6.5.4)", dibujos, notas);
    }

    /// <summary>
    /// El #2 es solo para estribos (el usuario, ronda 6; Rev. Muros lo revisa en cada hoja CS y en DATOS): si la varilla de las
    /// juntas o la barra longitudinal del castillo es del #2, una nota NO CUMPLE, primero. El dibujo la dibuja igual: sigue a los datos.
    /// </summary>
    private static IEnumerable<NotaDelRefuerzo> NotasDelNumero2(MuroDeMamposteriaTipico m, bool juntas)
    {
        if (juntas && EsDelNumero2(m.Varilla))
        {
            yield return new NotaDelRefuerzo("La varilla de las juntas es del #2, y el #2 es solo para estribos: la hoja CS lo marca NO CUMPLE (su lista va del #2.5 en adelante).",
                "no-cumple");
        }

        if (EsDelNumero2(m.BarraCastillo))
        {
            yield return new NotaDelRefuerzo("La barra longitudinal del castillo es del #2, y el #2 es solo para estribos: DATOS lo marca NO CUMPLE.", "no-cumple");
        }
    }

    /// <summary>«2», «#2» o «2.0»: la varilla del #2.</summary>
    private static bool EsDelNumero2(string varilla) =>
        double.TryParse(varilla.Trim().TrimStart('#').Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var n) && n == 2;

    private static NotaDelRefuerzo NotaDeEstribos(MuroDeMamposteriaTipico m)
    {
        GeometriaDeRefuerzo.EstribosDeCastillo(m, out var h0, out var s0);
        var limite = Math.Min(1.5 * m.Espesor, 20);
        return new NotaDelRefuerzo(
            $"Castillos {Cm(m.Bc)} × {Cm(m.Hc)} cm con {m.BarrasCastillo}{m.BarraCastillo} y estribos {m.EstriboCastillo} @ {Cm(m.SEstribo)} cm (6.2.2.3: no más de 1.5t = {Cm(1.5 * m.Espesor)} ni de 20 cm), " +
            $"a {Cm(s0)} cm en H0 = {Cm(h0)} cm de cada extremo (6.2.3.2); la dala se dibuja con el armado del castillo (DATOS no trae el de la dala).",
            m.SEstribo <= limite + 1e-9 ? "cumple" : "no-cumple");
    }

    // ================================================================ mamposteria: el alzado

    private static DibujoDelRefuerzo AlzadoDeMamposteria(MuroDeMamposteriaTipico m, bool malla)
    {
        var hc = m.Hc;
        var largo = m.Longitud;
        var lt = (2 * hc) + largo;
        var hd = Math.Max(10, m.Hc);
        var h = m.H;
        var tramo = 3 * m.Hilada;
        var zMin = -hd - (m.PlantaBaja ? 0 : tramo);
        var zMax = h + hd + (m.HayNivelArriba ? tramo : 0);
        var k = Math.Clamp(Math.Min(470 / lt, 400 / (zMax - zMin)), 0.3, 3);

        // Las cotas de la izquierda: las zonas H0 del castillo y, por fuera, la dala, la altura libre y la dala.
        var estribos = GeometriaDeRefuerzo.EstribosDeCastillo(m, out var h0, out var s0);
        var zonas = new List<(double, double, string)>
        {
            (0, h0, "H0 = " + Cm(h0)), (h0, h - h0, Cm(h - (2 * h0))), (h - h0, h, Cm(h0)),
        };
        var alturas = new List<(double, double, string)> { (-hd, 0, Cm(hd)), (0, h, "H = " + Cm(h)), (h, h + hd, Cm(hd)) };
        var anchoZonas = LienzoDeDetalle.AnchoDeCadena(zonas.Select(z => z.Item3));
        var anchoAlturas = LienzoDeDetalle.AnchoDeCadena(alturas.Select(z => z.Item3));
        var izquierda = 16 + anchoZonas + 12 + anchoAlturas + 6;

        // Los rotulos de la derecha.
        var a = GeometriaDeRefuerzo.Anclaje(m);
        var juntas = GeometriaDeRefuerzo.JuntasConVarillas(m);
        var llamadas = new List<Llamada>
        {
            new(new P2(lt - (hc / 2), 0.74 * h), new[] { $"Castillo {Cm(m.Bc)} × {Cm(m.Hc)}", $"{m.BarrasCastillo}{m.BarraCastillo} · E{m.EstriboCastillo} @ {Cm(m.SEstribo)}, @ {Cm(s0)} en H0" }),
            new(new P2(hc + (0.84 * largo), h + (hd / 2)), new[] { $"Dala {Cm(m.Bc)} × {Cm(hd)}", "(con el armado del castillo)" }),
            new(new P2(hc + (0.9 * largo), 0.38 * h), new[] { Capital(m.Material) + (m.PiezaHueca ? " (pieza hueca)" : string.Empty), $"hilada {Cm(m.Hilada)} · junta hj = {Cm(m.Junta)}" }),
        };

        if (m.PlantaBaja)
        {
            llamadas.Add(new Llamada(new P2(lt - hc - 2, -hd / 2), new[] { "Dala de desplante" }));
        }

        if (!malla && juntas.Count > 0)
        {
            var zb = juntas.MinBy(z => Math.Abs(z - (0.56 * h)));
            var zg = juntas.MinBy(z => Math.Abs(z - (0.22 * h)));
            llamadas.Add(new Llamada(new P2(hc + (0.95 * largo), zb), new[]
            {
                $"Varilla #{m.Varilla} en las juntas @ {m.Hiladas} {(m.Hiladas == 1 ? "hilada" : "hiladas")}", $"sh = {Cm(m.SeparacionVarillas)} · {Cuantas(m.VarillasPorJunta, "por junta")} · fyh {Kg(m.FyVarillas)}",
            }));
            llamadas.Add(new Llamada(new P2(lt - a.EjeDelGancho, zg - (a.Gancho / 2)), new[] { "Doblez a 90° dentro del castillo", $"tramo recto 12 db = {Cm(a.Gancho)}" }));
        }

        var xsMalla = malla ? GeometriaDeRefuerzo.Alambres(lt, m.SeparacionMalla) : Array.Empty<double>();
        var zsMalla = malla ? GeometriaDeRefuerzo.Alambres(h + (2 * hd), m.SeparacionMalla).Select(z => z - hd).ToList() : new List<double>();
        var kf = GeometriaDeRefuerzo.CadaCuantosAlambres(m.SeparacionMalla);
        var aplanado = AplanadoRoto(lt, -hd, h + hd);

        if (malla && xsMalla.Count > 1 && zsMalla.Count > 1)
        {
            llamadas.Add(new Llamada(new P2(xsMalla[^2], zsMalla.Where(z => z < h).DefaultIfEmpty(zsMalla[^1]).Max()), new[]
            {
                $"Malla {m.Malla} en {(m.Caras == 2 ? "las dos caras" : "una cara")}", $"Ø {Mm(m.DbAlambre)} mm @ {Cm(m.SeparacionMalla)} · fyh {Kg(m.FyMalla)}",
            }));

            // Un fijador que se vea (arriba del aplanado), cerca de la derecha.
            var fijadores = Fijadores(xsMalla, zsMalla, kf).Where(p => !DentroDe(aplanado, p)).ToList();

            if (fijadores.Count > 0)
            {
                var f = fijadores.MinBy(p => Math.Abs(p.X - (hc + (0.86 * largo))) + Math.Abs(p.Y - (0.62 * h)));
                llamadas.Add(new Llamada(f, new[] { $"Fijadores cada {kf} alambres, a {Cm(kf * m.SeparacionMalla)}", "(no más de 45, 4.2.6.3.2)" }));
            }

            llamadas.Add(new Llamada(new P2(0.78 * lt, -hd + (0.06 * (h + (2 * hd)))), new[] { "Aplanado de mortero tipo I", $"de {Cm(m.Aplanado * 10)} mm o más (roto para ver la malla)" }));
        }

        var anchoRotulos = llamadas.Max(c => c.Lineas.Select((t, i) => LienzoDeDetalle.Ancho(t, LienzoDeDetalle.Letra, i == 0)).Max());
        var derecha = 46 + anchoRotulos + 8;
        var arriba = 12.0;
        var abajo = 16 + 34 + 14;
        var lz = new LienzoDeDetalle(izquierda + (lt * k) + derecha, arriba + ((zMax - zMin) * k) + abajo, k, izquierda, arriba + (zMax * k));

        // ---- el concreto: castillos (de arriba abajo) y dalas
        lz.Rect(0, zMin, hc, zMax, P.Concreto, Color32.Transparente, 0, "castillo");
        lz.Rect(lt - hc, zMin, lt, zMax, P.Concreto, Color32.Transparente, 0, "castillo");
        lz.Rect(0, -hd, lt, 0, P.Concreto, Color32.Transparente, 0, "dala");
        lz.Rect(0, h, lt, h + hd, P.Concreto, Color32.Transparente, 0, "dala");

        // ---- la mamposteria: el tablero y lo que sigue arriba y abajo, cortado
        Pano(lz, m, hc, hc + largo, 0, h);

        if (m.HayNivelArriba)
        {
            Pano(lz, m, hc, hc + largo, h + hd, zMax);
        }

        if (!m.PlantaBaja)
        {
            Pano(lz, m, hc, hc + largo, zMin, -hd);
        }

        // ---- los bordes del concreto y los cortes
        lz.Linea(0, zMin, 0, zMax, P.BordeConcreto, 0.9, "bordes");
        lz.Linea(lt, zMin, lt, zMax, P.BordeConcreto, 0.9, "bordes");
        lz.Linea(hc, h, hc + largo, h, P.BordeConcreto, 0.9, "bordes");
        lz.Linea(hc, 0, hc + largo, 0, P.BordeConcreto, 0.9, "bordes");

        if (m.PlantaBaja)
        {
            lz.Linea(0, -hd, lt, -hd, P.BordeConcreto, 0.9, "bordes");
        }
        else
        {
            lz.Linea(hc, -hd, hc + largo, -hd, P.BordeConcreto, 0.9, "bordes");
            lz.CorteHorizontal(zMin, 0, lt);
        }

        if (m.HayNivelArriba)
        {
            lz.Linea(hc, h + hd, hc + largo, h + hd, P.BordeConcreto, 0.9, "bordes");
            lz.CorteHorizontal(zMax, 0, lt);
        }
        else
        {
            lz.Linea(0, h + hd, lt, h + hd, P.BordeConcreto, 0.9, "bordes");
        }

        // ---- el refuerzo de los castillos y de las dalas
        Castillos(lz, m, lt, hd, zMin, zMax, estribos);
        Dala(lz, m, lt, -hd, 0);
        Dala(lz, m, lt, h, h + hd);

        // ---- el refuerzo horizontal
        if (!malla)
        {
            var grosor = Math.Max(1.2, m.DbVarilla * k * 0.75);

            foreach (var z in juntas)
            {
                lz.Polilinea(new[]
                {
                    new P2(a.EjeDelGancho, z - a.Gancho), new P2(a.EjeDelGancho, z), new P2(lt - a.EjeDelGancho, z), new P2(lt - a.EjeDelGancho, z - a.Gancho),
                }, P.Horizontal, grosor, "varilla-junta");
            }
        }
        else
        {
            var grosor = Math.Max(0.6, m.DbAlambre * k * 0.8);
            var z0 = -hd + GeometriaDeRefuerzo.LibreDeMalla;
            var z1 = h + hd - GeometriaDeRefuerzo.LibreDeMalla;

            foreach (var x in xsMalla)
            {
                lz.Linea(x, z0, x, z1, P.Horizontal, grosor, "malla-vertical");
            }

            foreach (var z in zsMalla)
            {
                lz.Linea(GeometriaDeRefuerzo.LibreDeMalla, z, lt - GeometriaDeRefuerzo.LibreDeMalla, z, P.Horizontal, grosor, "malla-horizontal");
            }

            foreach (var f in Fijadores(xsMalla, zsMalla, kf))
            {
                lz.Circulo(f.X, f.Y, 0.6, P.Fijador, "fijador", 1.6);
            }

            // El aplanado roto en diagonal (cubre abajo a la izquierda; arriba a la derecha se ven el tabique y la malla).
            lz.Poligono(aplanado, P.Mortero, P.BordeMortero, 0.8, "aplanado");
        }

        // ---- cotas
        var xZonas = lz.X(0) - 16;
        var xAlturas = xZonas - anchoZonas - 12;
        lz.CadenaVertical(zonas, xZonas);
        lz.CadenaVertical(alturas, xAlturas);
        var fila = lz.Y(zMin) + 16;
        lz.CotaHorizontal(0, hc, fila, Cm(hc), true, 0);
        lz.CotaHorizontal(hc, hc + largo, fila, Cm(largo) + " (máx. 1.5H y 4 m entre castillos, 6.2.1.1)", true, 1);
        lz.CotaHorizontal(hc + largo, lt, fila, Cm(hc), true, 2);
        lz.CotaHorizontal(0, lt, fila + 18, Cm(lt), true, 0);

        var xDerecha = lz.X(lt) + 10;

        if (!malla && juntas.Count >= 2)
        {
            var i = Math.Max(1, juntas.Count / 2);
            lz.CotaVertical(juntas[i - 1], juntas[i], xDerecha, Cm(juntas[i] - juntas[i - 1]), textoALaDerecha: true);
        }
        else if (malla && zsMalla.Count >= 3)
        {
            var arribaDelAplanado = zsMalla.Where(z => z < h && !DentroDe(aplanado, new P2(lt - 1, z))).ToList();

            if (arribaDelAplanado.Count >= 2)
            {
                lz.CotaVertical(arribaDelAplanado[^2], arribaDelAplanado[^1], xDerecha, Cm(m.SeparacionMalla), textoALaDerecha: true);
            }
        }

        Llamadas(lz, llamadas, lz.X(lt) + 46, arriba, lz.Escena.Alto - abajo + 30);
        var titulo = malla ? "Alzado del muro típico con malla electrosoldada" : "Alzado del muro típico con varillas en las juntas";
        var desc = malla
            ? $"{titulo}: {m.Malla} sobre {(m.Caras == 2 ? "las dos caras" : "una cara")}, encima de castillos y dalas, con fijadores y el aplanado roto; muro de {Cm(lt)} × {Cm(h)} cm."
            : $"{titulo}: #{m.Varilla} cada {m.Hiladas} hiladas ({juntas.Count} juntas), ancladas a 90° en los castillos; muro de {Cm(lt)} × {Cm(h)} cm.";
        return new DibujoDelRefuerzo(titulo, lz.Escena, desc);
    }

    /// <summary>
    /// El paño de mamposteria de x0 a x1 y de z0 a z1 (cm) con su aparejo cuatrapeado (la junta vertical a la mitad
    /// de la pieza de abajo, 10.2.4.2.1) y su dentado: cada hilada alterna entra 3 cm en el castillo (10.2.4.3.1).
    /// </summary>
    private static void Pano(LienzoDeDetalle l, MuroDeMamposteriaTipico m, double x0, double x1, double z0, double z1)
    {
        var hh = m.Hilada;

        if (!(z1 - z0 > 0.5) || !(hh > 0))
        {
            return;
        }

        var modulo = GeometriaDeRefuerzo.ModuloDePieza(m);
        var d = Math.Min(GeometriaDeRefuerzo.Dentado, m.Hc / 3);
        var n = Math.Max(1, (int)Math.Ceiling(((z1 - z0) / hh) - 1e-6));
        double Zk(int i) => Math.Min(z0 + (i * hh), z1);
        double Xi(int i) => x0 - (i % 2 == 1 ? d : 0);
        double Xd(int i) => x1 + (i % 2 == 1 ? d : 0);

        // El contorno escalonado del paño.
        var izq = new List<P2>();
        var der = new List<P2>();

        for (var i = 0; i < n; i++)
        {
            izq.Add(new P2(Xi(i), Zk(i)));
            izq.Add(new P2(Xi(i), Zk(i + 1)));
            der.Add(new P2(Xd(i), Zk(i)));
            der.Add(new P2(Xd(i), Zk(i + 1)));
        }

        der.Reverse();
        l.Poligono(izq.Concat(der), P.Ladrillo, Color32.Transparente, 0, "mamposteria");

        for (var i = 0; i < n; i++)
        {
            var (za, zb) = (Zk(i), Zk(i + 1));

            // La junta horizontal bajo cada hilada (la primera asienta en la dala).
            if (i > 0)
            {
                l.Linea(Math.Max(Xi(i - 1), Xi(i)), za, Math.Min(Xd(i - 1), Xd(i)), za, P.Junta, 0.45, "juntas");
            }

            if (zb - za < 1)
            {
                continue;
            }

            for (var x = x0 + (i % 2 == 1 ? modulo / 2 : modulo); x < Xd(i) - 2; x += modulo)
            {
                if (x > Xi(i) + 2)
                {
                    l.Linea(x, za, x, zb, P.Junta, 0.45, "juntas");
                }
            }
        }

        l.Polilinea(izq, P.Junta, 0.7, "mamposteria-borde");
        l.Polilinea(der, P.Junta, 0.7, "mamposteria-borde");
    }

    /// <summary>Las barras de los dos castillos (de arriba abajo, con sus ganchos) y sus estribos en el alto libre.</summary>
    private static void Castillos(LienzoDeDetalle l, MuroDeMamposteriaTipico m, double lt, double hd, double zMin, double zMax, IReadOnlyList<double> estribos)
    {
        var db = m.DbCastillo;
        var c = GeometriaDeRefuerzo.RecubrimientoCastillo + (db / 2);
        var columnas = m.BarrasCastillo == 8 ? 3 : Math.Max(2, (int)Math.Ceiling(m.BarrasCastillo / 2.0));
        var xs = Enumerable.Range(0, columnas).Select(i => c + ((m.Hc - (2 * c)) * i / Math.Max(1, columnas - 1))).ToList();
        var grosor = Math.Max(1.0, db * l.K * 0.6);
        var gancho = Math.Min(12 * db, Math.Max(4, m.Hc * 0.7));
        var abajo = m.PlantaBaja ? -hd + GeometriaDeRefuerzo.RecubrimientoCastillo + (db / 2) : zMin + 0.5;
        var arriba = m.HayNivelArriba ? zMax - 0.5 : m.H + hd - GeometriaDeRefuerzo.RecubrimientoCastillo - (db / 2);

        foreach (var (x0, sentido) in new[] { (0.0, 1), (lt - m.Hc, -1) })
        {
            foreach (var xr in xs)
            {
                var x = sentido > 0 ? x0 + xr : lt - xr;
                var pts = new List<P2>();

                // Los ganchos de la dala de desplante y de la ultima dala van hacia el muro (la dala no sale del castillo).
                if (m.PlantaBaja)
                {
                    pts.Add(new P2(x + (sentido * gancho), abajo));
                }

                pts.Add(new P2(x, abajo));
                pts.Add(new P2(x, arriba));

                if (!m.HayNivelArriba)
                {
                    pts.Add(new P2(x + (sentido * gancho), arriba));
                }

                l.Polilinea(pts, P.BarraAlzado, grosor, "barra-castillo");
            }

            var e0 = x0 + GeometriaDeRefuerzo.RecubrimientoEstribo;
            var e1 = x0 + m.Hc - GeometriaDeRefuerzo.RecubrimientoEstribo;

            foreach (var z in estribos)
            {
                l.Linea(e0, z, e1, z, P.Estribo, 0.75, "estribo-castillo");
            }
        }
    }

    /// <summary>Las barras de una dala (las de abajo y las de arriba, de un extremo al otro con su doblez) y sus estribos.</summary>
    private static void Dala(LienzoDeDetalle l, MuroDeMamposteriaTipico m, double lt, double z0, double z1)
    {
        var db = m.DbCastillo;
        var c = GeometriaDeRefuerzo.RecubrimientoCastillo + (db / 2);

        if (z1 - z0 < (2 * c) + 1)
        {
            return;
        }

        var gancho = Math.Min(12 * db, (z1 - z0) - (2 * c));

        foreach (var (z, sentido) in new[] { (z0 + c, 1), (z1 - c, -1) })
        {
            l.Polilinea(new[] { new P2(c, z + (sentido * gancho)), new P2(c, z), new P2(lt - c, z), new P2(lt - c, z + (sentido * gancho)) },
                P.BarraAlzado, Math.Max(0.9, db * l.K * 0.5), "barra-dala");
        }

        var e0 = z0 + GeometriaDeRefuerzo.RecubrimientoEstribo;
        var e1 = z1 - GeometriaDeRefuerzo.RecubrimientoEstribo;

        for (var x = m.Hc + GeometriaDeRefuerzo.PrimerEstribo; x <= lt - m.Hc - GeometriaDeRefuerzo.PrimerEstribo + 1e-9; x += m.SEstribo)
        {
            l.Linea(x, e0, x, e1, P.Estribo, 0.6, "estribo-dala");
        }
    }

    /// <summary>Los fijadores: en los cruces de alambres, uno cada <paramref name="k"/> alambres en las dos direcciones.</summary>
    private static IEnumerable<P2> Fijadores(IReadOnlyList<double> xs, IReadOnlyList<double> zs, int k)
    {
        for (var i = 0; i < xs.Count; i += k)
        {
            for (var j = 0; j < zs.Count; j += k)
            {
                yield return new P2(xs[i], zs[j]);
            }
        }
    }

    /// <summary>
    /// El aplanado roto en diagonal sobre la cara (de x = 0 a ancho y de z0 a z1): cubre abajo a la izquierda y deja ver
    /// arriba a la derecha (el contorno de CadLink.Revit.Nucleo/MallaDeMuro.AplanadoRoto, al reves en x: los rotulos van a la derecha).
    /// </summary>
    private static List<P2> AplanadoRoto(double ancho, double z0, double z1)
    {
        var (l, h) = (ancho, z1 - z0);
        return new[] { (0.94, 0.0), (0.0, 0.0), (0.0, 0.88), (0.34, 0.76), (0.50, 0.56), (0.62, 0.32), (0.82, 0.16) }
            .Select(p => new P2(p.Item1 * l, z0 + (p.Item2 * h))).ToList();
    }

    /// <summary>Si el punto cae dentro del poligono (regla par-impar).</summary>
    private static bool DentroDe(IReadOnlyList<P2> pg, P2 q)
    {
        var dentro = false;

        for (int i = 0, j = pg.Count - 1; i < pg.Count; j = i++)
        {
            var (a, b) = (pg[i], pg[j]);

            if ((a.Y > q.Y) != (b.Y > q.Y) && q.X < ((b.X - a.X) * (q.Y - a.Y) / (b.Y - a.Y)) + a.X)
            {
                dentro = !dentro;
            }
        }

        return dentro;
    }

    // ================================================================ mamposteria: los cortes

    /// <summary>El corte A-A: la junta con varillas en el espesor del muro, entre sus hiladas, con sus medidas.</summary>
    private static DibujoDelRefuerzo CorteDeLaJunta(MuroDeMamposteriaTipico m)
    {
        var t = m.Espesor;
        var hh = m.Hilada;
        var hj = Math.Min(m.Junta, hh * 0.6);
        var n = Math.Max(1, m.Hiladas);
        var juntas = GeometriaDeRefuerzo.JuntasConVarillas(m);

        // Dos juntas con varillas (o una, si la separacion es grande), con hilada y media de cada lado.
        var j1 = juntas.Count > 0 ? juntas[0] : n * hh;
        var j2 = juntas.Count > 1 && n <= 6 ? juntas[1] : j1;
        var zA = j1 - (1.5 * hh);
        var zB = j2 + (1.5 * hh);
        var k = Math.Clamp(Math.Min(110 / t, 290 / (zB - zA)), 1.5, 8);
        var llamadas = new List<Llamada>();
        var xs = Enumerable.Range(0, m.VarillasPorJunta).Select(i => t * (i + 1) / (m.VarillasPorJunta + 1)).ToList();
        var r = m.DbVarilla / 2;
        var libre = xs[0] - r;
        llamadas.Add(new Llamada(new P2(xs[^1] + r, j2), new[] { $"Varilla #{m.Varilla} (Ø {Mm(m.DbVarilla)} mm) en la junta", $"Ø máx. 0.75 hj = {Mm(0.75 * m.Junta)} mm (4.2.2.2.1)" }));
        llamadas.Add(new Llamada(new P2(t, j1 - (hh / 2)), new[] { Capital(m.Material) + " cortado", $"hilada de {Cm(hh)} cm" }));
        llamadas.Add(new Llamada(new P2(t * 0.85, j1 + (hh * 0.0)), new[] { $"Junta de mortero, hj = {Cm(m.Junta)} cm", $"a la cara {Cm(libre)} cm: mín. 10 mm o Ø (4.2.4.3.1)" }));

        var anchoRotulos = llamadas.Max(c => c.Lineas.Select((x, i) => LienzoDeDetalle.Ancho(x, LienzoDeDetalle.Letra, i == 0)).Max());
        var izquierda = 70.0;
        var derecha = 58 + anchoRotulos + 8;
        var arriba = 14.0;
        var abajo = 44.0;
        var lz = new LienzoDeDetalle(izquierda + (t * k) + derecha, arriba + ((zB - zA) * k) + abajo, k, izquierda, arriba + (zB * k));

        // El mortero de fondo y encima cada pieza cortada (rayada).
        lz.Rect(0, zA, t, zB, P.Mortero, Color32.Transparente, 0, "junta-corte");

        for (var i = (int)Math.Floor(zA / hh) - 1; i <= (int)Math.Ceiling(zB / hh) + 1; i++)
        {
            var p0 = Math.Max(zA, (i * hh) + (hj / 2));
            var p1 = Math.Min(zB, ((i + 1) * hh) - (hj / 2));

            if (p1 - p0 > 0.05)
            {
                lz.Rect(0, p0, t, p1, P.Ladrillo, Color32.Transparente, 0, "pieza-corte");
                lz.Rayado(0, p0, t, p1, P.Junta);
            }
        }

        lz.Linea(0, zA, 0, zB, P.Junta, 0.9, "mamposteria-borde");
        lz.Linea(t, zA, t, zB, P.Junta, 0.9, "mamposteria-borde");
        lz.CorteHorizontal(zA, -1.5, t + 1.5);
        lz.CorteHorizontal(zB, -1.5, t + 1.5);

        foreach (var z in juntas.Where(z => z >= zA && z <= zB))
        {
            foreach (var x in xs)
            {
                lz.Circulo(x, z, r, P.BarraSeccion, "varilla-corte", 1.4);
            }
        }

        // Cotas: el espesor abajo; a la derecha la hilada y sh; a la izquierda la junta.
        lz.CotaHorizontal(0, t, lz.Y(zA) + 18, "t = " + Cm(t), true);
        var xc = lz.X(t) + 14;
        lz.CotaVertical(j1, j1 + hh, xc, Cm(hh), textoALaDerecha: true);

        if (j2 > j1 + 1e-6)
        {
            lz.CotaVertical(j1, j2, xc + 30, "sh = " + Cm(j2 - j1), textoALaDerecha: true);
        }

        lz.CotaVertical(j1 - (hj / 2), j1 + (hj / 2), lz.X(0) - 14, "hj = " + Cm(m.Junta), textoALaDerecha: false);
        Llamadas(lz, llamadas, lz.X(t) + 58 + (j2 > j1 + 1e-6 ? 30 : 0) - 30, arriba, lz.Escena.Alto - 6);
        return new DibujoDelRefuerzo("Corte A-A · la junta con varillas", lz.Escena,
            $"Corte vertical del muro de {Cm(t)} cm: {Cuantas(m.VarillasPorJunta, "varilla")} #{m.Varilla} en la junta de {Cm(m.Junta)} cm cada {m.Hiladas} hiladas de {Cm(hh)} cm.");
    }

    /// <summary>La planta del anclaje: la varilla de la junta entra al castillo y dobla a 90° junto a su estribo de afuera.</summary>
    private static DibujoDelRefuerzo PlantaDelAnclaje(MuroDeMamposteriaTipico m)
    {
        var (hc, bc, t) = (m.Hc, Math.Max(m.Bc, m.Espesor), m.Espesor);
        var modulo = GeometriaDeRefuerzo.ModuloDePieza(m);
        var visto = Math.Max(45, 1.6 * modulo);
        var a = GeometriaDeRefuerzo.Anclaje(m);
        var k = Math.Clamp(Math.Min(320 / (hc + visto), 110 / bc), 1.5, 7);
        var ys = Ys(m);
        var llamadas = new List<Llamada>
        {
            new(new P2(a.EjeDelGancho, ys[^1]), new[] { "Doblez a 90° hacia abajo, dentro del castillo,", "junto al estribo de afuera (4.2.6.2.2)" }),
            new(new P2(hc + (0.7 * visto), ys[0]), new[] { $"Varilla #{m.Varilla} continua de castillo a castillo,", "sin traslapes (4.2.6.2.1 y 4.2.6.2.4)" }, Arriba: false),
            new(new P2(hc, -bc / 2), new[] { "Sección crítica: la cara del castillo (4.2.6.2.5)", $"Ldh = {Cm(a.Requerido)} (NTC-C 14.4.3.1); el castillo da {Cm(a.Disponible)}" },
                a.Desarrolla ? null : P.Falla, Arriba: false),
            new(new P2(hc / 2, -(bc / 2) + 1), new[] { $"Castillo {Cm(m.Bc)} × {Cm(hc)}: {m.BarrasCastillo}{m.BarraCastillo}, E{m.EstriboCastillo}" }, Arriba: false),
        };
        var izquierda = 48.0;
        var derecha = 40.0;
        var dibujo = izquierda + ((hc + visto) * k) + derecha;
        var filas = new Filas(llamadas, x => izquierda + (x * k), Math.Max(dibujo, 470));
        var ancho = Math.Max(dibujo, 470);
        var cotasArriba = 50.0;
        var arriba = 8 + (filas.FilasArriba * Filas.Alto) + cotasArriba;
        var abajo = 12 + (filas.FilasAbajo * Filas.Alto);
        var lz = new LienzoDeDetalle(ancho, arriba + (bc * k) + abajo, k, izquierda, arriba + (bc / 2 * k));

        ParedEnPlanta(lz, m, hc, hc + visto, t);
        CastilloEnPlanta(lz, m, 0, bc);

        // La seccion critica, a trazos.
        lz.Linea(hc, (bc / 2) + 3, hc, -(bc / 2) - 3, P.Tenue, 0.7, "seccion-critica", punteada: true);

        // Las varillas de la junta, del corte hasta el doblez (que baja: en planta se ve su tramo vertical).
        foreach (var y in ys)
        {
            lz.Linea(a.EjeDelGancho, y, hc + visto, y, P.Horizontal, Math.Max(1.4, m.DbVarilla * k), "varilla-junta");
            lz.Circulo(a.EjeDelGancho, y, m.DbVarilla / 2 * 1.15, P.Horizontal, "doblez", 1.8);
        }

        lz.CorteVertical(hc + visto, (t / 2) + 2, -(t / 2) - 2);

        // Cotas: arriba lo que da el castillo (en rojo si no alcanza) y el castillo; a la izquierda bc; a la derecha t.
        var fila = lz.Y(bc / 2) - 16;
        lz.CotaHorizontal(a.EjeDelGancho - (m.DbVarilla / 2), hc, fila, Cm(a.Disponible), haciaArriba: false, color: a.Desarrolla ? null : P.Falla);
        lz.CotaHorizontal(0, hc, fila - 18, "hc = " + Cm(hc), haciaArriba: false);
        lz.CotaVertical(-bc / 2, bc / 2, lz.X(0) - 14, Cm(bc), textoALaDerecha: false);
        lz.CotaVertical(-t / 2, t / 2, lz.X(hc + visto) + 12, Cm(t), textoALaDerecha: true);
        filas.Dibujar(lz, lz.Y(bc / 2) - cotasArriba - 6, lz.Y(-bc / 2) + 12);
        return new DibujoDelRefuerzo("Planta · anclaje en el castillo", lz.Escena,
            $"Planta del anclaje: la varilla #{m.Varilla} entra {Cm(a.Disponible)} cm al castillo de {Cm(hc)} cm y dobla a 90°; Ldh = {Cm(a.Requerido)} cm.");
    }

    /// <summary>La y de cada varilla de la junta en planta (cm, desde el eje del muro).</summary>
    private static List<double> Ys(MuroDeMamposteriaTipico m) =>
        Enumerable.Range(0, m.VarillasPorJunta).Select(i => (-m.Espesor / 2) + (m.Espesor * (i + 1) / (m.VarillasPorJunta + 1))).ToList();

    /// <summary>El muro en planta de x0 a x1 (el tabique de la hilada de abajo, con sus juntas, y sus caras).</summary>
    private static void ParedEnPlanta(LienzoDeDetalle l, MuroDeMamposteriaTipico m, double x0, double x1, double t)
    {
        var modulo = GeometriaDeRefuerzo.ModuloDePieza(m);
        l.Rect(x0, -t / 2, x1, t / 2, P.Ladrillo, Color32.Transparente, 0, "mamposteria");

        for (var x = x0 + modulo; x < x1 - 1; x += modulo)
        {
            l.Linea(x, -t / 2, x, t / 2, P.Junta, 0.45, "juntas");
        }

        l.Linea(x0, t / 2, x1, t / 2, P.Junta, 0.9, "mamposteria-borde");
        l.Linea(x0, -t / 2, x1, -t / 2, P.Junta, 0.9, "mamposteria-borde");
    }

    /// <summary>El castillo en planta (de x0 a x0 + hc, de −bc/2 a bc/2): concreto, barras y su estribo con ganchos de 135°.</summary>
    private static void CastilloEnPlanta(LienzoDeDetalle l, MuroDeMamposteriaTipico m, double x0, double bc)
    {
        var hc = m.Hc;
        l.Rect(x0, -bc / 2, x0 + hc, bc / 2, P.Concreto, P.BordeConcreto, 0.9, "castillo");
        var db = m.DbCastillo;
        var c = GeometriaDeRefuerzo.RecubrimientoCastillo + (db / 2);
        var barras = BarrasDeCastillo(m.BarrasCastillo, hc, bc, c).Select(p => new P2(x0 + p.X, p.Y)).ToList();
        var esquinas = new[] { new P2(x0 + c, -(bc / 2) + c), new P2(x0 + hc - c, -(bc / 2) + c), new P2(x0 + hc - c, (bc / 2) - c), new P2(x0 + c, (bc / 2) - c) };
        var estribo = EstribosYGrapas.Estribo(esquinas.Select(p => (p, (double?)db)).ToList(), m.DbEstribo, EstribosYGrapas.GanchoDeCastillo(m.DbEstribo), giro: 1);
        l.Polilinea(estribo.Puntos, P.Estribo, Math.Max(0.8, m.DbEstribo * l.K * 0.55), "estribo-castillo");

        foreach (var b in barras)
        {
            l.Circulo(b.X, b.Y, db / 2, P.BarraSeccion, "barra-castillo", 1.2);
        }
    }

    /// <summary>Las barras de un castillo de hc × bc en planta: las esquinas, y las demas repartidas en las caras largas (cm, desde su esquina de abajo a la izquierda y el eje).</summary>
    private static List<P2> BarrasDeCastillo(int n, double hc, double bc, double c)
    {
        var res = new List<P2>
        {
            new(c, -(bc / 2) + c), new(hc - c, -(bc / 2) + c), new(hc - c, (bc / 2) - c), new(c, (bc / 2) - c),
        };

        if (n == 8)
        {
            res.AddRange(new[] { new P2(hc / 2, -(bc / 2) + c), new P2(hc / 2, (bc / 2) - c), new P2(c, 0), new P2(hc - c, 0) });
        }
        else if (n > 4)
        {
            // Por pares en las dos caras paralelas al muro (las que ve el alzado).
            var porCara = (int)Math.Ceiling(n / 2.0);

            for (var i = 1; i < porCara - 1; i++)
            {
                var x = c + ((hc - (2 * c)) * i / (porCara - 1));
                res.Add(new P2(x, -(bc / 2) + c));
                res.Add(new P2(x, (bc / 2) - c));
            }
        }

        return res.Take(Math.Max(4, n)).ToList();
    }

    /// <summary>
    /// El corte B-B en planta en la orilla del muro: el tabique, la malla sobre su cara con los alambres verticales
    /// cortados, el aplanado y la vuelta de la malla alrededor del castillo (4.2.6.3.3).
    /// </summary>
    private static DibujoDelRefuerzo PlantaDeLaMalla(MuroDeMamposteriaTipico m)
    {
        var (hc, bc, t) = (m.Hc, Math.Max(m.Bc, m.Espesor), m.Espesor);
        var s = m.SeparacionMalla;
        var rodeo = GeometriaDeRefuerzo.Rodeo(m);
        var visto = Math.Max(rodeo + 22 - hc, 50);
        var e = m.Aplanado;
        var rw = Math.Max(m.DbAlambre / 2, 0.15);
        var k = Math.Clamp(Math.Min(340 / (hc + visto + e), 120 / (bc + (2 * e))), 1.5, 7);
        var lt = (2 * hc) + m.Longitud;
        var xs = GeometriaDeRefuerzo.Alambres(lt, s).Where(x => x <= hc + visto - 1).ToList();
        var kf = GeometriaDeRefuerzo.CadaCuantosAlambres(s);
        var enElMuro = xs.Where(x => x > hc + 2).ToList();
        var xf = enElMuro.Count > 0 ? enElMuro[Math.Min(enElMuro.Count - 1, kf - 1)] + 1.2 : (double?)null;

        // El rotulo de la malla señala la cara pasando la cota de s (entre los dos primeros alambres del muro), para que su guia no la cruce.
        var xMalla = enElMuro.Count >= 3 ? Math.Min((enElMuro[1] + enElMuro[2]) / 2, hc + (0.75 * visto)) : hc + (0.42 * visto);
        var llamadas = new List<Llamada>
        {
            new(new P2(xMalla, (t / 2) + rw), new[] { $"Malla {m.Malla} sobre la cara", $"alambres de Ø {Mm(m.DbAlambre)} mm @ {Cm(s)}" }),
            new(new P2(hc + (0.9 * visto), (t / 2) + (e * 0.6)), new[] { "Aplanado de mortero tipo I", $"de {Cm(e * 10)} mm o más (6.5.4.1.5)" }),
            new(new P2(-rw, -bc / 4), new[] { "La malla rodea el borde del muro", m.Caras == 2 ? "en las dos caras (4.2.6.3.3)" : $"y sigue 2s = {Cm(rodeo)} o más en la otra cara (4.2.6.3.3)" }, Arriba: false),
            new(new P2(hc / 2, -(bc / 2) + 1), new[] { $"Castillo {Cm(m.Bc)} × {Cm(hc)}: {m.BarrasCastillo}{m.BarraCastillo}, E{m.EstriboCastillo}" }, Arriba: false),
        };

        if (xf is double xFijador)
        {
            llamadas.Add(new Llamada(new P2(xFijador, (t / 2) - 4), new[] { $"Fijador cada {kf} alambres, a {Cm(kf * s)}", "(no más de 45 cm, 4.2.6.3.2)" }, Arriba: false));
        }

        // A la derecha caben las dos cotas del espesor y del aplanado, con el texto «e = …» (que empieza 50 px
        // despues de la orilla del dibujo: ver las cotas de abajo); con 64 px fijos se cortaba.
        var izquierda = 52.0;
        var derecha = Math.Max(64.0, 50 + LienzoDeDetalle.Ancho("e = " + Cm(e)) + 6);
        var dibujo = izquierda + ((hc + visto + e) * k) + derecha;
        var ancho = Math.Max(dibujo, 470);
        var filas = new Filas(llamadas, x => izquierda + ((x + e) * k), ancho);
        var cotasArriba = 30.0;
        var cotasAbajo = m.Caras == 1 ? 26.0 : 6.0;
        var arriba = 8 + (filas.FilasArriba * Filas.Alto) + cotasArriba;
        var abajo = 10 + cotasAbajo + (filas.FilasAbajo * Filas.Alto);
        var lz = new LienzoDeDetalle(ancho, arriba + ((bc + (2 * e)) * k) + abajo, k, izquierda + (e * k), arriba + (((bc / 2) + e) * k));

        // El aplanado: en la cara de la malla, alrededor de la orilla y en la otra cara donde llega la vuelta (o en toda, con dos caras).
        var hastaAtras = m.Caras == 2 ? hc + visto : Math.Max(hc, rodeo) + 3;
        lz.Poligono(new[]
        {
            new P2(hc + visto, (t / 2) + e), new P2(hc, (t / 2) + e), new P2(hc, (bc / 2) + e), new P2(-e, (bc / 2) + e), new P2(-e, -(bc / 2) - e),
            new P2(Math.Min(hc, hastaAtras), -(bc / 2) - e), new P2(Math.Min(hc, hastaAtras), -(t / 2) - e), new P2(hastaAtras, -(t / 2) - e), new P2(hastaAtras, -(t / 2)),
            new P2(hc, -(t / 2)), new P2(hc, -(bc / 2)), new P2(0, -(bc / 2)), new P2(0, bc / 2), new P2(hc, bc / 2), new P2(hc, t / 2), new P2(hc + visto, t / 2),
        }, P.Mortero, P.BordeMortero, 0.7, "aplanado");

        ParedEnPlanta(lz, m, hc, hc + visto, t);
        CastilloEnPlanta(lz, m, 0, bc);
        lz.CorteVertical(hc + visto, (t / 2) + e + 2, -(t / 2) - 2);

        // La malla: su linea por la cara (por fuera del tabique y del castillo), la vuelta y sus alambres verticales cortados.
        var grosor = Math.Max(0.9, m.DbAlambre * k);
        var frente = new List<P2> { new(hc + visto, (t / 2) + rw), new(hc, (t / 2) + rw), new(hc, (bc / 2) + rw), new(-rw, (bc / 2) + rw), new(-rw, -(bc / 2) - rw) };
        var vuelta = m.Caras == 2 ? hc + visto : Math.Max(rodeo, 0);

        if (vuelta > hc)
        {
            frente.AddRange(new[] { new P2(hc, -(bc / 2) - rw), new P2(hc, -(t / 2) - rw), new P2(vuelta, -(t / 2) - rw) });
        }
        else
        {
            frente.Add(new P2(vuelta, -(bc / 2) - rw));
        }

        lz.Polilinea(frente, P.Horizontal, grosor, "malla-planta");

        if (m.Caras == 2)
        {
            // La de la otra cara tambien rodea la orilla y regresa por esta.
            lz.Polilinea(new[]
            {
                new P2(hc + visto, -(t / 2) - (3 * rw)), new P2(hc, -(t / 2) - (3 * rw)), new P2(hc, -(bc / 2) - (3 * rw)), new P2(-(3 * rw), -(bc / 2) - (3 * rw)),
                new P2(-(3 * rw), (bc / 2) + (3 * rw)), new P2(Math.Min(hc, rodeo), (bc / 2) + (3 * rw)),
            }, P.Horizontal, grosor, "malla-planta");
        }

        // Los alambres verticales, cortados: puntos negros como las barras cortadas de las secciones.
        foreach (var x in xs)
        {
            var y = x <= hc ? (bc / 2) + rw : (t / 2) + rw;
            lz.Circulo(x, y, rw * 1.3, P.BarraSeccion, "alambre-corte", 1.7);
        }

        // Un fijador (de 50 mm o mas) a traves de la malla, hacia el tabique.
        if (xf is double xFij)
        {
            lz.Linea(xFij, (t / 2) + (2 * rw), xFij, (t / 2) - 5, P.Fijador, 1.3, "fijador");
        }

        // Cotas: la separacion de los alambres arriba, el espesor y el aplanado a la derecha, la vuelta abajo, bc a la izquierda.
        if (enElMuro.Count >= 2)
        {
            lz.CotaHorizontal(enElMuro[0], enElMuro[1], lz.Y((t / 2) + e) - 14, "s = " + Cm(s), haciaArriba: false);
        }

        var xd = lz.X(hc + visto) + 12;
        lz.CotaVertical(-t / 2, t / 2, xd, Cm(t), textoALaDerecha: true);
        lz.CotaVertical(t / 2, (t / 2) + e, xd + 28, "e = " + Cm(e), textoALaDerecha: true);
        lz.CotaVertical(-bc / 2, bc / 2, lz.X(-e) - 12, Cm(bc), textoALaDerecha: false);

        if (m.Caras == 1)
        {
            lz.CotaHorizontal(0, rodeo, lz.Y(-(t / 2) - e) + 14, "2s = " + Cm(rodeo), haciaArriba: true);
        }

        filas.Dibujar(lz, lz.Y((bc / 2) + e) - cotasArriba - 6, lz.Y(-(bc / 2) - e) + cotasAbajo + 10);
        return new DibujoDelRefuerzo("Corte B-B (planta) · tabique, malla y aplanado", lz.Escena,
            $"Planta de la orilla del muro: {Capital(m.Material).ToLowerInvariant()} de {Cm(t)} cm, malla {m.Malla} en {(m.Caras == 2 ? "las dos caras" : "una cara")} con su vuelta alrededor del castillo y aplanado de {Cm(e)} cm.");
    }

    // ================================================================ las llamadas (rotulos con su linea guia)

    /// <summary>Un rotulo: el punto que señala (cm) y sus renglones (el primero en negritas).</summary>
    /// <param name="Arriba">En los dibujos anchos (las plantas), si va en las filas de arriba; si no, en las de abajo.</param>
    private sealed record Llamada(P2 Punto, string[] Lineas, Color32? Color = null, bool Arriba = true);

    /// <summary>
    /// Donde van los rotulos de un dibujo ancho: en filas arriba y abajo del dibujo, cada uno junto a lo que señala (a su
    /// derecha o, si no cabe, a su izquierda) y, si se encima con otro de su fila, en la fila siguiente (como los rotulos
    /// del alzado de STRUCTURAL DESIGN). La linea guia de un rotulo de una fila lejana pasa por las filas de mas cerca: no
    /// debe cruzar sus textos. Por eso un rotulo no se pone encima de la guia de otro que falta, y se prueban dos ordenes
    /// (de izquierda a derecha y de derecha a izquierda): se queda el que no cruza ninguno (o el que cruza menos), con
    /// menos filas.
    /// </summary>
    private sealed class Filas
    {
        public const double Alto = (2 * Renglon) + 8;

        private readonly List<(Llamada C, double X0, double X1, int Fila, bool AlaIzquierda)> _lugares = new();

        /// <param name="xPx">Donde cae en el lienzo la x de un punto (cm), px.</param>
        /// <param name="ancho">El ancho del lienzo, px.</param>
        public Filas(IEnumerable<Llamada> llamadas, Func<double, double> xPx, double ancho)
        {
            foreach (var arriba in new[] { true, false })
            {
                var grupo = llamadas.Where(c => c.Arriba == arriba).ToList();
                var mejor = new[] { grupo.OrderBy(c => c.Punto.X).ToList(), grupo.OrderByDescending(c => c.Punto.X).ToList() }
                    .Select(orden => Colocar(orden, xPx, ancho))
                    .OrderBy(r => r.Cruces).ThenBy(r => r.Filas).First();
                _lugares.AddRange(mejor.Lugares);

                if (arriba)
                {
                    FilasArriba = mejor.Filas;
                }
                else
                {
                    FilasAbajo = mejor.Filas;
                }
            }
        }

        /// <summary>
        /// Los rotulos en ese orden, cada uno en la primera fila y el primer lado donde no se encima con otro, su guia no
        /// cruza textos ni la de otro el suyo, y no tapa la guia de uno que falta; si no hay, sin lo ultimo; y si tampoco,
        /// en la primera fila donde no se encima (y se cuenta el cruce).
        /// </summary>
        private static (List<(Llamada C, double X0, double X1, int Fila, bool AlaIzquierda)> Lugares, int Filas, int Cruces) Colocar(
            List<Llamada> orden, Func<double, double> xPx, double ancho)
        {
            var filas = new List<List<(double A, double B, double Guia)>>();
            var lugares = new List<(Llamada C, double X0, double X1, int Fila, bool AlaIzquierda)>();
            var guias = orden.Select(c => xPx(c.Punto.X)).ToList();
            var cruces = 0;

            for (var k = 0; k < orden.Count; k++)
            {
                var c = orden[k];
                var w = c.Lineas.Select((t, i) => LienzoDeDetalle.Ancho(t, LienzoDeDetalle.Letra, i == 0)).Max() + 4;
                var g = guias[k];
                var lados = new[] { (X0: Math.Clamp(g - 12, 4, Math.Max(4, ancho - w - 4)), AlaIzquierda: false), (X0: Math.Clamp(g + 12 - w, 4, Math.Max(4, ancho - w - 4)), AlaIzquierda: true) };

                bool Encima(int f, double x0) => f < filas.Count && filas[f].Any(o => x0 < o.B + 14 && x0 + w > o.A - 14);

                // Su guia cruzaria el texto de uno de las filas de mas cerca, o la de uno de mas lejos el suyo.
                bool Cruza(int f, double x0) => filas.Take(f).Any(fila => fila.Any(o => g > o.A - 3 && g < o.B + 3))
                                                || filas.Skip(f + 1).Any(fila => fila.Any(o => o.Guia > x0 - 3 && o.Guia < x0 + w + 3));

                // Taparia la guia de uno que falta (que ira en esta fila o en una mas lejos).
                bool Tapa(double x0) => guias.Skip(k + 1).Any(x => x > x0 - 3 && x < x0 + w + 3);

                (int Fila, double X0, bool AlaIzquierda)? lugar = null;

                foreach (var conTapa in new[] { true, false })
                {
                    for (var f = 0; f <= filas.Count && lugar is null; f++)
                    {
                        foreach (var (x0, izquierda) in lados)
                        {
                            if (!Encima(f, x0) && !Cruza(f, x0) && !(conTapa && Tapa(x0)))
                            {
                                lugar = (f, x0, izquierda);
                                break;
                            }
                        }
                    }

                    if (lugar is not null)
                    {
                        break;
                    }
                }

                if (lugar is null)
                {
                    cruces++;
                    var f = 0;

                    while (Encima(f, lados[0].X0))
                    {
                        f++;
                    }

                    lugar = (f, lados[0].X0, false);
                }

                var (fila, x, alaIzquierda) = lugar.Value;

                if (fila == filas.Count)
                {
                    filas.Add(new List<(double, double, double)>());
                }

                filas[fila].Add((x, x + w, g));
                lugares.Add((c, x, x + w, fila, alaIzquierda));
            }

            return (lugares, filas.Count, cruces);
        }

        public int FilasArriba { get; }

        public int FilasAbajo { get; }

        /// <summary>
        /// Los dibuja: las filas de arriba por encima de <paramref name="yArriba"/> (px, la primera junto a el) y las de abajo
        /// por debajo de <paramref name="yAbajo"/>, con su linea guia hasta lo que señalan.
        /// </summary>
        public void Dibujar(LienzoDeDetalle l, double yArriba, double yAbajo)
        {
            foreach (var (c, x0, x1, f, alaIzquierda) in _lugares)
            {
                var n = c.Lineas.Length;
                var xGuia = alaIzquierda ? x1 - 10 : x0 + 6;
                double y0;

                if (c.Arriba)
                {
                    var pie = yArriba - (f * Alto);
                    y0 = pie - (n * Renglon);
                    Guia(l, c, xGuia, pie + 1);
                }
                else
                {
                    y0 = yAbajo + (f * Alto);
                    Guia(l, c, xGuia, y0 - 1);
                }

                for (var j = 0; j < n; j++)
                {
                    l.Texto(x0, y0 + (j * Renglon) + (Renglon / 2), c.Lineas[j], c.Color ?? (j == 0 ? P.Texto : P.Tenue), LienzoDeDetalle.Letra,
                        AlineacionHorizontal.Izquierda, AlineacionVertical.Centro, negrita: j == 0);
                }
            }
        }

        private static void Guia(LienzoDeDetalle l, Llamada c, double x, double y)
        {
            var (px, py) = (l.X(c.Punto.X), l.Y(c.Punto.Y));
            l.PolilineaPx(new[] { new Punto2D(px, py), new Punto2D(px, y), new Punto2D(x, y) }, P.Tenue, 0.6, "guias");
            l.CirculoPx(px, py, 1.6, P.Tenue, "guias");
        }
    }

    /// <summary>
    /// Los rotulos en una columna a la derecha del dibujo (en <paramref name="xTexto"/>, px), cada uno a la altura de lo
    /// que señala o justo abajo del anterior, con su linea guia y un punto en lo señalado (las llamadas de STRUCTURAL DESIGN).
    /// </summary>
    private static void Llamadas(LienzoDeDetalle l, List<Llamada> llamadas, double xTexto, double yMin, double yMax)
    {
        var orden = llamadas.OrderBy(c => l.Y(c.Punto.Y)).ToList();
        var ys = new double[orden.Count];
        var siguiente = yMin;

        for (var i = 0; i < orden.Count; i++)
        {
            var alto = orden[i].Lineas.Length * Renglon;
            ys[i] = Math.Max(siguiente, l.Y(orden[i].Punto.Y) - (Renglon / 2));
            siguiente = ys[i] + alto + 6;
        }

        // Si la columna se sale por abajo, todo sube lo que falte (sin pasar de arriba).
        var sobra = siguiente - 6 - yMax;

        if (sobra > 0)
        {
            for (var i = orden.Count - 1; i >= 0; i--)
            {
                var tope = i == 0 ? yMin : ys[i - 1] + (orden[i - 1].Lineas.Length * Renglon) + 6;
                ys[i] = Math.Max(tope, ys[i] - sobra);
            }
        }

        for (var i = 0; i < orden.Count; i++)
        {
            var c = orden[i];
            var (px, py) = (l.X(c.Punto.X), l.Y(c.Punto.Y));
            var yTexto = ys[i] + (Renglon / 2);
            l.PolilineaPx(new[] { new Punto2D(px, py), new Punto2D(xTexto - 10, yTexto), new Punto2D(xTexto - 4, yTexto) }, P.Tenue, 0.6, "guias");
            l.CirculoPx(px, py, 1.6, P.Tenue, "guias");

            for (var j = 0; j < c.Lineas.Length; j++)
            {
                l.Texto(xTexto, ys[i] + (j * Renglon) + (Renglon / 2), c.Lineas[j], c.Color ?? (j == 0 ? P.Texto : P.Tenue), LienzoDeDetalle.Letra,
                    AlineacionHorizontal.Izquierda, AlineacionVertical.Centro, negrita: j == 0);
            }
        }
    }

    // ================================================================ formatos

    private static string Cm(double v) => LienzoDeDetalle.Cm(v);

    private static string N2(double v) => LienzoDeDetalle.N2(v);

    /// <summary>Un diametro en mm desde cm: «6.4».</summary>
    private static string Mm(double cm) => LienzoDeDetalle.Cm(cm * 10);

    /// <summary>Un esfuerzo: «6 000».</summary>
    private static string Kg(double v) => Math.Round(v).ToString("#,0", LienzoDeDetalle.Inv).Replace(",", " ", StringComparison.Ordinal);

    private static string Cuantas(int n, string que) => que == "por junta"
        ? (n == 1 ? "1 por junta" : $"{n} por junta")
        : $"{n} {que}{(n == 1 ? string.Empty : "s")}";

    /// <summary>«TABIQUE» → «Tabique».</summary>
    private static string Capital(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..].ToLowerInvariant();
}
