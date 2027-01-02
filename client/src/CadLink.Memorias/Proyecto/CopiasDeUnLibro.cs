using System.Globalization;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Proyecto;

// ============================================================================
//  LAS COPIAS DE UN MISMO LIBRO VAN EN UNA SOLA SECCION
//
//  Un libro del catalogo se puede copiar varias veces a la memoria («Copia nueva»: una por trabe, por
//  zapata, por columna de otras dimensiones). Cada copia es una SeccionMemoria propia, con sus hojas,
//  sus rangos, su texto y sus figuras, y asi se sigue guardando: no se junta nada en el archivo y no se
//  pierde nada de lo que el usuario escribio o palomeo en cada una.
//
//  Lo que cambia es como salen. En los capitulos 3, 4 y 5 (sistema de piso, diseño de elementos y
//  cimentacion) las copias del mismo libro (misma entrada del catalogo) en el mismo capitulo son UNA sola
//  seccion, como pidio el usuario: «no dupliques el capitulo si hay mas de una seccion del mismo elemento
//  ... todo lo de trabes para este ejemplo debe ser en el 4.2», y despues «si junta las losas aunque sean
//  del mismo libro» (dos copias de LOSA MACIZA son una sola 3.1). La primera copia (la cabeza) da el numero, el titulo
//  y el texto; despues va cada copia una tras otra, con un subtitulo sin numero que la distingue
//  (ArmadorMemoria.Subtitulos). En el indice, en la portada del capitulo y en la lista de la ventana
//  sale una vez; las figuras siguen la numeracion del capitulo.
//
//  Ademas, las secciones de los libros del catalogo van en el orden del catalogo dentro de su capitulo
//  (4.1 muros, 4.2 trabes, 4.3 cadenas y castillos, 4.4 viga de acero, como la memoria modelo), al
//  agregarlas y, una vez, al abrir una memoria de antes. Lo que se mueva despues con «Subir» y «Bajar»
//  se respeta, salvo que una copia no se puede separar de las otras de su libro: sale con ellas.
// ============================================================================

/// <summary>Una seccion que es copia de un libro que va varias veces: la primera copia, su lugar (0 = la primera) y cuantas son.</summary>
public readonly record struct CopiaDeLibro(SeccionMemoria Cabeza, int Orden, int Total);

public static partial class EditorMemoria
{
    /// <summary>Los capitulos donde las copias de un mismo libro van en una sola seccion.</summary>
    public static readonly IReadOnlySet<string> CapitulosQueJuntan = new HashSet<string>(StringComparer.Ordinal) { "piso", "elementos", "cimentacion" };

    /// <summary>
    /// La seccion se junta con las otras copias de su libro: es una seccion (nivel 2) con libro de Excel y de
    /// una entrada del catalogo de los capitulos 3, 4 o 5. Un libro propio, un lugar de la memoria modelo o
    /// una subseccion salen como siempre.
    /// </summary>
    public static bool SeJunta(SeccionMemoria s) =>
        s.Nivel == 2 && s.Fuente is { Archivo.Length: > 0 } && CatalogoMemoria.Buscar(s.Plantilla) is { } e && CapitulosQueJuntan.Contains(e.Capitulo);

    /// <summary>
    /// Las copias de los libros que van mas de una vez en el mismo capitulo, en el orden de la lista: para
    /// cada una, la primera de su libro, su lugar y cuantas son. Las secciones que van solas no estan.
    /// </summary>
    public static Dictionary<SeccionMemoria, CopiaDeLibro> Copias(IReadOnlyList<SeccionMemoria> secciones)
    {
        var res = new Dictionary<SeccionMemoria, CopiaDeLibro>();

        foreach (var grupo in GruposDeCopias(secciones))
        {
            for (var k = 0; k < grupo.Count; k++)
            {
                res[grupo[k]] = new CopiaDeLibro(grupo[0], k, grupo.Count);
            }
        }

        return res;
    }

