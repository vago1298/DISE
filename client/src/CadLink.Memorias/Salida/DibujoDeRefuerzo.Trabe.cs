using CadLink.Diseno.Graficos;
using CadLink.Memorias.Calculo;
using P = CadLink.Memorias.Salida.PaletaDeRefuerzo;

namespace CadLink.Memorias.Salida;

// ============================================================================
//  EL ARMADO DE LA TRABE (HOJA TRABE), COMO EL DETALLADO DE VIGAS DE STRUCTURAL DESIGN
//
//  Una lamina con cuatro dibujos, escenas 2D sobre papel blanco (SVG en la vista de la hoja, EMF en el Word):
//
//    - EL ALZADO entre paños, con sus apoyos (los muñones de las columnas cortados arriba y abajo, su eje, y la
//      trabe vecina cortada si el apoyo es continuo); las corridas en rojo, de apoyo a apoyo (en un apoyo extremo,
//      con su doblez a 90° de 12 db; en uno continuo, siguen al claro vecino); los bastones en azul, junto a su
//      lecho, con su longitud desde el paño (los superiores cruzan el apoyo, como el «Habilitado» de la hoja);
//      los estribos en gris a su separacion, el primero a 5 cm de cada paño; la piel, si va; las marcas de los
//      cortes A, B y C; y las cotas: entre ejes, de paño a paño con los apoyos, los bastones desde el paño y la
//      zona de los estribos con su rotulo («63 E#3 @ 12.5 cm en 7.65 m»). La altura va a una escala mayor que
//      el largo (la de STRUCTURAL DESIGN, escalaVertical: el doble de la horizontal, con 70 px/m de minimo, y el
//      peralte entre 40 px y la cuarta parte del ancho), y el titulo lo dice;
//    - LOS CORTES A-A (apoyo izquierdo), B-B (centro) y C-C (apoyo derecho), a escala: el concreto, el estribo
//      con sus ganchos de 135° (EstribosYGrapas, tabla 14.3.2), las grapas si lleva mas de dos ramas, las
//      corridas como anillos rojos y los bastones rellenos de azul (como las secciones de STRUCTURAL DESIGN), la
//      piel en gris, las cotas b y h, y abajo sus rotulos «Sup.: 4#6 corr. + 3#5 bastón».
//
//  Todo sale de TrabeDeConcreto (lo que dice la hoja) y de GeometriaDeTrabe (donde va cada pieza), asi que al
//  cambiar un dato cambia el dibujo. El ancho del alzado es el de la vista (1 000 px) o el de la memoria.
//
//  Adaptado de desktop_app/src/components/views/DetalladoView.tsx (escalaVertical, contornoViga con sus
//  muñones y su rotura, el alzado con las corridas, los bastones, los estribos, las marcas de los cortes y las
//  secciones con sus rotulos «Sup.: / Inf.:») y de desktop_app/src/lib/planoVigaElevacion.ts (las cotas de los
//  bastones desde la cara del apoyo, el rotulo de los estribos bajo ellas) y desktop_app/src/index.css (los
//  colores --sb-corrida, --sb-baston, --sb-estribo, --sb-estribo-txt y --sb-cut) de STRUCTURAL DESIGN (© 2026
//  Luis Maldonado de la Torre, licencia MIT; ver AGRADECIMIENTOS.md). Las reglas son las de la hoja y de las
//  NTC-Concreto 2023.
// ============================================================================

/// <summary>Los colores del detallado de vigas de STRUCTURAL DESIGN (index.css, tema claro: el dibujo es papel).</summary>
internal static class PaletaDeTrabe
{
    public static readonly Color32 Corrida = Color32.DeHex("#a3181f");      // --sb-corrida
    public static readonly Color32 Baston = Color32.DeHex("#1f5fa8");       // --sb-baston
    public static readonly Color32 Estribo = Color32.DeHex("#9aa2ad");      // --sb-estribo (alzado y piel)
    public static readonly Color32 TextoEstribo = Color32.DeHex("#0f7a5a"); // --sb-estribo-txt
    public static readonly Color32 Corte = Color32.DeHex("#29a9d6");        // --sb-cut
    public static readonly Color32 Eje = Color32.DeHex("#9aa2ad");
}

