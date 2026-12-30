using System.Globalization;
using System.Text;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Calculo;

// ============================================================================
//  EL ARMADO DE LA TRABE DENTRO DE LA HOJA (EL DIBUJO DEL ALZADO Y LOS CORTES)
//
//  La hoja TRABE de «TRABES DE CONCRETO - NTC 2023 - CORREGIDO.xlsm» calcula el armado de una trabe
//  (corridas, bastones con sus cortes y estribos) pero no lo dibuja. La vista de la hoja y la memoria
//  llevan ahora su dibujo, como el detallado de vigas de STRUCTURAL DESIGN (Salida/DibujoDeRefuerzo.Trabe):
//  el alzado entre paños con los apoyos, las corridas, los bastones con sus longitudes desde el paño, los
//  estribos y las cotas; y los cortes en el apoyo izquierdo, al centro y en el apoyo derecho. Aqui se
//  reconoce la hoja y se leen sus datos; el dibujo va en el mismo recuadro que el del refuerzo de los muros
//  (RefuerzoMuroApp con su Trabe), asi que la vista de la hoja no necesita otro enganche.
//
//  SE RECONOCE POR SUS ROTULOS, no por el nombre de la hoja ni del libro: una copia de la hoja («TRABE (2)»)
//  o del libro trae su dibujo. Hacen falta los rotulos «b =», «h =», «Apoyo izq =», las tablas «As corrido
//  SUPERIOR», «As corrido INFERIOR», «BASTONES SUPERIORES IZQUIERDOS» y el apartado «BASTONES: CORTES Y
//  LONGITUDES». El valor de cada rotulo esta en la celda que sigue a la combinada del rotulo (B:E → F,
//  T:W → X), y el de cada tabla bajo sus encabezados «Con varilla del:» y «Cantidad».
//
//  LO QUE SE LEE (todo de la hoja, nada se recalcula aqui):
//    - GEOMETRIA: b, h, r libre (al estribo), L entre ejes (m), c1, c2, los apoyos (CONTINUO o EXTREMO) y Ln;
//    - el estribo (su numero, en PERALTE Y CUANTIAS) y la tabla de varillas de la hoja (Varilla, Area, Ø);
//    - las corridas superiores e inferiores (dos renglones cada una: varilla y cantidad);
//    - los bastones superiores izquierdos, inferiores y superiores derechos (varilla y cantidad) y, de
//      «BASTONES: CORTES Y LONGITUDES», la longitud de cada uno desde el paño, su habilitado y su Ldh, y el
//      inicio del inferior desde el paño izquierdo;
//    - de REVISION POR CORTANTE y POR TORSION: las ramas, la separacion final y cuantos estribos van;
//    - de REFUERZO DE PIEL: la varilla y las barras por cara;
//    - las separaciones libres de la hoja (14.2), con lo que dice la hoja («<=OK» o «=>2 lechos o paquetes»).
//  Lo que falta o no es numero se dibuja con el valor por omision y se dice en una nota. Nunca lanza.
//
//  Escrito desde cero para CadLink (el dibujo, con el estilo de STRUCTURAL DESIGN: ver
//  Salida/DibujoDeRefuerzo.Trabe.cs).
// ============================================================================

/// <summary>Un grupo de varillas iguales de la trabe: cuantas, su numero («6», «2.5») y su diametro (cm).</summary>
public sealed record BarrasDeTrabe(int Cantidad, string Numero, double Db)
{
    /// <summary>«4#6».</summary>
    public string Rotulo => Cantidad.ToString(CultureInfo.InvariantCulture) + "#" + Numero;

    /// <summary>El area del grupo con la de la tabla de la hoja (o la del diametro), cm².</summary>
    public double Area { get; init; }
}

/// <summary>Lo que la hoja dice de la separacion libre de un lecho (14.2): el valor y su texto.</summary>
public sealed record SeparacionLibreDeTrabe(string Donde, double Valor, string Texto);

/// <summary>La trabe de la hoja TRABE, con su armado (cm salvo que se diga). Ver TrabeDeHoja.</summary>
public sealed record TrabeDeConcreto
{
    /// <summary>«Trabe = …» de la hoja (la envolvente o el nombre).</summary>
    public string Nombre { get; init; } = string.Empty;