    /// <summary>Las copias de cada libro que va mas de una vez en un capitulo, en el orden de la lista.</summary>
    private static List<List<SeccionMemoria>> GruposDeCopias(IReadOnlyList<SeccionMemoria> secciones)
    {
        var res = new List<List<SeccionMemoria>>();
        var capitulo = 0;
        var porLibro = new Dictionary<(int, string), List<SeccionMemoria>>();

        foreach (var s in secciones)
        {
            if (Math.Clamp(s.Nivel, 1, 3) == 1)
            {
                capitulo++;
                continue;
            }

            if (!SeJunta(s))
            {
                continue;
            }

            var clave = (capitulo, s.Plantilla!);

            if (!porLibro.TryGetValue(clave, out var grupo))
            {
                porLibro[clave] = grupo = new List<SeccionMemoria>();
                res.Add(grupo);
            }

            grupo.Add(s);
        }

        res.RemoveAll(g => g.Count < 2);
        return res;
    }

    /// <summary>
    /// La lista con las copias de cada libro juntas: cada copia (con sus subsecciones, si tiene) va justo
    /// despues de la anterior de su libro en el mismo capitulo. Lo demas queda en su orden.
    /// </summary>
    public static List<SeccionMemoria> Agrupar(List<SeccionMemoria> secciones)
    {
        var res = new List<SeccionMemoria>(secciones.Count);
        var i = 0;

        while (i < secciones.Count)
        {
            // Un capitulo (o lo que va antes del primero): su titulo y lo que no es seccion.
            var inicio = i;

            if (Math.Clamp(secciones[i].Nivel, 1, 3) == 1)
            {
                i++;
            }

            while (i < secciones.Count && Math.Clamp(secciones[i].Nivel, 1, 3) == 3)
            {
                i++;
            }

            res.AddRange(secciones.Skip(inicio).Take(i - inicio));

            // Sus secciones, cada una con sus subsecciones; las copias de un libro, en el grupo de la primera.
            var grupos = new List<List<SeccionMemoria>>();
            var deLibro = new Dictionary<string, List<SeccionMemoria>>(StringComparer.Ordinal);

            while (i < secciones.Count && Math.Clamp(secciones[i].Nivel, 1, 3) != 1)
            {
                var s = secciones[i];
                var bloque = new List<SeccionMemoria> { s };
                i++;

                while (i < secciones.Count && Math.Clamp(secciones[i].Nivel, 1, 3) == 3)
                {
                    bloque.Add(secciones[i]);
                    i++;
                }

                if (SeJunta(s) && deLibro.TryGetValue(s.Plantilla!, out var grupo))
                {
                    grupo.AddRange(bloque);
                    continue;
                }

                grupos.Add(bloque);

                if (SeJunta(s))
                {
                    deLibro[s.Plantilla!] = bloque;
                }
            }

            foreach (var g in grupos)
            {
                res.AddRange(g);
            }
        }

        return res;
    }

    /// <summary>
    /// Al abrir una memoria: las copias de un mismo libro que quedaron separadas (una segunda trabe agregada
    /// despues de otra cosa, o movida) se ponen juntas en la lista, detras de la primera. Solo se mueven
    /// secciones enteras. Devuelve si movio algo.
    /// </summary>
    public static bool JuntarCopias(ProyectoMemoria p)
    {
        var juntas = Agrupar(p.Secciones);

        if (juntas.SequenceEqual(p.Secciones))
        {
            return false;
        }

        p.Secciones = juntas;
        return true;
    }