public static partial class DibujoDeRefuerzo
{
    /// <summary>El ancho del alzado de la trabe en la vista de la hoja, px.</summary>
    public const double AnchoDeTrabeEnLaVista = 1000;

    /// <summary>Entre los cortes, px (en la memoria se ponen lado a lado con esto entre ellos).</summary>
    public const double EntreCortes = 12;

    // Las medidas del alzado de STRUCTURAL DESIGN (DetalladoView), px.
    private const double MunonArriba = 26;
    private const double MunonAbajo = 30;
    private const double TroncoVecino = 44;
    private const double MargenIzq = 56;
    private const double MargenDer = 56;

    /// <summary>
    /// La lamina de la trabe: el alzado de <paramref name="ancho"/> px y los tres cortes de <paramref name="anchoCorte"/> px
    /// (por omision, los que caben lado a lado bajo el alzado en la vista), con las notas de lo que dice la hoja.
    /// </summary>
    public static LaminaDeRefuerzo LaminaDeTrabe(TrabeDeConcreto t, double ancho = AnchoDeTrabeEnLaVista, double? anchoCorte = null)
    {
        ArgumentNullException.ThrowIfNull(t);
        ancho = double.IsFinite(ancho) ? Math.Clamp(ancho, 480, 2400) : AnchoDeTrabeEnLaVista;
        var dibujos = new List<DibujoDelRefuerzo> { AlzadoDeTrabe(t, ancho) };

        // En la vista, los tres cortes caben lado a lado bajo el alzado con el papel y el aire de cada uno (RefuerzoHtml).
        anchoCorte ??= (ancho - 90) / 3;
        dibujos.AddRange(GeometriaDeTrabe.CortesDeLaTrabe(t).Select(c => CorteDeLaTrabe(t, c, anchoCorte.Value)));
        return new LaminaDeRefuerzo("trabe", "Armado de la trabe: alzado y cortes (NTC-Concreto 2023)", dibujos, NotasDeTrabe(t));
    }

    // ================================================================ el alzado

    /// <summary>La escala vertical de STRUCTURAL DESIGN (escalaVertical), px por cm, para un alzado de <paramref name="ancho"/> px.</summary>
    internal static double EscalaVerticalDeTrabe(double ancho, double lCm, double hCm)
    {
        const double lRef = 8;      // m: una trabe mas corta toma la escala de una de 8 m
        const double hMin = 40;     // px
        const double fraccion = 0.25;
        var sy = Math.Max(2 * ancho / Math.Max(lCm / 100, lRef), 70);       // px/m
        var alto = Math.Min(Math.Max(hCm / 100 * sy, hMin), Math.Max(hMin, fraccion * ancho));
        return alto / Math.Max(hCm, 5);
    }

