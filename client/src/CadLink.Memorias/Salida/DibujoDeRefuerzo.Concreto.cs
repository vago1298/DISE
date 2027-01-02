using CadLink.Diseno.Graficos;
using CadLink.Memorias.Calculo;
using P = CadLink.Memorias.Salida.PaletaDeRefuerzo;

namespace CadLink.Memorias.Salida;

// ============================================================================
//  LOS DIBUJOS DEL MURO DE CONCRETO ARMADO (el libro «MUROS DE CONCRETO ARMADO - NTC 2023»)
//
//  La seccion en planta completa, el detalle de un elemento de borde y el alzado del entrepiso de la
//  base, con las varillas de la hoja (_ARMADO) y el arreglo de estribos y grapas que revisa la hoja
//  (GeometriaDeRefuerzo: el de ArregloDeBorde). Los estribos y las grapas con la figura de las
//  secciones de STRUCTURAL DESIGN (EstribosYGrapas: ramas tangentes a las barras, dobleces y ganchos de
//  135° con el tramo recto de la tabla 14.3.2 de la NTC-Concreto): los estribos en azul (los encadenados
//  son juntos el estribo perimetral del borde; el verde queda para el refuerzo horizontal, como en los
//  muros de mamposteria), las grapas en naranja y las barras en negro. Las horizontales del alma, por fuera de
//  las verticales, entran al elemento de borde con un doblez de 1:6 para pasar por dentro de sus
//  barras y terminan con doblez a 90° contra el estribo de la orilla (8.7.7.4.k); sin elementos de
//  borde, terminan con doblez a 90° en la orilla (8.7.7.5.a), si la hoja lo pide.
//
//  Adaptado de desktop_app/src/components/views/MuroView.tsx (la seccion), AlzadoMuro.tsx (el alzado),
//  lib/piezasMuro.ts y lib/mallaHorizontalMuro.ts de STRUCTURAL DESIGN (© 2026 Luis Maldonado de la
//  Torre, licencia MIT; ver AGRADECIMIENTOS.md).
// ============================================================================

public static partial class DibujoDeRefuerzo
{
    /// <summary>Lo que se ve de la cimentacion bajo el muro, cm (su espesor no lo trae la hoja).</summary>
    private const double Cimentacion = 40;

    /// <summary>El tramo del muro que sigue arriba del entrepiso, cortado, cm.</summary>
    private const double TramoDeArriba = 30;

    private static LaminaDeRefuerzo LaminaDeConcreto(MuroDeConcretoArmado m)
    {
        var dibujos = new List<DibujoDelRefuerzo> { PlantaDelMuro(m), DetalleDelBorde(m), AlzadoDelMuro(m) };
        var notas = new List<NotaDelRefuerzo>();

        if (m.Bordes)
        {
            notas.Add(new NotaDelRefuerzo(
                $"Elementos de borde de {Cm(m.Lb)} × {Cm(m.Espesor)} cm en los dos extremos con {m.BarrasPorBorde}{m.BarraBorde}" +
                (m.Se > 0 ? $" y {m.Encadenados} {(m.Encadenados == 1 ? "estribo cerrado" : "estribos cerrados encadenados")} {m.Estribo} @ {Cm(m.Se)} cm" +
                            (m.Encadenados > 1 ? ", cada uno traslapado con el siguiente en un vano (8.7.7.4.f)" : string.Empty) : " sin estribos") +
                (m.GrapasEspesor + m.GrapasLargo > 0 ? $"; grapas de 135°: {m.GrapasEspesor} en el espesor y {m.GrapasLargo} a lo largo" : string.Empty) + ".",
                string.Empty));
        }

        notas.Add(new NotaDelRefuerzo(
            $"Malla del alma en {m.Capas} {(m.Capas == 1 ? "capa, al centro del espesor" : "capas, junto a cada cara")} (6.5.7.1.3): verticales {m.Vertical} @ {Cm(m.Sv)} cm y " +
            $"horizontales {m.Horizontal} @ {Cm(m.Sh)} cm, por fuera de las verticales.", string.Empty));
        notas.Add(new NotaDelRefuerzo(
            m.Bordes
                ? "Las horizontales del alma entran al elemento de borde y se anclan en su núcleo con doblez estándar a 90°, contra el estribo de la orilla (8.7.7.4.k)."
                : m.Gancho
                    ? "Las horizontales terminan en la orilla con doblez estándar que abraza las verticales de la orilla (8.7.7.5.a)."
                    : "Las horizontales terminan rectas en la orilla (la hoja dice que no llevan doblez).",
            string.Empty));

        if (m.GrapasAlma && m.Capas == 2)
        {
            notas.Add(new NotaDelRefuerzo($"Grapas de 135° en las verticales del alma, @ {Cm(m.SGrapas)} cm en la altura (8.7.7.4.i).", string.Empty));
        }

        notas.Add(new NotaDelRefuerzo(
            $"Recubrimiento libre de {Cm(m.Recubrimiento)} cm a la barra más exterior. Las revisiones (cuantías, separaciones, estribos del borde, anclaje) las hace la hoja MURO; " +
            "el libro no tiene malla electrosoldada.", string.Empty));
        return new LaminaDeRefuerzo("concreto", "Refuerzo del muro de concreto armado (NTC-Concreto 2023)", dibujos, notas);
    }