    /// <summary>
    /// Pone las secciones de los libros del catalogo en el orden del catalogo dentro de cada capitulo, sin
    /// mover las demas (un lugar de la memoria modelo, una seccion propia): las del catalogo se reparten,
    /// en orden, en los lugares que ya ocupaban. Cada una se mueve con sus subsecciones. Devuelve si movio algo.
    /// </summary>
    public static bool OrdenarDelCatalogo(ProyectoMemoria p)
    {
        var res = new List<SeccionMemoria>(p.Secciones.Count);
        var lista = p.Secciones;
        var i = 0;

        while (i < lista.Count)
        {
            var inicio = i;

            if (Math.Clamp(lista[i].Nivel, 1, 3) == 1)
            {
                i++;
            }

            while (i < lista.Count && Math.Clamp(lista[i].Nivel, 1, 3) == 3)
            {
                i++;
            }

            res.AddRange(lista.Skip(inicio).Take(i - inicio));
            var bloques = new List<List<SeccionMemoria>>();

            while (i < lista.Count && Math.Clamp(lista[i].Nivel, 1, 3) != 1)
            {
                var bloque = new List<SeccionMemoria> { lista[i] };
                i++;

                while (i < lista.Count && Math.Clamp(lista[i].Nivel, 1, 3) == 3)
                {
                    bloque.Add(lista[i]);
                    i++;
                }

                bloques.Add(bloque);
            }

            // Los lugares de los libros del catalogo, y sus bloques en el orden del catalogo (estable: dos
            // copias del mismo libro quedan como estaban).
            var lugares = Enumerable.Range(0, bloques.Count).Where(k => OrdenEnElCatalogo(bloques[k][0]) >= 0).ToList();
            var ordenados = lugares.Select(k => bloques[k]).OrderBy(b => OrdenEnElCatalogo(b[0])).ToList();

            for (var k = 0; k < lugares.Count; k++)
            {
                bloques[lugares[k]] = ordenados[k];
            }

            foreach (var b in bloques)
            {
                res.AddRange(b);
            }
        }

        if (res.SequenceEqual(p.Secciones))
        {
            return false;
        }

        p.Secciones = res;
        return true;
    }

    /// <summary>El lugar de la entrada de la seccion en el catalogo (0, 1, 2...), o -1 si no es de un libro del catalogo.</summary>
    private static int OrdenEnElCatalogo(SeccionMemoria s)
    {
        if (s.Fuente is null || s.Plantilla is null)
        {
            return -1;
        }

        for (var k = 0; k < CatalogoMemoria.Hojas.Count; k++)
        {
            if (CatalogoMemoria.Hojas[k].Clave == s.Plantilla)
            {
                return k;
            }
        }

        return -1;
    }

    /// <summary>
    /// Donde va una seccion nueva dentro de su capitulo (las secciones entre «desde» y «hasta»): antes de la
    /// primera seccion de un libro que el catalogo pone despues; si no hay, al final («hasta»).
    /// </summary>
    private static int LugarEnElCapitulo(ProyectoMemoria p, int desde, int hasta, SeccionMemoria s)
    {
        var suyo = CatalogoMemoria.Hojas.ToList().FindIndex(h => h.Clave == s.Plantilla);

        if (suyo < 0 || s.Nivel != 2)
        {
            return hasta;
        }

        for (var j = desde; j < hasta; j++)
        {
            var x = p.Secciones[j];

            if (Math.Clamp(x.Nivel, 1, 3) == 2 && x.Fuente is not null && OrdenEnElCatalogo(x) > suyo)
            {
                return j;
            }
        }

        return hasta;
    }
}

/// <summary>
/// Como se llama cada copia de un libro dentro de su seccion: lo que dice su hoja (el renglon «Trabe =»,
/// «Zapata =», «Columna =» del RESULTADO de los libros con las NTC 2023, con las medidas) o, si no lo dice,
/// el elemento y su numero («Trabe 2»).
/// </summary>
public static class CopiasDeUnLibro
{
    /// <summary>
    /// Por entrada del catalogo: el elemento («Trabe»), la hoja donde se lee su nombre (null = sin nombre en
    /// la hoja), el rotulo del renglon (en la columna B, «Trabe =») y como se arma el subtitulo con lo que dice.
    /// </summary>
    private sealed record Descripcion(string Elemento, string? Hoja = null, string? Rotulo = null, Func<Func<string, string?>, string?>? Armar = null)
    {
        /// <summary>
        /// Para los libros con varias hojas del mismo elemento (los tableros de LOSA MACIZA, la escalera de rampa y la
        /// dentada): el subtitulo con lo que dicen las hojas de la copia (los rotulos de cada una, en el orden de la copia).
        /// </summary>
        public Func<IReadOnlyList<(string Hoja, Func<string, string?> Valor)>, string?>? DeSusHojas { get; init; }
    }