    private static DibujoDelRefuerzo AlzadoDeTrabe(TrabeDeConcreto t, double ancho)
    {
        var tronIzq = t.ExtremoIzq ? 0 : TroncoVecino;
        var tronDer = t.ExtremoDer ? 0 : TroncoVecino;
        var largo = t.C1 + t.Ln + t.C2;
        var kx = Math.Max(0.02, (ancho - MargenIzq - MargenDer - tronIzq - tronDer) / Math.Max(largo, 1));
        var ky = EscalaVerticalDeTrabe(ancho, t.L, t.H);
        var r = ky / kx;
        double Yr(double y) => y * r;

        var dosFilasSup = t.BastonSupIzq is not null && t.BastonSupDer is not null && t.LBastonSupIzq + t.LBastonSupDer > t.Ln - 30;
        var yEjes = 16.0;
        var yCaras = yEjes + 24;
        var yBastSup = yCaras + 24;
        var yTop = yBastSup + (dosFilasSup ? 22 : 0) + 22 + MunonArriba;
        var yBot = yTop + (t.H * ky);
        var yRotInf = yBot + 13;
        var yBastInf = yBot + MunonAbajo + 18;
        var yEstr = yBastInf + (t.BastonInf is null ? 0 : 26);
        var alto = yEstr + 46;
        var x0 = MargenIzq + tronIzq + (t.C1 * kx);
        var l = new LienzoDeDetalle(ancho, alto, kx, x0, yBot);
        var ln = t.Ln;
        var xIzq = -t.C1 - (tronIzq / kx);
        var xDer = ln + t.C2 + (tronDer / kx);

        // ---- el concreto: la trabe (con sus troncos vecinos) y las columnas con sus muñones
        l.Rect(xIzq, 0, xDer, Yr(t.H), P.Concreto, Color32.Transparente, 0, "concreto");
        var arriba = MunonArriba / kx;
        var abajo = MunonAbajo / kx;
        l.Rect(-t.C1, -abajo, 0, Yr(t.H) + arriba, P.Concreto, Color32.Transparente, 0, "concreto");
        l.Rect(ln, -abajo, ln + t.C2, Yr(t.H) + arriba, P.Concreto, Color32.Transparente, 0, "concreto");

        // Las caras de la trabe no cruzan las columnas; las de las columnas no cruzan la trabe (salvo la de afuera de un apoyo extremo).
        foreach (var y in new[] { 0, Yr(t.H) })
        {
            l.Linea(0, y, ln, y, P.LineaConcreto, 0.9, "concreto");

            if (!t.ExtremoIzq)
            {
                l.Linea(xIzq, y, -t.C1, y, P.LineaConcreto, 0.9, "concreto");
            }

            if (!t.ExtremoDer)
            {
                l.Linea(ln + t.C2, y, xDer, y, P.LineaConcreto, 0.9, "concreto");
            }
        }

        foreach (var (x, exterior) in new[] { (-t.C1, t.ExtremoIzq), (0.0, false), (ln, false), (ln + t.C2, t.ExtremoDer) })
        {
            if (exterior)
            {
                l.Linea(x, -abajo, x, Yr(t.H) + arriba, P.LineaConcreto, 0.9, "concreto");
            }
            else
            {
                l.Linea(x, Yr(t.H), x, Yr(t.H) + arriba, P.LineaConcreto, 0.9, "concreto");
                l.Linea(x, -abajo, x, 0, P.LineaConcreto, 0.9, "concreto");
            }
        }

        l.CorteHorizontal(Yr(t.H) + arriba, -t.C1, 0);
        l.CorteHorizontal(-abajo, -t.C1, 0);
        l.CorteHorizontal(Yr(t.H) + arriba, ln, ln + t.C2);
        l.CorteHorizontal(-abajo, ln, ln + t.C2);

        if (!t.ExtremoIzq)
        {
            l.CorteVertical(xIzq, 0, Yr(t.H));
        }

        if (!t.ExtremoDer)
        {
            l.CorteVertical(xDer, 0, Yr(t.H));
        }

        // Los ejes de los apoyos.
        foreach (var x in new[] { -t.C1 / 2, ln + (t.C2 / 2) })
        {
            l.Linea(x, -abajo - (6 / kx), x, Yr(t.H) + arriba + (6 / kx), PaletaDeTrabe.Eje, 0.6, "ejes", punteada: true);
        }

        // ---- los estribos (y la piel), debajo de las barras
        var rec = t.Recubrimiento;

        foreach (var x in GeometriaDeTrabe.PosicionesDeEstribos(t))
        {
            l.Linea(x, Yr(rec), x, Yr(t.H - rec), PaletaDeTrabe.Estribo, 0.8, "estribos");
        }

        var seccion = GeometriaDeTrabe.BarrasDelCorte(t, ln / 2);

        foreach (var y in seccion.Where(b => b.Piel && b.X < t.B / 2).Select(b => b.Y))
        {
            l.Linea(0, Yr(y), ln, Yr(y), PaletaDeTrabe.Estribo, 1.1, "piel");
        }

        // ---- las barras: las corridas y, junto a su lecho, los bastones
        var de = t.DbEstribo;
        var ySup = t.H - rec - de - (t.DbSup / 2);
        var yInf = rec + de + (t.DbInf / 2);
        var junto = 5 / ky;                       // los bastones, 5 px adentro de su lecho
        var dentro = 4.0;                         // cm: el doblez, a 4 cm de la cara de afuera del apoyo extremo
        var grosor = 1.6;

        void Barra(double xa, double xb, double y, bool superior, bool ganchoIzq, bool ganchoDer, double db, Color32 color, string capa)
        {
            var g = Yr(12 * db) * (superior ? -1 : 1);
            var pts = new List<P2>();

            if (ganchoIzq)
            {
                pts.Add(new P2(xa, Yr(y) + g));
            }

            pts.Add(new P2(xa, Yr(y)));
            pts.Add(new P2(xb, Yr(y)));

            if (ganchoDer)
            {
                pts.Add(new P2(xb, Yr(y) + g));
            }

            l.Polilinea(pts, color, grosor, capa);
        }

        var izqCorr = t.ExtremoIzq ? -t.C1 + dentro : xIzq;
        var derCorr = t.ExtremoDer ? ln + t.C2 - dentro : xDer;

        if (t.CorridasSup.Count > 0)
        {
            Barra(izqCorr, derCorr, ySup, true, t.ExtremoIzq, t.ExtremoDer, t.DbSup, PaletaDeTrabe.Corrida, "corridas");
        }

        if (t.CorridasInf.Count > 0)
        {
            Barra(izqCorr, derCorr, yInf, false, t.ExtremoIzq, t.ExtremoDer, t.DbInf, PaletaDeTrabe.Corrida, "corridas");
        }

        // Cada rotulo de baston, con halo, sobre el claro (no sobre el apoyo).
        var rotulos = new List<(double X, double Y, string Texto, Color32 Color, AlineacionVertical V)>();

        if (t.BastonSupIzq is { } bi)
        {
            var y = ySup - junto;
            Barra(t.ExtremoIzq ? -t.C1 + dentro : xIzq, t.LBastonSupIzq, y, true, t.ExtremoIzq, false, bi.Db, PaletaDeTrabe.Baston, "bastones");
            rotulos.Add((l.X(Math.Min(t.LBastonSupIzq / 2, ln / 4)), l.Y(Yr(y)) + 3, $"{bi.Rotulo} bastón L = {M(t.LBastonSupIzq)} m", PaletaDeTrabe.Baston,
                AlineacionVertical.Arriba));
        }

        if (t.BastonSupDer is { } bd)
        {
            var y = ySup - junto;
            Barra(ln - t.LBastonSupDer, t.ExtremoDer ? ln + t.C2 - dentro : xDer, y, true, false, t.ExtremoDer, bd.Db, PaletaDeTrabe.Baston, "bastones");
            rotulos.Add((l.X(ln - Math.Min(t.LBastonSupDer / 2, ln / 4)), l.Y(Yr(y)) + 3 + (dosFilasSup ? 12 : 0), $"{bd.Rotulo} bastón L = {M(t.LBastonSupDer)} m",
                PaletaDeTrabe.Baston, AlineacionVertical.Arriba));
        }

        if (t.BastonInf is { } bb)
        {
            var y = yInf + junto;
            var xa = t.InicioBastonInf;
            var xb = t.InicioBastonInf + t.LBastonInf;
            var llegaIzq = xa <= 0.5;
            var llegaDer = xb >= ln - 0.5;

            // Si llega al apoyo se ancla en el (la hoja: «llega al apoyo: anclar Ld»): entra hasta la cara de afuera, con su doblez si es extremo.
            Barra(llegaIzq ? -t.C1 + dentro : xa, llegaDer ? ln + t.C2 - dentro : xb, y, false, llegaIzq && t.ExtremoIzq, llegaDer && t.ExtremoDer, bb.Db,
                PaletaDeTrabe.Baston, "bastones");
            rotulos.Add((l.X((xa + xb) / 2 - (ln * 0.12)), l.Y(Yr(y)) - 3, $"{bb.Rotulo} bastón L = {M(t.LBastonInf)} m", PaletaDeTrabe.Baston,
                AlineacionVertical.Abajo));
        }

        // ---- las marcas de los cortes
        foreach (var c in GeometriaDeTrabe.CortesDeLaTrabe(t))
        {
            l.LineaPx(l.X(c.X), yTop - 14, l.X(c.X), yBot + 16, PaletaDeTrabe.Corte, 0.8, "cortes", punteada: true);
            l.Texto(l.X(c.X), yTop - 16, c.Letra, PaletaDeTrabe.Corte, LienzoDeDetalle.Letra, AlineacionHorizontal.Centro, AlineacionVertical.Abajo, capa: "cortes");
            l.Texto(l.X(c.X), yBot + 18, c.Letra, PaletaDeTrabe.Corte, LienzoDeDetalle.Letra, AlineacionHorizontal.Centro, AlineacionVertical.Arriba, capa: "cortes");
        }

        // ---- los rotulos de las corridas (fuera de la trabe, entre los cortes A y B) y de los bastones
        var xRot = l.X(ln * 0.3);

        if (t.CorridasSup.Count > 0)
        {
            l.Texto(xRot, yTop - 3, string.Join(" + ", t.CorridasSup.Select(c => c.Rotulo)) + " corridas", PaletaDeTrabe.Corrida, LienzoDeDetalle.Letra,
                AlineacionHorizontal.Centro, AlineacionVertical.Abajo, halo: true, capa: "rotulos");
        }

        if (t.CorridasInf.Count > 0)
        {
            l.Texto(xRot, yRotInf - 9, string.Join(" + ", t.CorridasInf.Select(c => c.Rotulo)) + " corridas", PaletaDeTrabe.Corrida, LienzoDeDetalle.Letra,
                AlineacionHorizontal.Centro, AlineacionVertical.Arriba, halo: true, capa: "rotulos");
        }

        foreach (var (x, y, texto, color, v) in rotulos)
        {
            l.Texto(x, y, texto, color, LienzoDeDetalle.Letra, AlineacionHorizontal.Centro, v, halo: true, capa: "rotulos");
        }

        // ---- las cotas: entre ejes, de paño a paño con los apoyos, los bastones desde el paño y los estribos
        l.CotaHorizontal(-t.C1 / 2, ln + (t.C2 / 2), yEjes, $"L = {(t.L / 100).ToString("0.00", LienzoDeDetalle.Inv)} m entre ejes", haciaArriba: false);
        var caras = new List<(double A, double B, string T)> { (-t.C1, 0, Cm(t.C1)), (0, ln, "Ln = " + Cm(ln)), (ln, ln + t.C2, Cm(t.C2)) };

        for (var i = 0; i < caras.Count; i++)
        {
            if (caras[i].B - caras[i].A > 1e-6)
            {
                l.CotaHorizontal(caras[i].A, caras[i].B, yCaras, caras[i].T, haciaArriba: false, indice: i);
            }
        }

        if (t.BastonSupIzq is not null)
        {
            l.CotaHorizontal(0, t.LBastonSupIzq, yBastSup, Cm(t.LBastonSupIzq), haciaArriba: false, color: PaletaDeTrabe.Baston);
        }

        if (t.BastonSupDer is not null)
        {
            l.CotaHorizontal(ln - t.LBastonSupDer, ln, yBastSup + (dosFilasSup ? 22 : 0), Cm(t.LBastonSupDer), haciaArriba: false, color: PaletaDeTrabe.Baston);
        }

        if (t.BastonInf is not null)
        {
            if (t.InicioBastonInf > 0.5)
            {
                l.CotaHorizontal(0, t.InicioBastonInf, yBastInf, Cm(t.InicioBastonInf), haciaArriba: true, indice: 1, color: PaletaDeTrabe.Baston);
            }

            l.CotaHorizontal(t.InicioBastonInf, t.InicioBastonInf + t.LBastonInf, yBastInf, Cm(t.LBastonInf), haciaArriba: true, color: PaletaDeTrabe.Baston);
        }

        var zonas = GeometriaDeTrabe.ZonasDeEstribos(t);

        if (zonas.Count > 0)
        {
            var z = zonas[0];
            l.CotaHorizontal(0, z.Desde, yEstr, Cm(z.Desde), haciaArriba: true, indice: 1, color: PaletaDeTrabe.TextoEstribo);
            l.CotaHorizontal(z.Desde, z.Hasta, yEstr, Cm(z.Hasta - z.Desde), haciaArriba: true, color: PaletaDeTrabe.TextoEstribo);
            l.CotaHorizontal(z.Hasta, ln, yEstr, Cm(ln - z.Hasta), haciaArriba: true, indice: 3, color: PaletaDeTrabe.TextoEstribo);
            l.Texto(l.X(ln / 2), yEstr + 32, RotuloDeEstribos(t, z), PaletaDeTrabe.TextoEstribo, LienzoDeDetalle.Letra, AlineacionHorizontal.Centro,
                AlineacionVertical.Centro, capa: "rotulos");
        }
        else
        {
            l.Texto(l.X(ln / 2), yEstr + 8, "Sin estribos: la hoja no da su separación.", P.Falla, LienzoDeDetalle.Letra, AlineacionHorizontal.Centro,
                AlineacionVertical.Centro, capa: "rotulos");
        }

        // El peralte, a la derecha.
        var columnaH = l.X(xDer) + 14;
        l.CotaVertical(0, Yr(t.H), columnaH, "h = " + Cm(t.H), textoALaDerecha: true);
        var exageracion = r;
        var titulo = "Alzado entre paños" + (Math.Abs(exageracion - 1) > 0.05
            ? $" (la altura a {exageracion.ToString("0.0", LienzoDeDetalle.Inv)} veces la escala del largo)"
            : string.Empty);
        return new DibujoDelRefuerzo(titulo, l.Escena,
            $"Alzado de la trabe de {Cm(t.B)} × {Cm(t.H)} cm entre paños, Ln = {Cm(ln)} cm, con sus corridas, bastones y estribos");
    }