    // ---------------------------------------------------------------- las piezas en planta (cm)

    /// <summary>Una pieza transversal en planta con su color: el estribo de la orilla, los demas o una grapa.</summary>
    private sealed record PiezaEnPlanta(PiezaTransversal Pieza, Color32 Color, string Capa);

    /// <summary>Los estribos y grapas de los dos elementos de borde (el derecho, el espejo del izquierdo).</summary>
    private static List<PiezaEnPlanta> PiezasDeLosBordes(MuroDeConcretoArmado m)
    {
        var res = new List<PiezaEnPlanta>();

        if (!m.Bordes || !(m.Se > 0))
        {
            return res;
        }

        var (cols, filas) = GeometriaDeRefuerzo.BarrasDelBorde(m);

        if (cols.Count < 2 || filas.Count < 2)
        {
            return res;
        }

        // El lado mayor del elemento: a lo largo del muro si Lb ≥ t (_ARMADO, «Lado mayor a lo largo de x»).
        var largoEnX = m.Lb >= m.Espesor;
        var largo = largoEnX ? cols : filas;
        var corto = largoEnX ? filas : cols;
        var cadena = GeometriaDeRefuerzo.EstribosEncadenados(largo.Count, m.Encadenados);
        var gancho = EstribosYGrapas.GanchoDeConcreto(m.DbEstribo);
        var de = m.DbEstribo;
        var db = m.DbBorde;

        // Las grapas: las que cruzan el espesor (paralelas a y) y las que van a lo largo (paralelas a x).
        var enX = largoEnX ? GeometriaDeRefuerzo.ColumnasConGrapa(cols, cadena, m.GrapasEspesor) : GeometriaDeRefuerzo.FilasConGrapa(cols.Count, m.GrapasEspesor);
        var enY = largoEnX ? GeometriaDeRefuerzo.FilasConGrapa(filas.Count, m.GrapasLargo) : GeometriaDeRefuerzo.ColumnasConGrapa(filas, cadena, m.GrapasLargo);

        foreach (var espejo in new[] { false, true })
        {
            P2 Q(double x, double y) => new(espejo ? m.Lw - x : x, y);

            for (var h = 0; h < cadena.Count; h++)
            {
                var (i, j) = cadena[h];
                var esquinas = largoEnX
                    ? new[] { Q(cols[i], filas[0]), Q(cols[j], filas[0]), Q(cols[j], filas[^1]), Q(cols[i], filas[^1]) }
                    : new[] { Q(cols[0], filas[i]), Q(cols[^1], filas[i]), Q(cols[^1], filas[j]), Q(cols[0], filas[j]) };
                var e = EstribosYGrapas.Estribo(esquinas.Select(p => (p, (double?)db)).ToList(), de, gancho, giro: h * 2);
                // Todos en azul: los encadenados juntos son el estribo perimetral del borde (el verde es del refuerzo horizontal).
                res.Add(new PiezaEnPlanta(e, P.Estribo, "estribo-borde"));
            }

            foreach (var c in enX)
            {
                res.Add(new PiezaEnPlanta(EstribosYGrapas.Grapa(Q(cols[c], filas[0]), db, Q(cols[c], filas[^1]), db, de, gancho), P.Grapa, "grapa-borde"));
            }

            foreach (var r in enY)
            {
                res.Add(new PiezaEnPlanta(EstribosYGrapas.Grapa(Q(cols[0], filas[r]), db, Q(cols[^1], filas[r]), db, de, gancho), P.Grapa, "grapa-borde"));
            }
        }

        return res;
    }