    private static readonly Dictionary<string, Descripcion> PorClave = new(StringComparer.Ordinal)
    {
        // TRABE: «Trabe =» dice la trabe (o la envolvente de las que se leyeron de ETABS); b y h, sus medidas.
        ["trabes"] = new("Trabe", "TRABE", "Trabe =", v => Unir("Trabe", Corto(v("Trabe =")), Medidas(v("b ="), v("h =")))),
        // «Trabe 30 × 60 cm · ductilidad alta…»: hasta el primer «·».
        ["trabes-ductiles"] = new("Trabe", "TRABE DÚCTIL", "Trabe =", v => Primero(v("Trabe ="))),
        // «Columna de 40 × 50 cm (b en x, h en y), H = …»: hasta el parentesis.
        ["columnas-concreto"] = new("Columna", "COLUMNA", "Columna =", v => Primero(v("Columna ="))),
        ["muros-concreto"] = new("Muro", "MURO", "Muro =", v => Primero(v("Muro ="))),
        // «Z-1 CENTRAL: 2.60 × 2.90 m, h = 60 cm, …».
        ["zapata-aislada"] = new("Zapata", "ZAPATA AISLADA", "Zapata =", v => ConElemento("Zapata", Primero(v("Zapata =")))),
        // «ZC-1: L = 5.10 m · B = 2.00 m · h = 70 cm · …»: el nombre con su largo y su ancho.
        ["zapata-combinada"] = new("Zapata combinada", "ZAPATA COMBINADA", "Zapata =", v => ConElemento("Zapata", Primeros(v("Zapata ="), 2))),
        ["zapata-corrida"] = new("Zapata corrida", "ZAPATA CENTRAL", "Zapata =", v => Primeros(v("Zapata ="), 2)),
        // «Cimiento central de piedra braza: corona 30 cm · base 80 cm · …».
        ["cimiento-piedra"] = new("Cimiento", "CIMIENTO DE PIEDRA", "Cimiento =", v => Primeros(v("Cimiento ="), 2)),
        ["viga-hss"] = new("Viga", "VIGA OR", "Identificación =", v => Unir("Viga", Corto(v("Identificación =")), v("Perfil OR (hoja IMCA5) ="))),
        // El capitulo 3. LOSA MACIZA trae una hoja por tablero («Identificación del tablero =» en C7): los de la copia.
        ["losa-maciza"] = new("Losa maciza") { DeSusHojas = hs => Corto(string.Join(", ", hs.Select(h => h.Valor("Identificación del tablero =")).Where(t => !string.IsNullOrWhiteSpace(t)))) },
        // La escalera de rampa o la dentada (o las dos), con su geometria: «7 peraltes de 18.0 cm».
        ["escalera"] = new("Escalera") { DeSusHojas = Escaleras },
        // «h = 12 cm · 3 claros (3.00, 3.20, 3.00 m) · volado der. 1.00 m · f'c 250»: el espesor y los claros.
        ["losa-una-direccion"] = new("Losa", "LOSA EN UNA DIRECCION", "Losa =", v => ConElemento("Losa", Pedazos(v("Losa ="), 2))),
        // «5.00 × 6.00 m entre ejes (m = 0.826) · De esquina (…) · caso I (monolítica) · h = 13 cm · f'c 250»: el tablero y su h.
        ["losa-dos-direcciones"] = new("Tablero", "LOSA EN DOS DIRECCIONES", "Tablero =", v => Tablero(v("Tablero ="))),
        // DATOS C8 «Elemento / nivel =» (Losa de entrepiso N1).
        ["losa-nervada"] = new("Losa nervada", "DATOS", "Elemento / nivel =", v => ConElemento("Losa", Corto(v("Elemento / nivel =")))),
        ["muros"] = new("Revisión de muros"),
        ["cadenas"] = new("Cadenas y castillos"),
        ["acero"] = new("Viga de acero"),
        ["losa-cimentacion"] = new("Losa de cimentación"),
    };

    /// <summary>El elemento de una copia, para «Trabe 2» («Cálculo» si el catalogo no lo dice).</summary>
    public static string Elemento(string? clave) =>
        clave is not null && PorClave.TryGetValue(clave, out var d) ? d.Elemento : "Cálculo";