    /// <summary>«63 E#3 @ 12.5 cm en 7.65 m (2 ramas; el primero a 5 cm del paño)».</summary>
    internal static string RotuloDeEstribos(TrabeDeConcreto t, ZonaDeEstribos z) =>
        $"{z.Cuantos} E#{t.Estribo} @ {Cm(z.Separacion)} cm en {M(z.Hasta - z.Desde)} m ({t.Ramas} ramas; el primero a {Cm(z.Desde)} cm del paño)";

    private static string M(double cm) => (cm / 100).ToString("0.00", LienzoDeDetalle.Inv);

    // ================================================================ los cortes

    private static DibujoDelRefuerzo CorteDeLaTrabe(TrabeDeConcreto t, CorteDeTrabe c, double ancho)
    {
        var barras = GeometriaDeTrabe.BarrasDelCorte(t, c.X);
        var de = t.DbEstribo;
        var sup = barras.Where(b => b.Superior && !b.Piel).ToList();
        var inf = barras.Where(b => !b.Superior && !b.Piel).ToList();
        var lineas = new List<(string Texto, Color32 Color)>
        {
            ("Sup.: " + GeometriaDeTrabe.RotuloDelLecho(sup), P.Cota),
            ("Inf.: " + GeometriaDeTrabe.RotuloDelLecho(inf), P.Cota),
            ($"E#{t.Estribo} @ {Cm(t.Separacion)} cm · {t.Ramas} ramas · r = {Cm(t.Recubrimiento)}", PaletaDeTrabe.TextoEstribo),
        };

        if (t.PielPorCara > 0)
        {
            lineas.Add(($"Piel: {t.PielPorCara}#{t.Piel} por cara", P.Tenue));
        }

        // Los rotulos caben en el ancho: si no, la letra se achica (hasta 8 px).
        var letra = LienzoDeDetalle.Letra;
        var mas = lineas.Select(x => LienzoDeDetalle.Ancho(x.Texto, letra)).DefaultIfEmpty(0).Max();

        if (mas > ancho - 8)
        {
            letra = Math.Max(8, letra * (ancho - 8) / mas);
        }

        var ks = Math.Min(Math.Min(150 / t.H, (ancho - 70) / t.B), 8);
        var yS = 12.0;
        var alto = yS + (t.H * ks) + 37 + ((lineas.Count + 2) * (letra + 4)) + 6;
        var x0 = (ancho - (t.B * ks)) / 2;
        var l = new LienzoDeDetalle(ancho, alto, ks, x0, yS + (t.H * ks));

        l.Rect(0, 0, t.B, t.H, P.Concreto, P.BordeConcreto, 0.9, "concreto");

        // El estribo por las barras de las esquinas del primer lecho (si un lecho no tiene barras, por donde irian).
        var r0 = t.Recubrimiento + de;
        P2 Esquina(BarraEnSeccion? b, double x, double y) => b is null ? new P2(x, y) : new P2(b.X, b.Y);
        var s1 = sup.Where(b => b.Lecho == 1).OrderBy(b => b.X).ToList();
        var i1 = inf.Where(b => b.Lecho == 1).OrderBy(b => b.X).ToList();
        var dbS = s1.Count > 0 ? s1[0].Db : 1.27;
        var dbI = i1.Count > 0 ? i1[0].Db : 1.27;
        var esquinas = new List<(P2 C, double? Db)>
        {
            (Esquina(s1.FirstOrDefault(), r0 + (dbS / 2), t.H - r0 - (dbS / 2)), s1.Count > 0 ? s1[0].Db : null),
            (Esquina(s1.Count > 1 ? s1[^1] : null, t.B - r0 - (dbS / 2), t.H - r0 - (dbS / 2)), s1.Count > 1 ? s1[^1].Db : null),
            (Esquina(i1.Count > 1 ? i1[^1] : null, t.B - r0 - (dbI / 2), r0 + (dbI / 2)), i1.Count > 1 ? i1[^1].Db : null),
            (Esquina(i1.FirstOrDefault(), r0 + (dbI / 2), r0 + (dbI / 2)), i1.Count > 0 ? i1[0].Db : null),
        };

        var gancho = EstribosYGrapas.GanchoDeConcreto(de);
        var estribo = EstribosYGrapas.Estribo(esquinas, de, gancho, giro: 0);
        l.Polilinea(estribo.Puntos, P.Estribo, Math.Max(1, de * ks), "estribos");

        // Las grapas de las ramas de mas de dos: de una barra del lecho de arriba a la de abajo mas cercana.
        for (var k = 1; k <= t.Ramas - 2 && s1.Count > 2 && i1.Count > 2; k++)
        {
            var a = s1[Math.Clamp((int)Math.Round(k * (s1.Count - 1.0) / (t.Ramas - 1)), 1, s1.Count - 2)];
            var b = i1.OrderBy(q => Math.Abs(q.X - a.X)).First();
            var g = EstribosYGrapas.Grapa(new P2(a.X, a.Y), a.Db, new P2(b.X, b.Y), b.Db, de, gancho);
            l.Polilinea(g.Puntos, P.Grapa, Math.Max(1, de * ks), "grapas");
        }

        // Las barras: las corridas como anillos, los bastones rellenos y la piel en gris.
        foreach (var b in barras)
        {
            var radio = Math.Max(1.4, b.Db / 2 * ks);

            if (b.Corrida)
            {
                l.Circulo(b.X, b.Y, b.Db / 2, P.Concreto, "barras", 1.4, PaletaDeTrabe.Corrida, Math.Min(1.6, radio * 0.45));
            }
            else
            {
                l.Circulo(b.X, b.Y, b.Db / 2, b.Piel ? PaletaDeTrabe.Estribo : PaletaDeTrabe.Baston, "barras", 1.4);
            }
        }

        // Las cotas b (abajo) y h (a la derecha).
        var yb = yS + (t.H * ks) + 12;
        l.CotaHorizontal(0, t.B, yb, Cm(t.B), haciaArriba: true);
        l.CotaVertical(0, t.H, l.X(t.B) + 12, Cm(t.H), textoALaDerecha: true);

        var y = yb + 27;

        foreach (var (texto, color) in lineas)
        {
            l.Texto(ancho / 2, y, texto, color, letra, AlineacionHorizontal.Centro, AlineacionVertical.Centro, capa: "rotulos");
            y += letra + 4;
        }

        var titulo = $"{c.Letra} – {c.Letra}";
        l.Texto(ancho / 2, y + 2, titulo, PaletaDeTrabe.Corte, letra + 1, AlineacionHorizontal.Centro, AlineacionVertical.Centro, negrita: true, capa: "rotulos");
        var w = LienzoDeDetalle.Ancho(titulo, letra + 1, negrita: true);
        l.LineaPx((ancho - w) / 2, y + 2 + ((letra + 1) * 0.62), (ancho + w) / 2, y + 2 + ((letra + 1) * 0.62), PaletaDeTrabe.Corte, 0.8, "rotulos");

        var donde = c.Letra == "B" ? c.Donde : $"{c.Donde}, a {Cm(c.X < t.Ln / 2 ? c.X : t.Ln - c.X)} cm del paño";
        return new DibujoDelRefuerzo($"Corte {c.Letra}-{c.Letra}: {donde}", l.Escena,
            $"Corte {c.Letra}-{c.Letra} de la trabe ({c.Donde}): arriba {GeometriaDeTrabe.RotuloDelLecho(sup)}, abajo {GeometriaDeTrabe.RotuloDelLecho(inf)}");
    }