    /// <summary>Las grapas de las verticales del alma (de cada par de verticales que se enfrentan a traves del espesor).</summary>
    private static List<PiezaEnPlanta> GrapasDelAlma(MuroDeConcretoArmado m)
    {
        var res = new List<PiezaEnPlanta>();

        if (!m.GrapasAlma || m.Capas < 2)
        {
            return res;
        }

        var gancho = EstribosYGrapas.GanchoDeConcreto(m.DbEstribo);

        foreach (var g in m.Varillas.Where(v => !v.DeBorde).GroupBy(v => Math.Round(v.X, 1)))
        {
            var par = g.OrderBy(v => v.Y).ToList();

            if (par.Count >= 2)
            {
                res.Add(new PiezaEnPlanta(EstribosYGrapas.Grapa(new P2(par[0].X, par[0].Y), par[0].Db, new P2(par[^1].X, par[^1].Y), par[^1].Db, m.DbEstribo, gancho),
                    P.Grapa, "grapa-alma"));
            }
        }

        return res;
    }

    /// <summary>
    /// El recorrido de cada horizontal del alma en planta (cm): por fuera de las verticales, con el doblez de 1:6 al entrar
    /// al elemento de borde y su doblez a 90° contra el estribo de la orilla; sin bordes, recta hasta la orilla con su doblez.
    /// </summary>
    private static List<List<P2>> HorizontalesEnPlanta(MuroDeConcretoArmado m)
    {
        var res = new List<List<P2>>();
        var (t, rec, dh, lw) = (m.Espesor, m.Recubrimiento, m.DbHorizontal, m.Lw);
        var (cols, filas) = GeometriaDeRefuerzo.BarrasDelBorde(m);
        var caras = m.Capas >= 2 ? new[] { 1, -1 } : new[] { 1 };

        foreach (var s in caras)
        {
            // y de la barra en el alma: junto a la cara (dos capas) o junto a la vertical del centro (una capa).
            var yAlma = m.Capas >= 2
                ? (s > 0 ? rec + (dh / 2) : t - rec - (dh / 2))
                : (t / 2) - ((m.DbVertical + dh) / 2);
            var hacia = m.Capas >= 2 ? s : 1;
            var pts = new List<P2>();

            if (m.Bordes && filas.Count >= 2)
            {
                // Por dentro de las barras del borde de esta cara, tangente a ellas.
                var fila = s > 0 ? filas[0] : filas[^1];
                var yNucleo = m.Capas >= 2 ? fila + (s * ((m.DbBorde + dh) / 2)) : yAlma;
                var g = 6 * Math.Abs(yNucleo - yAlma);
                g = Math.Min(g, Math.Max(0, (lw - (2 * m.Lb)) / 2));
                var xFin = rec + (m.Se > 0 ? m.DbEstribo : 0) + (dh / 2);
                var cola = Cola(m, yNucleo, hacia);
                pts.Add(new P2(xFin, yNucleo + (hacia * cola)));
                pts.Add(new P2(xFin, yNucleo));
                pts.Add(new P2(m.Lb, yNucleo));
                pts.Add(new P2(m.Lb + g, yAlma));
                pts.Add(new P2(lw - m.Lb - g, yAlma));
                pts.Add(new P2(lw - m.Lb, yNucleo));
                pts.Add(new P2(lw - xFin, yNucleo));
                pts.Add(new P2(lw - xFin, yNucleo + (hacia * cola)));
            }
            else
            {
                var xFin = rec + (dh / 2);
                var cola = m.Gancho ? Cola(m, yAlma, hacia) : 0;

                if (cola > 0.3)
                {
                    pts.Add(new P2(xFin, yAlma + (hacia * cola)));
                }

                pts.Add(new P2(xFin, yAlma));
                pts.Add(new P2(lw - xFin, yAlma));

                if (cola > 0.3)
                {
                    pts.Add(new P2(lw - xFin, yAlma + (hacia * cola)));
                }
            }

            res.Add(pts);
        }

        return res;
    }

