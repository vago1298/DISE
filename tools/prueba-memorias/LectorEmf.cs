using System.Globalization;
using System.Net;
using System.Text;

namespace CadLink.Pruebas;

// ============================================================================
//  UN LECTOR DE EMF PARA LA PRUEBA [11]
//
//  Lee un EMF ([MS-EMF]) registro por registro, sin nada de Windows, y revisa su estructura: el
//  encabezado (firma, version, total de bytes y de registros, casillas, marco en 0.01 mm, aparato de
//  referencia, descripcion), que cada registro mida un multiplo de 4 y lo que pide su tipo, que el
//  ultimo sea EMR_EOF con su SizeLast, y los objetos de GDI: cada uno se crea en una casilla libre,
//  se selecciona antes de usarse, no se borra mientras esta seleccionado y al final no queda
//  ninguno. Junta lo que se dibuja (rectangulos, poligonos, polilineas, elipses y textos) con la
//  brocha, la pluma, la letra, el color y la alineacion que tenia cada uno, y lo vuelve a dibujar en
//  SVG para mirarlo. Esta escrito aparte de EmfDeEscena, a partir del formato, para que no repita sus
//  errores.
// ============================================================================

/// <summary>Algo que el EMF dibuja, con el estado de GDI que tenia al dibujarse.</summary>
internal sealed record DibujoEmf(
    string Tipo, IReadOnlyList<(int X, int Y)> Puntos, uint? Relleno, uint? Pluma, int Grosor,
    string? Cadena = null, IReadOnlyList<int>? Avances = null, int Alto = 0, int Peso = 0, string? Letra = null, uint ColorTexto = 0,
    uint Alineacion = 0, IReadOnlyList<int>? Tramos = null);

internal sealed class LectorEmf
{
    private const uint Stock = 0x80000000;

    public List<string> Problemas { get; } = new();

    public List<DibujoEmf> Dibujos { get; } = new();

    /// <summary>Cuantos registros de cada tipo (por su nombre).</summary>
    public Dictionary<string, int> Tipos { get; } = new(StringComparer.Ordinal);

    public int Registros { get; private set; }

    public int Bytes { get; private set; }

    public (int L, int T, int R, int B) Limites { get; private set; }

    public (int L, int T, int R, int B) Marco { get; private set; }

    public (int X, int Y) Aparato { get; private set; }

    public (int X, int Y) Milimetros { get; private set; }

    public int Casillas { get; private set; }

    public string Descripcion { get; private set; } = string.Empty;

    /// <summary>Objetos creados, seleccionados y borrados (por clase: brocha, pluma, letra).</summary>
    public int Creados { get; private set; }

    public int Borrados { get; private set; }

    public int SinSeleccionar { get; private set; }

    public bool Bien => Problemas.Count == 0;

    private static readonly Dictionary<uint, string> Nombres = new()
    {
        [1] = "HEADER", [14] = "EOF", [17] = "SETMAPMODE", [18] = "SETBKMODE", [19] = "SETPOLYFILLMODE", [22] = "SETTEXTALIGN", [24] = "SETTEXTCOLOR",
        [37] = "SELECTOBJECT", [38] = "CREATEPEN", [39] = "CREATEBRUSHINDIRECT", [40] = "DELETEOBJECT", [42] = "ELLIPSE", [43] = "RECTANGLE",
        [82] = "EXTCREATEFONTINDIRECTW", [84] = "EXTTEXTOUTW", [86] = "POLYGON16", [87] = "POLYLINE16", [90] = "POLYPOLYLINE16", [70] = "COMMENT", [21] = "SETSTRETCHBLTMODE", [81] = "STRETCHDIBITS",
    };

    private sealed class Objeto
    {
        public required string Clase { get; init; }

        public uint Color { get; init; }

        public bool Nulo { get; init; }

        public int Grosor { get; init; }

        public int Alto { get; init; }

        public int Peso { get; init; }

        public string Letra { get; init; } = string.Empty;

        public bool Seleccionado { get; set; }
    }