    /// <summary>«Ubicación = …» de la hoja.</summary>
    public string Ubicacion { get; init; } = string.Empty;

    public double B { get; init; } = 25;

    public double H { get; init; } = 50;

    /// <summary>Recubrimiento libre al estribo.</summary>
    public double Recubrimiento { get; init; } = 2.5;

    /// <summary>Claro entre ejes, cm.</summary>
    public double L { get; init; } = 800;

    /// <summary>Ancho del apoyo izquierdo y del derecho.</summary>
    public double C1 { get; init; } = 25;

    public double C2 { get; init; } = 25;

    /// <summary>El apoyo es extremo (la trabe termina en el: las barras llevan su doblez); si no, continuo.</summary>
    public bool ExtremoIzq { get; init; }

    public bool ExtremoDer { get; init; }

    /// <summary>Claro libre entre paños (Ln de la hoja).</summary>
    public double Ln { get; init; } = 775;

    public string Estribo { get; init; } = "3";

    public double DbEstribo { get; init; } = 0.95;

    /// <summary>Ramas del estribo (REVISION POR CORTANTE).</summary>
    public int Ramas { get; init; } = 2;

    /// <summary>La separacion de los estribos (la final, con la de torsion), cm.</summary>
    public double Separacion { get; init; } = 15;

    /// <summary>Cuantos estribos van en el claro libre (los de la hoja).</summary>
    public int Estribos { get; init; }

    public IReadOnlyList<BarrasDeTrabe> CorridasSup { get; init; } = Array.Empty<BarrasDeTrabe>();

    public IReadOnlyList<BarrasDeTrabe> CorridasInf { get; init; } = Array.Empty<BarrasDeTrabe>();

    /// <summary>Los bastones superiores del apoyo izquierdo, o null si no lleva.</summary>
    public BarrasDeTrabe? BastonSupIzq { get; init; }

    public BarrasDeTrabe? BastonSupDer { get; init; }

    public BarrasDeTrabe? BastonInf { get; init; }

    /// <summary>Longitud del baston superior izquierdo desde el paño, hacia el claro.</summary>
    public double LBastonSupIzq { get; init; }

    public double LBastonSupDer { get; init; }

    /// <summary>Lo que mide habilitado (cruza el apoyo), o 0 si la hoja no lo dice.</summary>
    public double HabilitadoSupIzq { get; init; }

    public double HabilitadoSupDer { get; init; }

    /// <summary>La Ldh del baston (el doblez en un apoyo extremo).</summary>
    public double LdhSupIzq { get; init; }

    public double LdhSupDer { get; init; }

    /// <summary>Donde empieza el baston inferior, desde el paño izquierdo, y lo que mide.</summary>
    public double InicioBastonInf { get; init; }

    public double LBastonInf { get; init; }

    public int PielPorCara { get; init; }

    public string Piel { get; init; } = "4";

    public double DbPiel { get; init; } = 1.27;

    /// <summary>Lo que la hoja dice de la separacion libre de cada lecho.</summary>
    public IReadOnlyList<SeparacionLibreDeTrabe> SeparacionesLibres { get; init; } = Array.Empty<SeparacionLibreDeTrabe>();

    /// <summary>El diametro mayor de las corridas superiores (o 1.9 cm).</summary>
    public double DbSup => CorridasSup.Select(c => c.Db).DefaultIfEmpty(1.905).Max();

    public double DbInf => CorridasInf.Select(c => c.Db).DefaultIfEmpty(1.905).Max();
}