    /// <summary>
    /// El tramo recto del doblez a 90° de una horizontal (12 db, tabla 14.3.1), recortado para no tocar al de la otra cara
    /// (con dos capas, hasta 2 db antes del centro) ni salir del muro.
    /// </summary>
    private static double Cola(MuroDeConcretoArmado m, double y, int hacia)
    {
        var dh = m.DbHorizontal;
        var hasta = m.Capas >= 2 ? Math.Abs((m.Espesor / 2) - y) - dh : (hacia > 0 ? m.Espesor - m.Recubrimiento - y : y - m.Recubrimiento) - (dh / 2);
        return Math.Max(0, Math.Min(12 * dh, hasta));
    }

    // ---------------------------------------------------------------- la seccion en planta y su detalle

    private static DibujoDelRefuerzo PlantaDelMuro(MuroDeConcretoArmado m)
    {
        var (lw, t) = (m.Lw, m.Espesor);
        var k = Math.Clamp(Math.Min(860 / lw, 120 / t), 0.4, 5);
        var lz = new LienzoDeDetalle(56 + (lw * k) + 20, 18 + (t * k) + 52, k, 56, 18 + (t * k));
        SeccionDeConcreto(lz, m, lw);

        var fila = lz.Y(0) + 16;

        if (m.Bordes)
        {
            lz.CotaHorizontal(0, m.Lb, fila, Cm(m.Lb), true, 0);
            lz.CotaHorizontal(m.Lb, lw - m.Lb, fila, Cm(lw - (2 * m.Lb)), true, 1);
            lz.CotaHorizontal(lw - m.Lb, lw, fila, Cm(m.Lb), true, 2);
            fila += 18;
        }

        lz.CotaHorizontal(0, lw, fila, "Lw = " + Cm(lw), true, 0);
        lz.CotaVertical(0, t, lz.X(0) - 14, Cm(t), textoALaDerecha: false);
        return new DibujoDelRefuerzo("Sección del muro (planta)", lz.Escena,
            $"Sección en planta del muro de {Cm(lw)} × {Cm(t)} cm: {m.Varillas.Count} varillas" + (m.Bordes ? $", elementos de borde de {Cm(m.Lb)} cm con sus estribos" : string.Empty) + ".");
    }