    /// <summary>
    /// Lo que dice la hoja del libro de esta copia («Trabe T-1 (25 × 50 cm)»), o null si no lo dice. «hojas»: las de la copia
    /// en la memoria (para los libros con una hoja por elemento, como los tableros de LOSA MACIZA); null = todas las del libro.
    /// </summary>
    public static string? Nombre(string? clave, LibroConFormato libro, IReadOnlyList<string>? hojas = null)
    {
        ArgumentNullException.ThrowIfNull(libro);

        if (clave is null || !PorClave.TryGetValue(clave, out var d))
        {
            return null;
        }

        string? texto;

        if (d.DeSusHojas is { } deSusHojas)
        {
            var nombres = hojas is { Count: > 0 } ? hojas.Distinct().ToList() : libro.Hojas.Select(h => h.Nombre).ToList();
            var suyas = nombres.Select(n => libro.Hoja(n)).Where(h => h is not null)
                .Select(h => (h!.Nombre, (Func<string, string?>)(r => Rotulos(libro, h).TryGetValue(r, out var v) ? v : null))).ToList();
            texto = deSusHojas(suyas);
        }
        else
        {
            if (d.Hoja is null || d.Armar is null || libro.Hoja(d.Hoja) is not { } hoja)
            {
                return null;
            }

            var porRotulo = Rotulos(libro, hoja);
            texto = d.Armar(r => porRotulo.TryGetValue(r, out var v) ? v : null);
        }

        return string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();
    }

    /// <summary>
    /// Los rotulos de la hoja y su valor: los rotulos estan en la columna B y su valor es la primera celda con algo a la derecha
    /// (F en TRABE, C en las de las NTC 2023), en los primeros renglones de la hoja.
    /// </summary>
    private static Dictionary<string, string?> Rotulos(LibroConFormato libro, HojaConFormato hoja)
    {
        var porRotulo = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

        foreach (var kv in hoja.Celdas.Where(x => x.Key.Columna == 2 && x.Key.Fila <= 60).OrderBy(x => x.Key.Fila))
        {
            var f = kv.Key.Fila;
            var c = kv.Key.Columna;
            var cel = kv.Value;
            if (cel.Valor is not string r || r.Trim().Length == 0 || porRotulo.ContainsKey(r.Trim()))
            {
                continue;
            }

            string? valor = null;

            for (var k = c + 1; k <= c + 10 && valor is null; k++)
            {
                if (hoja.Celdas.TryGetValue((f, k), out var v) && v.Valor is not null)
                {
                    var t = TablaDeHoja.Texto(v.Valor, libro.Estilos.Estilo(hoja.EstiloEn(f, k)), libro.Fecha1904).Texto.Trim();
                    valor = t.Length > 0 ? t : null;
                }
            }

            porRotulo[r.Trim()] = valor;
        }

        return porRotulo;
    }

    /// <summary>«Escalera de rampa (7 peraltes de 18.0 cm)», o las dos: «… y dentada (8 peraltes de 17.5 cm)».</summary>
    private static string? Escaleras(IReadOnlyList<(string Hoja, Func<string, string?> Valor)> hojas)
    {
        var partes = new List<string>();

        foreach (var (hoja, valor) in hojas)
        {
            var tipo = hoja.Trim().ToUpperInvariant() switch
            {
                "ESCALERA RAMPA" => "de rampa",
                "ESCALERA DENTADA" => "dentada",
                _ => null,
            };

            if (tipo is not null && !partes.Any(p => p.StartsWith(tipo, StringComparison.Ordinal)))
            {
                partes.Add(Primero(valor("Geometría =")) is { } g ? $"{tipo} ({g})" : tipo);
            }
        }

        return partes.Count == 0 ? null : "Escalera " + string.Join(" y ", partes);
    }

    /// <summary>«5.00 × 6.00 m entre ejes (m = 0.826) · … · h = 13 cm · …» → «Tablero 5.00 × 6.00 m entre ejes · h = 13 cm».</summary>
    private static string? Tablero(string? t)
    {
        if (Primero(t) is not { } medidas)
        {
            return null;
        }

        var h = t!.Split('·').Select(x => x.Trim()).FirstOrDefault(x => x.StartsWith("h =", StringComparison.Ordinal));
        return ConElemento("Tablero", h is null ? medidas : $"{medidas} · {h}");
    }