    public static LectorEmf Leer(byte[] b)
    {
        var l = new LectorEmf();
        l.Recorrer(b);
        return l;
    }

    private void Mal(string que) => Problemas.Add(que);

    private void Recorrer(byte[] b)
    {
        Bytes = b.Length;

        if (b.Length < 108 || U(b, 0) != 1)
        {
            Mal("no empieza con EMR_HEADER");
            return;
        }

        // ---- el encabezado
        var tamano = (int)U(b, 4);
        Limites = (I(b, 8), I(b, 12), I(b, 16), I(b, 20));
        Marco = (I(b, 24), I(b, 28), I(b, 32), I(b, 36));

        if (U(b, 40) != 0x464D4520)
        {
            Mal("sin la firma « EMF»");
        }

        if (U(b, 44) != 0x00010000)
        {
            Mal($"version {U(b, 44):X}");
        }

        if (U(b, 48) != b.Length)
        {
            Mal($"el encabezado dice {U(b, 48)} bytes y el archivo tiene {b.Length}");
        }

        var registrosDichos = (int)U(b, 52);
        Casillas = BitConverter.ToUInt16(b, 56);

        if (BitConverter.ToUInt16(b, 58) != 0)
        {
            Mal("Reserved del encabezado no es cero");
        }

        var nDesc = (int)U(b, 60);
        var offDesc = (int)U(b, 64);

        if (nDesc > 0 && (offDesc < 88 || offDesc + (2 * nDesc) > tamano))
        {
            Mal("la descripción no cabe en el encabezado");
        }
        else if (nDesc > 0)
        {
            Descripcion = Encoding.Unicode.GetString(b, offDesc, 2 * nDesc);
        }

        if (U(b, 68) != 0)
        {
            Mal("trae paleta");
        }

        Aparato = (I(b, 72), I(b, 76));
        Milimetros = (I(b, 80), I(b, 84));

        if (Aparato.X <= 0 || Aparato.Y <= 0 || Milimetros.X <= 0 || Milimetros.Y <= 0)
        {
            Mal("el aparato de referencia no tiene medidas");
        }

        if (tamano >= 108 && (I(b, 100) != Milimetros.X * 1000 || I(b, 104) != Milimetros.Y * 1000))
        {
            Mal("los micrómetros del aparato no son sus milímetros × 1000");
        }

        if (Marco.R <= Marco.L || Marco.B <= Marco.T)
        {
            Mal("el marco está vacío");
        }

        // Los limites (unidades del aparato) y el marco (0.01 mm) dicen lo mismo con la resolucion del aparato.
        var porMmX = Aparato.X / (double)Milimetros.X;
        var porMmY = Aparato.Y / (double)Milimetros.Y;

        if (Math.Abs(((Limites.R - Limites.L + 1) / porMmX * 100) - (Marco.R - Marco.L)) > 2
            || Math.Abs(((Limites.B - Limites.T + 1) / porMmY * 100) - (Marco.B - Marco.T)) > 2)
        {
            Mal($"los límites {Limites} no corresponden con el marco {Marco}");
        }

        // ---- los registros
        var tabla = new Objeto?[Math.Max(1, Casillas)];
        var sel = new Dictionary<string, uint>(StringComparer.Ordinal);
        uint colorTexto = 0, alineacion = 0;
        var pos = 0;
        var fin = false;

        while (pos < b.Length)
        {
            if (fin)
            {
                Mal($"hay registros después de EMR_EOF (byte {pos})");
                break;
            }

            if (pos + 8 > b.Length)
            {
                Mal($"el registro del byte {pos} no cabe");
                break;
            }

            var tipo = U(b, pos);
            var t = (int)U(b, pos + 4);

            if (t < 8 || t % 4 != 0 || pos + t > b.Length)
            {
                Mal($"el registro {Registros + 1} (tipo {tipo}) mide {t} bytes (debe ser múltiplo de 4, de 8 o más y caber)");
                break;
            }

            Registros++;
            var nombre = Nombres.TryGetValue(tipo, out var n) ? n : "tipo " + tipo;
            Tipos[nombre] = Tipos.GetValueOrDefault(nombre) + 1;

            void Mide(int esperado)
            {
                if (t != esperado)
                {
                    Mal($"{nombre} (registro {Registros}) mide {t} bytes y debe medir {esperado}");
                }
            }

            uint? Brocha() => sel.TryGetValue("brocha", out var h) ? h == Stock + 5 ? null : h >= Stock ? 0xFFFFFFu : tabla[h]!.Nulo ? null : tabla[h]!.Color : 0xFFFFFFu;

            (uint? Color, int Grosor) Pluma() => sel.TryGetValue("pluma", out var h)
                ? h == Stock + 8 ? (null, 0) : h >= Stock ? (0u, 1) : tabla[h]!.Nulo ? (null, 0) : (tabla[h]!.Color, tabla[h]!.Grosor)
                : (0u, 1);

            switch (tipo)
            {
                case 1:
                    if (Registros != 1)
                    {
                        Mal("EMR_HEADER fuera de lugar");
                    }

                    break;

                case 14:
                    Mide(20);

                    if (U(b, pos + 8) != 0 || U(b, pos + 16) != t)
                    {
                        Mal("EMR_EOF: sin paleta y SizeLast = su tamaño");
                    }

                    fin = true;
                    break;

                case 17 or 18 or 19 or 21:
                    Mide(12);
                    break;

                case 81:
                {
                    // EMR_STRETCHDIBITS (ronda 26): el BITMAPINFOHEADER y los pixeles dentro del registro, con sus medidas.
                    var (offBmi, cbBmi, offBits, cbBits) = ((int)U(b, pos + 48), (int)U(b, pos + 52), (int)U(b, pos + 56), (int)U(b, pos + 60));

                    if (offBmi < 80 || cbBmi < 40 || offBmi + cbBmi > t || offBits + cbBits > t || U(b, pos + offBmi) != 40)
                    {
                        Mal($"STRETCHDIBITS (registro {Registros}): la imagen no cabe en el registro");
                        break;
                    }

                    var (bw, bh, bits) = (I(b, pos + offBmi + 4), I(b, pos + offBmi + 8), BitConverter.ToUInt16(b, pos + offBmi + 14));

                    if (bits != 24 || bw <= 0 || bh <= 0 || cbBits != ((bw * 3) + 3) / 4 * 4 * bh)
                    {
                        Mal($"STRETCHDIBITS (registro {Registros}): {bw} × {bh} de {bits} bits con {cbBits} bytes");
                    }

                    var (x0, y0) = (I(b, pos + 24), I(b, pos + 28));
                    Dibujos.Add(new DibujoEmf("imagen", new[] { (x0, y0), (x0 + I(b, pos + 72), y0 + I(b, pos + 76)) }, null, null, 0, Cadena: $"{bw}x{bh}"));
                    break;
                }

                case 22:
                    Mide(12);
                    alineacion = U(b, pos + 8);
                    break;

                case 24:
                    Mide(12);
                    colorTexto = U(b, pos + 8);
                    break;

                case 39 or 38 or 82:
                {
                    var ih = U(b, pos + 8);
                    Objeto o;

                    if (tipo == 39)
                    {
                        Mide(24);
                        o = new Objeto { Clase = "brocha", Nulo = U(b, pos + 12) == 1, Color = U(b, pos + 16) };
                    }
                    else if (tipo == 38)
                    {
                        Mide(28);
                        o = new Objeto { Clase = "pluma", Nulo = U(b, pos + 12) == 5, Grosor = I(b, pos + 16), Color = U(b, pos + 24) };
                    }
                    else
                    {
                        if (t < 12 + 92)
                        {
                            Mal("EXTCREATEFONTINDIRECTW sin su LOGFONTW");
                            break;
                        }

                        var cara = Encoding.Unicode.GetString(b, pos + 12 + 28, 64).Split('\0')[0];
                        o = new Objeto { Clase = "letra", Alto = I(b, pos + 12), Peso = I(b, pos + 12 + 16), Letra = cara };
                    }

                    if (ih == 0 || ih >= tabla.Length)
                    {
                        Mal($"{nombre} en la casilla {ih}, y el encabezado dice {Casillas} casillas");
                    }
                    else if (tabla[ih] is not null)
                    {
                        Mal($"{nombre} en la casilla {ih}, que está ocupada");
                    }
                    else
                    {
                        tabla[ih] = o;
                        Creados++;
                    }

                    break;
                }

                case 37:
                {
                    Mide(12);
                    var ih = U(b, pos + 8);

                    if (ih >= Stock)
                    {
                        var clase = (ih - Stock) switch { <= 5 => "brocha", <= 8 => "pluma", _ => "letra" };
                        sel[clase] = ih;
                    }
                    else if (ih >= tabla.Length || tabla[ih] is not { } o)
                    {
                        Mal($"EMR_SELECTOBJECT de la casilla {ih}, que está vacía");
                    }
                    else
                    {
                        sel[o.Clase] = ih;
                        o.Seleccionado = true;
                    }

                    break;
                }

                case 40:
                {
                    Mide(12);
                    var ih = U(b, pos + 8);

                    if (ih >= tabla.Length || tabla[ih] is not { } o)
                    {
                        Mal($"EMR_DELETEOBJECT de la casilla {ih}, que está vacía");
                    }
                    else if (sel.TryGetValue(o.Clase, out var s) && s == ih)
                    {
                        Mal($"EMR_DELETEOBJECT de la casilla {ih} mientras está seleccionada");
                    }
                    else
                    {
                        if (!o.Seleccionado)
                        {
                            SinSeleccionar++;
                        }

                        tabla[ih] = null;
                        Borrados++;
                    }

                    break;
                }

                case 42 or 43:
                {
                    Mide(24);
                    var (pc, pg) = Pluma();
                    Dibujos.Add(new DibujoEmf(tipo == 42 ? "elipse" : "rectangulo", new[] { (I(b, pos + 8), I(b, pos + 12)), (I(b, pos + 16), I(b, pos + 20)) },
                        Brocha(), pc, pg));
                    break;
                }

                case 86 or 87:
                {
                    var cuantos = (int)U(b, pos + 24);
                    Mide(28 + (4 * cuantos));
                    var puntos = new List<(int, int)>(cuantos);

                    for (var i = 0; i < cuantos && pos + 28 + (4 * i) + 4 <= b.Length; i++)
                    {
                        puntos.Add((BitConverter.ToInt16(b, pos + 28 + (4 * i)), BitConverter.ToInt16(b, pos + 30 + (4 * i))));
                    }

                    Caja(b, pos, puntos, nombre);
                    var (pc, pg) = Pluma();
                    Dibujos.Add(new DibujoEmf(tipo == 86 ? "poligono" : "polilinea", puntos, tipo == 86 ? Brocha() : null, pc, pg));
                    break;
                }

                case 90:
                {
                    var nPolis = (int)U(b, pos + 24);
                    var total = (int)U(b, pos + 28);
                    Mide(32 + (4 * nPolis) + (4 * total));
                    var tramos = Enumerable.Range(0, nPolis).Select(i => (int)U(b, pos + 32 + (4 * i))).ToList();

                    if (tramos.Sum() != total)
                    {
                        Mal("POLYPOLYLINE16: los tramos no suman sus puntos");
                    }

                    var base0 = pos + 32 + (4 * nPolis);
                    var puntos = Enumerable.Range(0, total).Select(i => ((int)BitConverter.ToInt16(b, base0 + (4 * i)), (int)BitConverter.ToInt16(b, base0 + (4 * i) + 2))).ToList();
                    var (pc, pg) = Pluma();
                    Dibujos.Add(new DibujoEmf("punteada", puntos, null, pc, pg, Tramos: tramos));
                    break;
                }

                case 84:
                {
                    var nChars = (int)U(b, pos + 44);
                    var offString = (int)U(b, pos + 48);
                    var opciones = U(b, pos + 52);
                    var offDx = (int)U(b, pos + 72);

                    if ((opciones & 0x100) != 0)
                    {
                        Mal("EXTTEXTOUTW con ETO_NO_RECT: este lector espera el rectángulo");
                    }

                    if (offString < 76 || offString + (2 * nChars) > t || offDx % 4 != 0 || (nChars > 0 && (offDx < offString + (2 * nChars) || offDx + (4 * nChars) > t)))
                    {
                        Mal($"EXTTEXTOUTW (registro {Registros}): la cadena o los avances no caben en el registro");
                        break;
                    }

                    var cadena = Encoding.Unicode.GetString(b, pos + offString, 2 * nChars);
                    var avances = Enumerable.Range(0, nChars).Select(i => I(b, pos + offDx + (4 * i))).ToList();
                    var h = sel.TryGetValue("letra", out var hl) && hl < Stock ? tabla[hl] : null;

                    if (h is null)
                    {
                        Mal($"EXTTEXTOUTW «{cadena}» sin una letra propia seleccionada");
                    }

                    Dibujos.Add(new DibujoEmf("texto", new[] { (I(b, pos + 36), I(b, pos + 40)) }, null, null, 0, cadena, avances, h?.Alto ?? 0, h?.Peso ?? 0,
                        h?.Letra, colorTexto, alineacion));
                    break;
                }

                default:
                    Mal($"registro de tipo {tipo} que este lector no conoce");
                    break;
            }

            pos += t;
        }

        if (!fin)
        {
            Mal("no termina con EMR_EOF");
        }

        if (registrosDichos != Registros)
        {
            Mal($"el encabezado dice {registrosDichos} registros y hay {Registros}");
        }

        var quedan = tabla.Count(o => o is not null);

        if (quedan > 0)
        {
            Mal($"quedan {quedan} objetos sin borrar");
        }

        if (SinSeleccionar > 0)
        {
            Mal($"{SinSeleccionar} objetos se borraron sin haberse seleccionado nunca");
        }
    }