    private static DibujoDelRefuerzo DetalleDelBorde(MuroDeConcretoArmado m)
    {
        var (lw, t) = (m.Lw, m.Espesor);
        var lb = m.Bordes ? m.Lb : 0;
        var extra = Math.Min(Math.Max(2 * m.Sv, 25), Math.Max(10, (lw / 2) - lb));
        var hasta = Math.Min(lw, lb + extra);
        var k = Math.Clamp(Math.Min(330 / hasta, 150 / t), 1.5, 9);
        var (cols, filas) = GeometriaDeRefuerzo.BarrasDelBorde(m);
        var llamadas = new List<Llamada>();
        var bordes = m.Varillas.Where(v => v.DeBorde && v.X < hasta).ToList();
        var malla = m.Varillas.Where(v => !v.DeBorde && v.X < hasta).ToList();

        if (bordes.Count > 0)
        {
            var b = bordes.Where(v => v.Y < t / 2).MinBy(v => v.X) ?? bordes[0];
            llamadas.Add(new Llamada(new P2(b.X, b.Y), new[] { $"{m.BarrasPorBorde}{m.BarraBorde} en el elemento de borde", $"a {Cm(m.CentroBorde)} cm de las caras (al centro)" }, Arriba: false));
        }

        if (m.Bordes && m.Se > 0 && cols.Count >= 2)
        {
            llamadas.Add(new Llamada(new P2(cols[Math.Min(1, cols.Count - 1)], filas[^1] + (m.DbBorde / 2) + (m.DbEstribo / 2)), new[]
            {
                $"{m.Encadenados} {(m.Encadenados == 1 ? "estribo" : "estribos encadenados")} {m.Estribo} @ {Cm(m.Se)}", "ganchos de 135° (tabla 14.3.2)",
            }));
        }

        if (malla.Count > 0)
        {
            var v = malla.MinBy(x => Math.Abs(x.X - (hasta - (extra / 2))))!;
            llamadas.Add(new Llamada(new P2(v.X, v.Y), new[] { $"Vertical {m.Vertical} @ {Cm(m.Sv)}", $"{m.Capas} {(m.Capas == 1 ? "capa" : "capas")}" }, Arriba: v.Y > t / 2));
        }

        var horizontales = HorizontalesEnPlanta(m);

        if (horizontales.Count > 0)
        {
            var h = horizontales[^1];
            var punto = h.Count > 3 ? h[3] : h[^1];
            llamadas.Add(new Llamada(new P2(Math.Min(punto.X, hasta - 1), punto.Y), new[]
            {
                $"Horizontal {m.Horizontal} @ {Cm(m.Sh)}", m.Bordes ? "doblez 1:6 y a 90° en el núcleo" : m.Gancho ? "doblez a 90° en la orilla" : "recta hasta la orilla",
            }));
        }

        if (m.GrapasEspesor + m.GrapasLargo > 0 || (m.GrapasAlma && m.Capas == 2))
        {
            var g = PiezasDeLosBordes(m).Concat(GrapasDelAlma(m)).FirstOrDefault(p => p.Capa.StartsWith("grapa", StringComparison.Ordinal) && p.Pieza.Puntos.All(q => q.X < hasta));

            if (g is not null)
            {
                var q = g.Pieza.Puntos[g.Pieza.Puntos.Count / 2];
                llamadas.Add(new Llamada(q, new[] { $"Grapa {m.Estribo} con ganchos de 135°" }));
            }
        }

        var izquierda = 44.0;
        var ancho = Math.Max(izquierda + (hasta * k) + 24, 470);
        var rotulos = new Filas(llamadas, x => izquierda + (x * k), ancho);
        var arriba = 8 + (rotulos.FilasArriba * Filas.Alto) + 34;
        var abajo = 10 + 24 + (rotulos.FilasAbajo * Filas.Alto);
        var lz = new LienzoDeDetalle(ancho, arriba + (t * k) + abajo, k, izquierda, arriba + (t * k));
        SeccionDeConcreto(lz, m, hasta);
        lz.CorteVertical(hasta, -2, t + 2);

        if (m.Bordes)
        {
            lz.CotaHorizontal(0, m.Lb, lz.Y(t) - 16, "Lb = " + Cm(m.Lb), haciaArriba: false);
        }

        // Abajo, la separacion de las columnas de barras del borde (o de las verticales, sin bordes).
        var xs = m.Bordes ? cols.Where(x => x < hasta).ToList() : GeometriaDeRefuerzo.Distintas(malla.Select(v => v.X)).Where(x => x < hasta).Take(4).ToList();

        for (var i = 0; i + 1 < xs.Count; i++)
        {
            lz.CotaHorizontal(xs[i], xs[i + 1], lz.Y(0) + 16, Cm(xs[i + 1] - xs[i]), true, i);
        }

        lz.CotaVertical(0, t, lz.X(0) - 14, Cm(t), textoALaDerecha: false);
        rotulos.Dibujar(lz, lz.Y(t) - 34 - 6, lz.Y(0) + 24 + 10);
        return new DibujoDelRefuerzo(m.Bordes ? "Detalle del elemento de borde" : "Detalle de la orilla del muro", lz.Escena,
            m.Bordes
                ? $"Elemento de borde de {Cm(m.Lb)} × {Cm(t)} cm: {m.BarrasPorBorde}{m.BarraBorde}, {m.Encadenados} estribos {m.Estribo} @ {Cm(m.Se)} encadenados y las horizontales ancladas en su núcleo."
                : $"Orilla del muro de {Cm(t)} cm: verticales {m.Vertical} @ {Cm(m.Sv)} y horizontales {m.Horizontal} @ {Cm(m.Sh)}.");
    }