    /// <summary>Los primeros «n» pedazos separados por «·», enteros (con sus parentesis), hasta unos 64 caracteres.</summary>
    private static string? Pedazos(string? t, int n) =>
        string.IsNullOrWhiteSpace(t) ? null : Corto(string.Join(" · ", t.Split('·').Select(x => x.Trim()).Where(x => x.Length > 0).Take(n)));

    // ---------------------------------------------------------------- armar el subtitulo

    private const int Largo = 64;

    /// <summary>«Trabe» + «T-1» + «(25 × 50 cm)»; sin nombre, null (va «Trabe 2»).</summary>
    private static string? Unir(string elemento, string? nombre, string? medidas)
    {
        if (string.IsNullOrWhiteSpace(nombre))
        {
            return null;
        }

        var t = ConElemento(elemento, nombre);
        return string.IsNullOrWhiteSpace(medidas) ? t : $"{t} {medidas}";
    }

    /// <summary>«Z-1 CENTRAL…» → «Zapata Z-1 CENTRAL…»; si ya empieza con el elemento, como esta.</summary>
    private static string? ConElemento(string elemento, string? nombre)
    {
        if (string.IsNullOrWhiteSpace(nombre))
        {
            return null;
        }

        nombre = nombre.Trim();

        // La que se leyo de ETABS como envolvente de varias trabes: «Envolvente de C25, C26, …».
        if (nombre.StartsWith("Envolvente:", StringComparison.OrdinalIgnoreCase))
        {
            return "Envolvente de " + nombre["Envolvente:".Length..].Trim();
        }

        return nombre.StartsWith(elemento, StringComparison.OrdinalIgnoreCase) ? nombre : $"{elemento} {nombre}";
    }

    /// <summary>«(25 × 50 cm)» con b y h de la hoja; null si falta alguno.</summary>
    private static string? Medidas(string? b, string? h) =>
        Numero(b) is { } x && Numero(h) is { } y ? $"({Cifra(x)} × {Cifra(y)} cm)" : null;

    private static double? Numero(string? t) =>
        double.TryParse(t?.Replace(",", string.Empty), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && v > 0 ? v : null;

    private static string Cifra(double v) => v.ToString("0.#", CultureInfo.InvariantCulture);

    /// <summary>
    /// Un nombre largo (la envolvente de las trabes que se leyeron de ETABS, «Envolvente: C25, C26, …»)
    /// hasta unos 64 caracteres, cortado en una coma (o en un espacio), con «…».
    /// </summary>
    private static string? Corto(string? t)
    {
        if (string.IsNullOrWhiteSpace(t))
        {
            return null;
        }

        t = t.Trim();

        if (t.Length <= Largo)
        {
            return t;
        }

        var coma = t.LastIndexOf(", ", Largo, StringComparison.Ordinal);

        if (coma > 8)
        {
            return t[..coma] + ", …";
        }

        var espacio = t.LastIndexOf(' ', Largo);
        return (espacio > 8 ? t[..espacio] : t[..Largo]).TrimEnd() + " …";
    }

    /// <summary>Hasta el primer «·», «(», «;» o «,»: lo que nombra al elemento y sus medidas.</summary>
    private static string? Primero(string? t) => Primeros(t, 1);

    /// <summary>Los primeros «n» pedazos separados por «·» (sin lo de despues de una coma, un parentesis o un punto y coma).</summary>
    private static string? Primeros(string? t, int n)
    {
        if (string.IsNullOrWhiteSpace(t))
        {
            return null;
        }

        var partes = t.Split('·').Select(x => x.Trim()).Where(x => x.Length > 0).Take(n).ToList();

        for (var k = 0; k < partes.Count; k++)
        {
            var corte = partes[k].IndexOfAny(new[] { '(', ';', ',' });
            partes[k] = corte > 0 ? partes[k][..corte].TrimEnd() : partes[k];
        }

        return Corto(string.Join(" · ", partes.Where(x => x.Length > 0)));
    }
}