    /// <summary>Los Bounds de un poligono o polilinea contienen sus puntos.</summary>
    private void Caja(byte[] b, int pos, List<(int X, int Y)> puntos, string nombre)
    {
        if (puntos.Count == 0)
        {
            return;
        }

        var (l, t, r, bb) = (I(b, pos + 8), I(b, pos + 12), I(b, pos + 16), I(b, pos + 20));

        if (puntos.Min(p => p.X) < l || puntos.Max(p => p.X) > r || puntos.Min(p => p.Y) < t || puntos.Max(p => p.Y) > bb)
        {
            Mal($"los Bounds de un {nombre} no contienen sus puntos");
        }
    }

    private static uint U(byte[] b, int i) => BitConverter.ToUInt32(b, i);

    private static int I(byte[] b, int i) => BitConverter.ToInt32(b, i);

    // ---------------------------------------------------------------- de vuelta a SVG

    private static string Color(uint c) => $"#{c & 0xFF:X2}{(c >> 8) & 0xFF:X2}{(c >> 16) & 0xFF:X2}";

    /// <summary>
    /// Lo que se leyo, dibujado otra vez en SVG en las unidades del EMF (0.01 mm) y a 96 ppp en la
    /// pagina: cada texto con sus avances (como lo pone GDI con su arreglo Dx) y su alineacion.
    /// </summary>
    public string Svg()
    {
        var inv = CultureInfo.InvariantCulture;
        var w = Marco.R - Marco.L;
        var h = Marco.B - Marco.T;
        var sb = new StringBuilder(256 * 1024);
        sb.Append("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"").Append((w / 100.0 / 25.4 * 96).ToString("0.#", inv)).Append("\" height=\"")
          .Append((h / 100.0 / 25.4 * 96).ToString("0.#", inv)).Append("\" viewBox=\"").Append(Marco.L).Append(' ').Append(Marco.T).Append(' ')
          .Append(w).Append(' ').Append(h).Append("\">\n");

        string Trazo(DibujoEmf d) => d.Pluma is { } p ? $" stroke=\"{Color(p)}\" stroke-width=\"{d.Grosor}\" stroke-linejoin=\"round\" stroke-linecap=\"round\"" : " stroke=\"none\"";
        string Relleno(DibujoEmf d) => d.Relleno is { } r ? $" fill=\"{Color(r)}\"" : " fill=\"none\"";
        string Puntos(IEnumerable<(int X, int Y)> p) => string.Join(" ", p.Select(q => q.X + "," + q.Y));

        foreach (var d in Dibujos)
        {
            switch (d.Tipo)
            {
                case "rectangulo":
                    sb.Append("<rect x=\"").Append(d.Puntos[0].X).Append("\" y=\"").Append(d.Puntos[0].Y).Append("\" width=\"").Append(d.Puntos[1].X - d.Puntos[0].X)
                      .Append("\" height=\"").Append(d.Puntos[1].Y - d.Puntos[0].Y).Append('"').Append(Relleno(d)).Append(Trazo(d)).Append("/>\n");
                    break;
                case "elipse":
                    sb.Append("<ellipse cx=\"").Append((d.Puntos[0].X + d.Puntos[1].X) / 2.0).Append("\" cy=\"").Append((d.Puntos[0].Y + d.Puntos[1].Y) / 2.0)
                      .Append("\" rx=\"").Append((d.Puntos[1].X - d.Puntos[0].X) / 2.0).Append("\" ry=\"").Append((d.Puntos[1].Y - d.Puntos[0].Y) / 2.0).Append('"')
                      .Append(Relleno(d)).Append(Trazo(d)).Append("/>\n");
                    break;
                case "poligono":
                    sb.Append("<polygon points=\"").Append(Puntos(d.Puntos)).Append('"').Append(Relleno(d)).Append(Trazo(d)).Append("/>\n");
                    break;
                case "polilinea":
                    sb.Append("<polyline points=\"").Append(Puntos(d.Puntos)).Append("\" fill=\"none\"").Append(Trazo(d)).Append("/>\n");
                    break;
                case "punteada":
                {
                    var i = 0;

                    foreach (var n in d.Tramos!)
                    {
                        sb.Append("<polyline points=\"").Append(Puntos(d.Puntos.Skip(i).Take(n))).Append("\" fill=\"none\"").Append(Trazo(d)).Append("/>\n");
                        i += n;
                    }

                    break;
                }
                case "texto":
                {
                    // Donde lo pone GDI: desde su punto, a la izquierda, al centro o a la derecha segun la
                    // alineacion, y tan ancho como suman sus avances (Dx). Sin Arial en la maquina, la letra que
                    // haya se estira a ese ancho (textLength) en lugar de dejar huecos entre letras.
                    var total = d.Avances!.Sum();
                    var x0 = (d.Alineacion & 6) switch { 6 => d.Puntos[0].X - (total / 2.0), 2 => d.Puntos[0].X - total, _ => d.Puntos[0].X };
                    sb.Append("<text x=\"").Append(x0.ToString("0.#", inv)).Append("\" y=\"").Append(d.Puntos[0].Y).Append("\" textLength=\"").Append(total)
                      .Append("\" lengthAdjust=\"spacingAndGlyphs\" font-family=\"").Append(d.Letra)
                      .Append(", Liberation Sans, Helvetica, sans-serif\" font-size=\"").Append(Math.Abs(d.Alto)).Append('"')
                      .Append(d.Peso >= 600 ? " font-weight=\"bold\"" : string.Empty).Append(" fill=\"").Append(Color(d.ColorTexto)).Append("\">")
                      .Append(WebUtility.HtmlEncode(d.Cadena)).Append("</text>\n");
                    break;
                }
            }
        }

        sb.Append("</svg>\n");
        return sb.ToString();
    }
}