    /// <summary>La seccion en planta de x = 0 a <paramref name="hasta"/> (cm): concreto, zonas de borde, horizontales, estribos, grapas y barras.</summary>
    private static void SeccionDeConcreto(LienzoDeDetalle l, MuroDeConcretoArmado m, double hasta)
    {
        var (lw, t) = (m.Lw, m.Espesor);
        l.Rect(0, 0, hasta, t, P.Concreto, Color32.Transparente, 0, "concreto");
        l.Linea(0, 0, hasta, 0, P.BordeConcreto, 0.9, "bordes");
        l.Linea(0, t, hasta, t, P.BordeConcreto, 0.9, "bordes");
        l.Linea(0, 0, 0, t, P.BordeConcreto, 0.9, "bordes");

        if (hasta >= lw - 1e-6)
        {
            l.Linea(lw, 0, lw, t, P.BordeConcreto, 0.9, "bordes");
        }

        // Las zonas de borde, a trazos.
        if (m.Bordes)
        {
            foreach (var (a, b) in new[] { (0.0, m.Lb), (lw - m.Lb, lw) })
            {
                if (a >= hasta)
                {
                    continue;
                }

                var bb = Math.Min(b, hasta);
                l.Linea(a, 0, bb, 0, P.BordeConcreto, 0.8, "zona-borde", punteada: true);
                l.Linea(a, t, bb, t, P.BordeConcreto, 0.8, "zona-borde", punteada: true);

                foreach (var x in new[] { a, b }.Where(x => x > 0.01 && x < lw - 0.01 && x <= hasta))
                {
                    l.Linea(x, 0, x, t, P.BordeConcreto, 0.8, "zona-borde", punteada: true);
                }
            }
        }

        var grosorH = Math.Max(0.8, m.DbHorizontal * l.K * 0.8);

        foreach (var h in HorizontalesEnPlanta(m))
        {
            l.Polilinea(Recortar(h, hasta), P.Horizontal, grosorH, "horizontal");
        }

        foreach (var p in PiezasDeLosBordes(m).Concat(GrapasDelAlma(m)))
        {
            if (p.Pieza.Puntos.All(q => q.X <= hasta + 0.01))
            {
                l.Polilinea(p.Pieza.Puntos, p.Color, Math.Max(0.5, p.Pieza.Diametro * l.K * 0.55), p.Capa);
            }
        }

        foreach (var v in m.Varillas.Where(v => v.X <= hasta + 0.01))
        {
            l.Circulo(v.X, v.Y, v.Db / 2, P.BarraSeccion, v.DeBorde ? "barra-borde" : "barra-malla", 0.9);
        }
    }