/// <summary>Reconoce la hoja TRABE y lee su armado (ver el encabezado del archivo).</summary>
public static class TrabeDeHoja
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    // Hasta donde se buscan los rotulos (la hoja llega al renglon 164; una copia con mas renglones tambien).
    private const int Renglones = 400;

    // Los diametros de la tabla de la hoja (AN7:AP14), por si una copia no la trae.
    private static readonly Dictionary<string, (double Area, double Db)> VarillasPorOmision = new(StringComparer.Ordinal)
    {
        ["2.5"] = (0.49, 0.79), ["3"] = (0.71, 0.95), ["4"] = (1.27, 1.27), ["5"] = (1.99, 1.59), ["6"] = (2.87, 1.91),
        ["8"] = (5.07, 2.54), ["10"] = (7.94, 3.18), ["12"] = (11.4, 3.81),
    };

    /// <summary>¿La hoja es la de una trabe (por sus rotulos)?</summary>
    public static bool EsTrabe(HojaConFormato hf) => new Rotulos(hf).EsTrabe;

    /// <summary>
    /// El recuadro con el dibujo de la trabe, o null si la hoja no es la de una trabe. Nunca lanza: lo que no se
    /// entiende va como nota con su valor por omision.
    /// </summary>
    public static RefuerzoMuroApp? Leer(LibroCalculo calc, HojaConFormato hf, IReadOnlyDictionary<(int Fila, int Columna), object?>? vivos)
    {
        try
        {
            var r = new Rotulos(hf);
            return r.EsTrabe && calc.Hoja(hf.Nombre) is not null ? Armar(calc, hf, vivos, r) : null;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or ArithmeticException or FormatException
                                       or IndexOutOfRangeException or KeyNotFoundException or NullReferenceException)
        {
            return null;
        }
    }

    private static RefuerzoMuroApp Armar(LibroCalculo calc, HojaConFormato hf, IReadOnlyDictionary<(int Fila, int Columna), object?>? vivos, Rotulos r)
    {
        var hoja = hf.Nombre;
        var notas = new List<string>();
        var huella = new StringBuilder();

        object? V(int f, int c)
        {
            var v = vivos is not null && vivos.TryGetValue((f, c), out var x) ? x : calc.Valor(hoja, f, c);
            huella.Append(f).Append('.').Append(c).Append('=').Append(Texto(v)).Append(';');
            return v;
        }

        string Celda(int f, int c) => LibroConFormato.NombreColumna(c) + f.ToString(Inv);

        // Un numero de un rotulo, con su valor por omision (y su nota) si falta o no es numero.
        double Num(string rotulo, double omision, string que, double minimo = double.NegativeInfinity, int desde = 1, bool callado = false)
        {
            if (r.Valor(rotulo, desde) is not { } celda)
            {
                if (!callado)
                {
                    notas.Add($"No encontré «{que}» en la hoja: va {Cifra(omision)}.");
                }

                return omision;
            }

            if (Numero(V(celda.Fila, celda.Columna)) is double x && x >= minimo)
            {
                return x;
            }

            if (!callado)
            {
                notas.Add($"{que} ({Celda(celda.Fila, celda.Columna)}) no es un número válido: va {Cifra(omision)}.");
            }

            return omision;
        }

        string Txt(string rotulo, int desde = 1) => r.Valor(rotulo, desde) is { } c ? Texto(V(c.Fila, c.Columna)).Trim() : string.Empty;

        var varillas = r.TablaDeVarillas(calc, hoja);

        (double Area, double Db) Varilla(string numero, string que)
        {
            if (varillas.TryGetValue(numero, out var v) || VarillasPorOmision.TryGetValue(numero, out v))
            {
                return v;
            }

            if (double.TryParse(numero, NumberStyles.Float, Inv, out var octavos) && octavos > 0 && octavos <= 16)
            {
                // El numero de la varilla son octavos de pulgada.
                var db = Math.Round(octavos * 2.54 / 8, 3);
                notas.Add($"{que}: la varilla #{numero} no está en la tabla de la hoja; va de {Cifra(db * 10)} mm.");
                return (Math.Round(Math.PI * db * db / 4, 2), db);
            }

            notas.Add($"{que}: «{numero}» no es un número de varilla; va del #4.");
            return VarillasPorOmision["4"];
        }

        string NumeroDeVarilla(object? v) => Texto(v).Trim().TrimStart('Ø', '#').Trim();

        // Un renglon de una tabla de varillas: el numero (en la columna de «Con varilla del:») y cuantas («Cantidad»).
        BarrasDeTrabe? Grupo(int fila, (int Varilla, int Cantidad) col, string que)
        {
            var n = Numero(V(fila, col.Cantidad));

            if (n is not double cuantas || cuantas < 0.5)
            {
                return null;
            }

            var num = NumeroDeVarilla(V(fila, col.Varilla));

            if (num.Length == 0)
            {
                notas.Add($"{que} ({Celda(fila, col.Varilla)}) no dice la varilla: va del #4.");
                num = "4";
            }

            var (area, db) = Varilla(num, que);
            var k = (int)Math.Min(40, Math.Round(cuantas));
            return new BarrasDeTrabe(k, num, db) { Area = k * area };
        }

        IReadOnlyList<BarrasDeTrabe> Grupos(string titulo, int renglones, string que)
        {
            if (r.Tabla(titulo) is not { } t)
            {
                notas.Add($"No encontré la tabla «{que}» en la hoja: va sin esas varillas.");
                return Array.Empty<BarrasDeTrabe>();
            }

            var res = new List<BarrasDeTrabe>();

            for (var f = t.Primera; f < t.Primera + renglones; f++)
            {
                if (Grupo(f, (t.Varilla, t.Cantidad), que) is { } g)
                {
                    res.Add(g);
                }
            }

            return res;
        }

        // ---- la geometria
        var b = Num("B", 25, "b", 1);
        var h = Num("H", 50, "h", 1);
        var rec = Num("R LIBRE", 2.5, "r libre", 0);
        var lm = Num("L", 8, "L", 0.1);
        var c1 = Num("C1", 25, "c1", 0);
        var c2 = Num("C2", 25, "c2", 0);
        var izq = Normal(Txt("APOYO IZQ"));
        var der = Normal(Txt("APOYO DER"));
        var ln = Num("LN", (lm * 100) - ((c1 + c2) / 2), "Ln", 1, callado: true);

        if (ln > 5000)
        {
            notas.Add($"Ln = {Cifra(ln)} cm es más de 50 m: se dibuja con 50 m.");
            ln = 5000;
        }

        // ---- el estribo y las varillas
        var nEstribo = r.Valor("ESTRIBO") is { } ce ? NumeroDeVarilla(V(ce.Fila, ce.Columna)) : string.Empty;

        if (nEstribo.Length == 0)
        {
            notas.Add("No encontré el número del estribo en la hoja: va del #3.");
            nEstribo = "3";
        }

        var (_, dbEstribo) = Varilla(nEstribo, "Estribo");
        var corridasSup = Grupos("AS CORRIDO SUPERIOR", 2, "As corrido SUPERIOR");
        var corridasInf = Grupos("AS CORRIDO INFERIOR", 2, "As corrido INFERIOR");
        var bSupIzq = Grupos("BASTONES SUPERIORES IZQUIERDOS", 1, "BASTONES SUPERIORES IZQUIERDOS").FirstOrDefault();
        var bInf = Grupos("BASTONES INFERIORES", 1, "BASTONES INFERIORES").FirstOrDefault();
        var bSupDer = Grupos("BASTONES SUPERIORES DERECHOS", 1, "BASTONES SUPERIORES DERECHOS").FirstOrDefault();

        // ---- los cortes de los bastones: cada uno despues de su rotulo «— Bastón … —»
        var fIzq = r.Fila("— BASTON SUPERIOR IZQUIERDO —") ?? r.Fila("BASTON SUPERIOR IZQUIERDO") ?? 1;
        var fDer = r.Fila("— BASTON SUPERIOR DERECHO —") ?? r.Fila("BASTON SUPERIOR DERECHO") ?? fIzq;
        var fInf = r.Fila("— BASTON INFERIOR —") ?? r.Fila("BASTON INFERIOR") ?? fDer;
        var lIzq = bSupIzq is null ? 0 : Num("L BASTON", 0, "L bastón (superior izquierdo)", 0, fIzq);
        var hIzq = bSupIzq is null ? 0 : Num("HABILITADO", 0, "Habilitado (superior izquierdo)", 0, fIzq, callado: true);
        var ldhIzq = bSupIzq is null ? 0 : Num("LDH", 0, "Ldh (superior izquierdo)", 0, fIzq, callado: true);
        var lDer = bSupDer is null ? 0 : Num("L BASTON", 0, "L bastón (superior derecho)", 0, fDer);
        var hDer = bSupDer is null ? 0 : Num("HABILITADO", 0, "Habilitado (superior derecho)", 0, fDer, callado: true);
        var ldhDer = bSupDer is null ? 0 : Num("LDH", 0, "Ldh (superior derecho)", 0, fDer, callado: true);
        var iInf = bInf is null ? 0 : Num("INICIO PANO", 0, "Inicio paño (bastón inferior)", 0, fInf);
        var lInf = bInf is null ? 0 : Num("L BASTON", 0, "L bastón (inferior)", 0, fInf);

        // Un baston que la hoja pide pero no le da longitud (0) no se dibuja: se dice.
        if (bSupIzq is not null && lIzq <= 0)
        {
            notas.Add("El bastón superior izquierdo tiene longitud 0 en la hoja: no se dibuja.");
            bSupIzq = null;
        }

        if (bSupDer is not null && lDer <= 0)
        {
            notas.Add("El bastón superior derecho tiene longitud 0 en la hoja: no se dibuja.");
            bSupDer = null;
        }

        if (bInf is not null && lInf <= 0)
        {
            notas.Add("El bastón inferior tiene longitud 0 en la hoja: no se dibuja.");
            bInf = null;
        }

        // ---- los estribos: la separacion final (con la de torsion) y cuantos, de lo ultimo de la hoja
        var fFinal = r.Fila("SEP. FINAL");
        var s = fFinal is int ff
            ? Num("SEP. FINAL", 15, "sep. final (estribos)", 0.5)
            : Num("SEP.", 15, "sep. (estribos)", 0.5, r.Fila("REDONDEO") ?? 1);
        var n = (int)Math.Round(Num("ESTRIBOS", 0, "Estribos", 0, fFinal ?? r.Fila("REDONDEO") ?? 1, callado: true));
        var ramas = (int)Math.Round(Num("RAMAS", 2, "Ramas", 1, callado: true));

        // ---- la piel
        var piel = r.Valor("VARILLA PIEL") is { } cp ? NumeroDeVarilla(V(cp.Fila, cp.Columna)) : "4";
        var (_, dbPiel) = Varilla(piel.Length == 0 ? "4" : piel, "Varilla piel");
        var porCara = (int)Math.Round(Num("BARRAS/CARA", 0, "Barras/cara", 0, callado: true));

        // ---- lo que dice la hoja de la separacion libre de cada lecho (AS.REAL TRACCION TOTAL Y SEPARACION LIBRE)
        var libres = new List<SeparacionLibreDeTrabe>();

        foreach (var (rot, donde) in new[] { ("AS.TOTAL IZQ", "apoyo izquierdo"), ("AS.TOTAL CENTRO", "centro"), ("AS.TOTAL DER", "apoyo derecho") })
        {
            if (r.Fila(rot) is int fa && r.Valor("S LIBRE", fa) is { } cl && cl.Fila == fa + 1 && Numero(V(cl.Fila, cl.Columna)) is double sl)
            {
                var texto = r.Comentario(cl.Fila, cl.Columna) is { } cc ? Texto(V(cl.Fila, cc)).Trim() : string.Empty;
                libres.Add(new SeparacionLibreDeTrabe(donde, sl, texto));
            }
        }

        var trabe = new TrabeDeConcreto
        {
            Nombre = Txt("TRABE"),
            Ubicacion = Txt("UBICACION"),
            B = Math.Min(b, 500),
            H = Math.Min(h, 500),
            Recubrimiento = Math.Min(rec, Math.Min(b, h) / 4),
            L = lm * 100,
            C1 = Math.Min(c1, 500),
            C2 = Math.Min(c2, 500),
            ExtremoIzq = izq == "EXTREMO",
            ExtremoDer = der == "EXTREMO",
            Ln = ln,
            Estribo = nEstribo,
            DbEstribo = dbEstribo,
            Ramas = Math.Clamp(ramas, 2, 8),
            Separacion = s,
            Estribos = Math.Max(0, n),
            CorridasSup = corridasSup,
            CorridasInf = corridasInf,
            BastonSupIzq = bSupIzq,
            BastonSupDer = bSupDer,
            BastonInf = bInf,
            LBastonSupIzq = Math.Min(lIzq, ln),
            LBastonSupDer = Math.Min(lDer, ln),
            HabilitadoSupIzq = hIzq,
            HabilitadoSupDer = hDer,
            LdhSupIzq = ldhIzq,
            LdhSupDer = ldhDer,
            InicioBastonInf = Math.Clamp(iInf, 0, ln),
            LBastonInf = Math.Clamp(lInf, 0, ln - Math.Clamp(iInf, 0, ln)),
            PielPorCara = Math.Clamp(porCara, 0, 12),
            Piel = piel.Length == 0 ? "4" : piel,
            DbPiel = dbPiel,
            SeparacionesLibres = libres,
        };

        if (corridasSup.Count == 0 || corridasInf.Count == 0)
        {
            notas.Add("La hoja no tiene varillas corridas " + (corridasSup.Count == 0 && corridasInf.Count == 0 ? "arriba ni abajo" : corridasSup.Count == 0 ? "arriba" : "abajo")
                      + ": se dibuja sin ellas.");
        }

        if (izq is not ("CONTINUO" or "EXTREMO" or ""))
        {
            notas.Add($"«Apoyo izq» dice «{Txt("APOYO IZQ")}»: se dibuja como continuo.");
        }

        if (der is not ("CONTINUO" or "EXTREMO" or ""))
        {
            notas.Add($"«Apoyo der» dice «{Txt("APOYO DER")}»: se dibuja como continuo.");
        }

        var ancla = r.Ancla;
        var sub = new StringBuilder($"b × h = {Cm(trabe.B)} × {Cm(trabe.H)} cm · L = {(trabe.L / 100).ToString("0.00", Inv)} m entre ejes · Ln = {Cm(trabe.Ln)} cm");

        if (trabe.Ubicacion.Length > 0)
        {
            sub.Insert(0, trabe.Ubicacion + " · ");
        }

        return new RefuerzoMuroApp
        {
            Fila = ancla.Fila,
            Columna = ancla.Columna,
            Titulo = "Armado de la trabe",
            Subtitulo = sub.ToString(),
            Trabe = trabe,
            Notas = notas,
            Huella = "trabe|" + Hash(huella.ToString()),
        };
    }

    // ================================================================ los rotulos de la hoja

    /// <summary>
    /// Los textos fijos de la hoja (no las formulas), por renglon: el rotulo normalizado, su columna y donde esta
    /// su valor (la celda que sigue a su combinada). Tambien las tablas «Con varilla del: · Cantidad».
    /// </summary>
    private sealed class Rotulos
    {
        private readonly List<(string Texto, int Fila, int Columna, int ColumnaValor)> _r = new();
        private readonly HojaConFormato _hoja;

        public Rotulos(HojaConFormato hoja)
        {
            _hoja = hoja;
            var fin = new Dictionary<(int, int), int>();

            foreach (var m in hoja.Combinadas)
            {
                fin.TryAdd((m.Fila1, m.Columna1), m.Columna2);
            }

            foreach (var ((f, c), cel) in hoja.Celdas)
            {
                if (cel.EsFormula || cel.Valor is not string s || f > Renglones || c > 60)
                {
                    continue;
                }

                var n = Normal(s).TrimEnd('=').TrimEnd();

                if (n.Length > 0)
                {
                    _r.Add((n, f, c, (fin.TryGetValue((f, c), out var c2) ? c2 : c) + 1));
                }
            }

            _r.Sort((a, b) => a.Fila != b.Fila ? a.Fila.CompareTo(b.Fila) : a.Columna.CompareTo(b.Columna));
            EsTrabe = Fila("B") is not null && Fila("H") is not null && Fila("APOYO IZQ") is not null && Fila("AS CORRIDO SUPERIOR") is not null
                      && Fila("AS CORRIDO INFERIOR") is not null && Fila("BASTONES SUPERIORES IZQUIERDOS") is not null
                      && _r.Any(x => x.Texto.StartsWith("BASTONES: CORTES", StringComparison.Ordinal));
        }

        public bool EsTrabe { get; }

        /// <summary>El primer renglon (desde <paramref name="desde"/>) con un rotulo que es ese texto (o empieza con «texto (»).</summary>
        public int? Fila(string texto, int desde = 1) => Buscar(texto, desde) is { } x ? x.Fila : null;

        /// <summary>La celda del valor del primer rotulo igual a ese texto, desde un renglon.</summary>
        public (int Fila, int Columna)? Valor(string texto, int desde = 1) => Buscar(texto, desde) is { } x ? (x.Fila, x.ColumnaValor) : null;

        /// <summary>La columna del comentario que sigue al valor (el «<=OK» de la columna L), si la hoja la trae.</summary>
        public int? Comentario(int fila, int columnaValor)
        {
            var fin = _hoja.Combinadas.Where(m => m.Fila1 == fila && m.Columna1 == columnaValor).Select(m => (int?)m.Columna2).FirstOrDefault() ?? columnaValor;
            return fin + 1 <= 60 ? fin + 1 : null;
        }

        private (string Texto, int Fila, int Columna, int ColumnaValor)? Buscar(string texto, int desde)
        {
            foreach (var x in _r)
            {
                if (x.Fila >= desde && (x.Texto == texto || x.Texto.StartsWith(texto + " (", StringComparison.Ordinal)))
                {
                    return x;
                }
            }

            return null;
        }

        /// <summary>
        /// Una tabla de varillas: su titulo, y abajo el renglon de «Con varilla del:» y «Cantidad»; sus datos empiezan
        /// en el renglon siguiente.
        /// </summary>
        public (int Primera, int Varilla, int Cantidad)? Tabla(string titulo)
        {
            if (Buscar(titulo, 1) is not { } t)
            {
                return null;
            }

            var cabeza = _r.FirstOrDefault(x => x.Fila > t.Fila && x.Fila <= t.Fila + 3 && x.Texto.StartsWith("CON VARILLA", StringComparison.Ordinal));
            var cantidad = _r.FirstOrDefault(x => x.Fila == cabeza.Fila && x.Texto == "CANTIDAD");

            return cabeza.Fila == 0 || cantidad.Fila == 0 ? null : (cabeza.Fila + 1, cabeza.Columna, cantidad.Columna);
        }

        /// <summary>
        /// Donde va el dibujo: al final del apartado «BASTONES: CORTES Y LONGITUDES» (el ultimo «L bastón» de ese
        /// apartado), en su columna.
        /// </summary>
        public (int Fila, int Columna) Ancla
        {
            get
            {
                var t = _r.First(x => x.Texto.StartsWith("BASTONES: CORTES", StringComparison.Ordinal));
                var fin = _r.Where(x => x.Columna == t.Columna && x.Fila > t.Fila && x.Texto.StartsWith("REVISION POR", StringComparison.Ordinal))
                    .Select(x => (int?)x.Fila).FirstOrDefault() ?? (t.Fila + 40);
                var ultimo = _r.Where(x => x.Columna == t.Columna && x.Fila > t.Fila && x.Fila < fin).Select(x => x.Fila).DefaultIfEmpty(t.Fila).Max();
                return (ultimo, t.Columna);
            }
        }

        /// <summary>La tabla de varillas de la hoja («Varilla · Área · Ø (cm)»): numero → (area, diametro).</summary>
        public Dictionary<string, (double Area, double Db)> TablaDeVarillas(LibroCalculo calc, string hoja)
        {
            var res = new Dictionary<string, (double, double)>(StringComparer.Ordinal);
            var cab = _r.FirstOrDefault(x => x.Texto == "VARILLA" && _r.Any(y => y.Fila == x.Fila && y.Columna == x.Columna + 2 && y.Texto.StartsWith("O (CM)", StringComparison.Ordinal)));

            if (cab.Fila == 0)
            {
                return res;
            }

            for (var f = cab.Fila + 1; f <= cab.Fila + 20; f++)
            {
                var num = Texto(calc.Valor(hoja, f, cab.Columna)).Trim().TrimStart('#');

                if (num.Length == 0)
                {
                    break;
                }

                if (Numero(calc.Valor(hoja, f, cab.Columna + 1)) is double a && Numero(calc.Valor(hoja, f, cab.Columna + 2)) is double d && d > 0 && d < 10)
                {
                    res[num] = (a, d);
                }
            }

            return res;
        }
    }

    // ================================================================ ayudas

    private static string Normal(string? s) => RefuerzoDeHoja.Normal(s).Replace("Ø", "O", StringComparison.Ordinal);

    private static string Texto(object? v) => v switch
    {
        null => string.Empty,
        string s => s,
        double d => d.ToString("0.############", Inv),
        bool x => x ? "VERDADERO" : "FALSO",
        _ => v.ToString() ?? string.Empty,
    };

    private static double? Numero(object? v) => v switch
    {
        double d when double.IsFinite(d) => d,
        string s when double.TryParse(s.Trim().Replace(',', '.'), NumberStyles.Float, Inv, out var d) && double.IsFinite(d) => d,
        _ => null,
    };

    private static string Cm(double v) => Math.Round(v, 1).ToString("0.#", Inv);

    private static string Cifra(double v) => Math.Round(v, 3).ToString("0.###", Inv);

    private static string Hash(string s) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(s)))[..16];
}