    // ================================================================ las notas

    private static List<NotaDelRefuerzo> NotasDeTrabe(TrabeDeConcreto t)
    {
        var notas = new List<NotaDelRefuerzo>();
        string Corr(IReadOnlyList<BarrasDeTrabe> g) => g.Count == 0 ? "ninguna" : string.Join(" + ", g.Select(x => x.Rotulo)) + $" (As = {N2(g.Sum(x => x.Area))} cm²)";
        var extremos = (t.ExtremoIzq, t.ExtremoDer) switch
        {
            (true, true) => "con su doblez a 90° de 12 db en los dos apoyos extremos",
            (true, false) => "con su doblez a 90° de 12 db en el apoyo izquierdo (extremo) y siguen al claro vecino en el derecho",
            (false, true) => "siguen al claro vecino en el apoyo izquierdo y llevan su doblez a 90° de 12 db en el derecho (extremo)",
            _ => "siguen a los claros vecinos (apoyos continuos)",
        };
        notas.Add(new($"Corridas: arriba {Corr(t.CorridasSup)}, abajo {Corr(t.CorridasInf)}; de apoyo a apoyo, {extremos}.", string.Empty));

        void Baston(BarrasDeTrabe? b, string cual, double largo, double habilitado, bool extremo)
        {
            if (b is null)
            {
                return;
            }

            notas.Add(new($"Bastón {cual} {b.Rotulo}: L = {Cm(largo)} cm desde el paño (BASTONES: CORTES Y LONGITUDES)" +
                          (habilitado > 0 ? $"; habilitado {Cm(habilitado)} cm, " + (extremo ? "con su doblez en el apoyo extremo." : "cruza el apoyo.") : "."), string.Empty));
        }

        Baston(t.BastonSupIzq, "superior izquierdo", t.LBastonSupIzq, t.HabilitadoSupIzq, t.ExtremoIzq);
        Baston(t.BastonSupDer, "superior derecho", t.LBastonSupDer, t.HabilitadoSupDer, t.ExtremoDer);

        if (t.BastonInf is { } bi)
        {
            var llega = t.InicioBastonInf <= 0.5 || t.InicioBastonInf + t.LBastonInf >= t.Ln - 0.5;
            notas.Add(new($"Bastón inferior {bi.Rotulo}: de {Cm(t.InicioBastonInf)} a {Cm(t.InicioBastonInf + t.LBastonInf)} cm del paño izquierdo, L = {Cm(t.LBastonInf)} cm" +
                          (llega ? "; llega al apoyo: se ancla en él (la hoja pide anclarlo con Ld)." : "."), string.Empty));
        }

        if (GeometriaDeTrabe.ZonasDeEstribos(t) is { Count: > 0 } zonas)
        {
            notas.Add(new($"Estribos: {RotuloDeEstribos(t, zonas[0])}, con la separación final de la hoja (cortante y torsión). Cerrados, con ganchos de 135° " +
                          $"y tramo recto de {Cm(EstribosYGrapas.GanchoDeConcreto(t.DbEstribo))} cm, el mayor de 6 de y 80 mm (14.3.4 y tabla 14.3.2).", string.Empty));
        }

        if (t.PielPorCara > 0)
        {
            notas.Add(new($"Refuerzo de piel: {t.PielPorCara}#{t.Piel} en cada cara lateral (REFUERZO DE PIEL).", string.Empty));
        }

        foreach (var s in t.SeparacionesLibres)
        {
            var estado = AppDeHoja.EstadoDe(s.Texto);
            var dos = estado == "no-cumple" ? " Los bastones que no caben se dibujan en un segundo lecho, a 2.5 cm libres del primero." : string.Empty;
            notas.Add(new($"Separación libre de las barras en el {s.Donde}: {Cm(s.Valor)} cm (14.2)" + (s.Texto.Length > 0 ? $"; la hoja dice «{s.Texto.TrimStart('<', '=', '>')}»." : ".") + dos,
                estado));
        }

        return notas;
    }
}