    /// <summary>La polilinea hasta x = <paramref name="hasta"/> (el corte del detalle).</summary>
    private static List<P2> Recortar(List<P2> pts, double hasta)
    {
        var res = new List<P2>();

        for (var i = 0; i < pts.Count; i++)
        {
            var p = pts[i];

            if (p.X <= hasta + 1e-9)
            {
                res.Add(p);
                continue;
            }

            if (i > 0 && pts[i - 1].X < hasta)
            {
                var q = pts[i - 1];
                var f = (hasta - q.X) / (p.X - q.X);
                res.Add(new P2(hasta, q.Y + ((p.Y - q.Y) * f)));
            }

            // Lo que sigue, despues del corte, ya no se ve (si regresa del otro lado, tampoco: la planta es del extremo).
            break;
        }

        return res;
    }

    // ---------------------------------------------------------------- el alzado

    private static DibujoDelRefuerzo AlzadoDelMuro(MuroDeConcretoArmado m)
    {
        var (lw, h) = (m.Lw, m.H);
        var zMin = -Cimentacion;
        var zMax = h + (m.SigueArriba ? TramoDeArriba : 0);
        var k = Math.Clamp(Math.Min(560 / lw, 360 / (zMax - zMin)), 0.25, 3);
        var vuelo = Math.Min(30, 26 / k);
        var llamadas = new List<Llamada>();

        if (m.Bordes)
        {
            llamadas.Add(new Llamada(new P2(lw - (m.Lb / 2), 0.8 * h), new[]
            {
                $"Elemento de borde: {m.BarrasPorBorde}{m.BarraBorde}", m.Se > 0 ? $"{m.Encadenados} E{m.Estribo} @ {Cm(m.Se)} en toda la altura" : "sin estribos",
            }));
        }

        llamadas.Add(new Llamada(new P2(m.Bordes ? lw - m.Lb - Math.Min(40, (lw - (2 * m.Lb)) / 3) : 0.8 * lw, 0.45 * h), new[]
        {
            $"Malla ({m.Capas} {(m.Capas == 1 ? "capa" : "capas")})", $"V {m.Vertical} @ {Cm(m.Sv)} · H {m.Horizontal} @ {Cm(m.Sh)}",
        }));
        llamadas.Add(new Llamada(new P2(lw + (vuelo / 2), -Cimentacion / 2), new[] { "Cimentación", "(la hoja no la revisa)" }));

        var anchoRotulos = llamadas.Max(c => c.Lineas.Select((x, i) => LienzoDeDetalle.Ancho(x, LienzoDeDetalle.Letra, i == 0)).Max());
        var cadena = new List<(double, double, string)> { (0, h, "H = " + Cm(h)) };
        var izquierda = 16 + LienzoDeDetalle.AnchoDeCadena(cadena.Select(c => c.Item3)) + 6 + (vuelo * k);
        var derecha = (vuelo * k) + 34 + anchoRotulos + 8;
        var lz = new LienzoDeDetalle(izquierda + (lw * k) + derecha, 12 + ((zMax - zMin) * k) + 54, k, izquierda, 12 + (zMax * k));

        // Abajo la cimentacion, cortada a los lados y abajo; arriba el muro que sigue, cortado.
        lz.Rect(-vuelo, zMin, lw + vuelo, 0, P.Concreto, Color32.Transparente, 0, "cimentacion");
        lz.Linea(-vuelo, 0, 0, 0, P.BordeConcreto, 0.9, "bordes");
        lz.Linea(lw, 0, lw + vuelo, 0, P.BordeConcreto, 0.9, "bordes");
        lz.CorteVertical(-vuelo, 0, zMin);
        lz.CorteVertical(lw + vuelo, 0, zMin);
        lz.CorteHorizontal(zMin, -vuelo, lw + vuelo);

        if (m.SigueArriba)
        {
            lz.Rect(0, h, lw, zMax, P.Concreto, Color32.Transparente, 0, "concreto");
            lz.Linea(0, h, 0, zMax, P.BordeConcreto, 0.9, "bordes");
            lz.Linea(lw, h, lw, zMax, P.BordeConcreto, 0.9, "bordes");
            lz.CorteHorizontal(zMax, 0, lw);
        }

        // El entrepiso: el muro, y las zonas de borde sombreadas.
        lz.Rect(0, 0, lw, h, P.Papel, Color32.Transparente, 0, "muro");

        if (m.Bordes)
        {
            lz.Rect(0, 0, m.Lb, h, P.ZonaDeBorde, Color32.Transparente, 0, "zona-borde");
            lz.Rect(lw - m.Lb, 0, lw, h, P.ZonaDeBorde, Color32.Transparente, 0, "zona-borde");
        }

        lz.Linea(0, 0, 0, h, P.BordeConcreto, 0.9, "bordes");
        lz.Linea(lw, 0, lw, h, P.BordeConcreto, 0.9, "bordes");

        if (!m.SigueArriba)
        {
            lz.Linea(0, h, lw, h, P.BordeConcreto, 0.9, "bordes");
        }

        // Los niveles: la base y el entrepiso, con su linea guia.
        foreach (var z in new[] { 0.0, h })
        {
            lz.LineaPx(lz.X(0) - 10, lz.Y(z), lz.X(lw) + 10, lz.Y(z), P.Tenue, 0.5, "niveles", punteada: true);
        }

        // Los estribos de los bordes y la malla horizontal del alma, en la altura libre (el primero a 5 cm).
        var rec = Math.Min(4, m.Espesor / 6);

        if (m.Bordes && m.Se > 0)
        {
            foreach (var (a, b) in new[] { (0.0, m.Lb), (lw - m.Lb, lw) })
            {
                foreach (var z in GeometriaDeRefuerzo.Cada(m.Se, h))
                {
                    lz.Linea(a + rec, z, b - rec, z, P.Estribo, 0.75, "estribo-borde");
                }
            }
        }

        var (alma0, alma1) = m.Bordes ? (m.Lb, lw - m.Lb) : (m.Recubrimiento, lw - m.Recubrimiento);

        if (alma1 - alma0 > 1)
        {
            foreach (var z in GeometriaDeRefuerzo.Cada(m.Sh, h))
            {
                lz.Linea(alma0, z, alma1, z, P.Horizontal, 0.7, "horizontal");
            }
        }

        // Las verticales: una por posicion a lo largo del muro, de la cimentacion (a 7 cm de su cara de abajo) hasta el corte.
        var xs = GeometriaDeRefuerzo.Distintas(m.Varillas.Select(v => v.X));
        var zArriba = m.SigueArriba ? zMax - 0.5 : h - 7;

        foreach (var x in xs)
        {
            var db = m.Varillas.Where(v => Math.Abs(v.X - x) < 0.5).Max(v => v.Db);
            lz.Linea(x, zMin + 7, x, zArriba, P.BarraAlzado, Math.Max(0.9, db * k * 0.7), db >= m.DbBorde - 1e-6 && m.Bordes ? "vertical-borde" : "vertical");
        }

        // Cotas: la altura libre a la izquierda; abajo los bordes y el alma, y el largo.
        lz.CadenaVertical(cadena, lz.X(-vuelo) - 16);
        var fila = lz.Y(zMin) + 16;

        if (m.Bordes)
        {
            lz.CotaHorizontal(0, m.Lb, fila, Cm(m.Lb), true, 0);
            lz.CotaHorizontal(m.Lb, lw - m.Lb, fila, Cm(lw - (2 * m.Lb)), true, 1);
            lz.CotaHorizontal(lw - m.Lb, lw, fila, Cm(m.Lb), true, 2);
            fila += 18;
        }

        lz.CotaHorizontal(0, lw, fila, "Lw = " + Cm(lw), true, 0);
        Llamadas(lz, llamadas, lz.X(lw + vuelo) + 34, 8, lz.Escena.Alto - 4);
        return new DibujoDelRefuerzo("Alzado del entrepiso de la base (sección crítica)", lz.Escena,
            $"Alzado del muro de {Cm(lw)} cm en su entrepiso de {Cm(h)} cm: {xs.Count} posiciones de verticales" +
            (m.Bordes ? $", estribos del borde @ {Cm(m.Se)}" : string.Empty) + $" y horizontales @ {Cm(m.Sh)}.");
    }
}
